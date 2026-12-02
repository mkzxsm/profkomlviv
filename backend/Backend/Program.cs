using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using System.Security.Claims;
using ProfkomBackend.Data;
using ProfkomBackend.Middleware;
using ProfkomBackend.Utils;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi.Models;
using NetEscapades.AspNetCore.SecurityHeaders;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using MySqlConnector;
using ProfkomBackend.Services.DiiaSign;
using ProfkomBackend.Services.Signature;
using ProfkomBackend.Controllers;

var builder = WebApplication.CreateBuilder(args);

// === Абсолютний шлях до wwwroot/uploads ===
var uploadPath = Path.Combine(builder.Environment.ContentRootPath, "uploads");
Directory.CreateDirectory(uploadPath);

// === Services ===
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Profkom API",
        Version = "v1",
        Description = "API for Profkom project",
    });

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter 'Bearer' [space] and then your token.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement()
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                },
                Scheme = "oauth2",
                Name = "Bearer",
                In = ParameterLocation.Header,
            },
            new List<string>()
        }
    });
});

// === EF Core ===
var conn = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");
var mysqlConnection = new MySqlConnectionStringBuilder(conn)
{
    ConvertZeroDateTime = true
};

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(mysqlConnection.ConnectionString, new MariaDbServerVersion(new Version(10, 4, 32)))
           .EnableSensitiveDataLogging()
           .EnableDetailedErrors()
);

// === CORS ===
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
               .AllowAnyHeader()
               .AllowAnyMethod();
    });
});

// === Rate Limiting (Захист від перебору паролів) ===
builder.Services.AddRateLimiter(options =>
{
    // Окремий ліміт на кожну IP-адресу: один клієнт не може вичерпати ліміт входу для всіх адмінів.
    // Якщо бекенд стоїть за reverse proxy — налаштуйте ForwardedHeaders з KnownProxies,
    // інакше всі клієнти матимуть IP проксі.
    options.AddPolicy("LoginPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = 5, QueueLimit = 0 }));

    // Анонімна форма зворотного зв'язку
    options.AddPolicy("ContactPolicy", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(10), PermitLimit = 5, QueueLimit = 0 }));

    // Опитування статусу підписання фронтендом (раз на 2–3 с) і завантаження підписаного файлу
    options.AddPolicy(SignaturesController.StatusRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(1), PermitLimit = 60, QueueLimit = 0 }));

    // Старт підписання (кожен старт створює запит у Дії)
    options.AddPolicy(SignaturesController.StartRateLimitPolicy, httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { Window = TimeSpan.FromMinutes(10), PermitLimit = 10, QueueLimit = 0 }));

    // ПРИМУСОВО встановлюємо статус 429 та власне повідомлення
    options.OnRejected = async (context, token) =>
    {
        context.HttpContext.Response.StatusCode = 429;
        context.HttpContext.Response.ContentType = "application/json";
        var message = context.HttpContext.Request.Path.StartsWithSegments("/api/admin/login")
            ? "Забагато спроб входу. Будь ласка, зачекайте 1 хвилину."
            : "Забагато запитів. Будь ласка, зачекайте кілька хвилин.";
        await context.HttpContext.Response.WriteAsJsonAsync(new { message }, token);
    };
});

// === Дія.Підпис (окремий diia-sign-service) ===
builder.Services.AddOptions<DiiaSignOptions>()
    .Bind(builder.Configuration.GetSection(DiiaSignOptions.SectionName))
    .ValidateDataAnnotations();
builder.Services.AddHttpClient<IDiiaSignClient, DiiaSignClient>((sp, client) =>
{
    var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<DiiaSignOptions>>().Value;
    client.BaseAddress = new Uri(o.BaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(o.TimeoutSeconds);
    client.DefaultRequestHeaders.Add(DiiaSignClient.ApiKeyHeader, o.ApiKey);
});
// === Модуль підпису (провайдер-незалежний) ===
builder.Services.AddOptions<SignatureOptions>()
    .Bind(builder.Configuration.GetSection(SignatureOptions.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddScoped<ISignatureProvider, DiiaSignatureProvider>();
builder.Services.AddSingleton<SignatureStorage>();
builder.Services.AddSingleton<SignatureLocks>();
builder.Services.AddScoped<ISignatureService, SignatureService>();
// Код заяв підміняє цю реєстрацію власним обробником (генерація номера, картка тощо).
builder.Services.AddScoped<ISignedDocumentHandler, LoggingSignedDocumentHandler>();
// Код генерації заяв підміняє цю реєстрацію: звідки брати PDF для POST /api/signatures/start.
builder.Services.AddScoped<ISignableDocumentSource, NotConfiguredSignableDocumentSource>();
builder.Services.AddHostedService<SignatureCompletionWorker>();

// === JWT Authentication ===
var jwtSecret = builder.Configuration["JwtSettings:SecretKey"]
    ?? throw new InvalidOperationException("JwtSettings:SecretKey is not configured.");
var key = Encoding.UTF8.GetBytes(jwtSecret); // те саме кодування, що й при видачі токена (AdminController.Login)

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false;
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(5),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.Name
        };

        options.Events = new JwtBearerEvents
        {
            // Прив'язка токена до поточного стану облікового запису:
            // токен видаленого адміна або виданий до зміни пароля більше не приймається.
            OnTokenValidated = async context =>
            {
                var idStr = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                var stamp = context.Principal?.FindFirst(AdminTokenStamp.ClaimType)?.Value;
                if (!int.TryParse(idStr, out var adminId))
                {
                    context.Fail("Token revoked");
                    return;
                }

                var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                var passwordHash = await db.Admins.AsNoTracking()
                    .Where(a => a.Id == adminId)
                    .Select(a => a.PasswordHash)
                    .FirstOrDefaultAsync(context.HttpContext.RequestAborted);

                if (passwordHash == null || !AdminTokenStamp.Matches(passwordHash, stamp))
                    context.Fail("Token revoked");
            },
            OnAuthenticationFailed = context =>
            {
                Console.WriteLine($"JWT authentication failed: {context.Exception.GetType().Name}");
                return Task.CompletedTask;
            }
        };
    });

// === Kestrel ===
builder.WebHost.UseKestrel(options =>
{
    var port = Environment.GetEnvironmentVariable("PORT") ?? "8081";
    options.ListenAnyIP(int.Parse(port));
    options.AddServerHeader = false;
});

var app = builder.Build();

// === ДОДАНО: Middleware для захисних заголовків (Security Headers) ===
var policyCollection = new HeaderPolicyCollection()
    .AddDefaultSecurityHeaders() // Додає X-Frame-Options, X-Content-Type-Options, X-XSS-Protection
    .AddContentSecurityPolicy(csp =>
    {
        csp.AddDefaultSrc().Self(); 
        csp.AddImgSrc().Self().Data().From("*"); // Дозволяємо картинки звідусіль (корисно для ваших папок uploads)
        
        // UnsafeInline потрібен, щоб не "зламався" дизайн сторінки Swagger UI
        csp.AddStyleSrc().Self().UnsafeInline(); 
        csp.AddScriptSrc().Self().UnsafeInline();
    });

app.UseSecurityHeaders(policyCollection); 
// ======================================================================

// === Database initialization ===
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        var pending = db.Database.GetPendingMigrations().ToList();
        if (pending.Any(m => m.Contains("LimitAdminStringFields")))
        {
            FieldLengthGuard.ThrowIfExistingDataExceedsLimits(db);
        }

        db.Database.Migrate();
        DbInitializer.Seed(db, app.Configuration);
        Console.WriteLine("? Database initialized successfully");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"? Database initialization failed: {ex.Message}");
    }
}

// === Middleware ===
// Global exception handler
app.UseMiddleware<GlobalExceptionMiddleware>();

if (app.Environment.IsDevelopment() || true)
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Profkom API v1");
        c.RoutePrefix = string.Empty;
    });
}

// Logging middleware
app.Use(async (context, next) =>
{
    Console.WriteLine($"=== REQUEST === {context.Request.Method} {context.Request.Path}");
    await next();
    Console.WriteLine($"=== RESPONSE === {context.Response.StatusCode}");
});

app.UseCors("AllowAll");

app.UseRateLimiter();

// Static files (uploads)
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadPath),
    RequestPath = "/uploads"
});

// Безпечне підключення папки з картинками
var dbDataPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "..", "database data"));

if (Directory.Exists(dbDataPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(dbDataPath),
        RequestPath = "/database-data"
    });
    Console.WriteLine($"[OK] Папка з картинками підключена: {dbDataPath}");
}
else
{
    Console.WriteLine($"[ПОМИЛКА] Папку з картинками не знайдено! Сервер шукав рівно за цим шляхом: {dbDataPath}");
}

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();