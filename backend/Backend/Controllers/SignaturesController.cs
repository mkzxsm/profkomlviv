using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProfkomBackend.Data;
using ProfkomBackend.Models;
using ProfkomBackend.Services.Signature;

namespace ProfkomBackend.Controllers
{
    /// <summary>
    /// Підписання документів через провайдера КЕП (Дія.Підпис).
    /// Студент: старт → опитування статусу → завантаження підписаного контейнера.
    /// Адміністратор: реєстр підписів і доступ до контейнерів без обмеження часу.
    /// </summary>
    [Route("api/signatures")]
    [ApiController]
    public partial class SignaturesController : ControllerBase
    {
        public const string StartRateLimitPolicy = "SignatureStartPolicy";
        public const string StatusRateLimitPolicy = "SignatureStatusPolicy";

        private readonly ISignatureService _signatures;
        private readonly ISignableDocumentSource _documents;
        private readonly AppDbContext _db;
        private readonly IOptions<SignatureOptions> _options;
        private readonly ILogger<SignaturesController> _logger;

        public SignaturesController(ISignatureService signatures, ISignableDocumentSource documents, AppDbContext db,
            IOptions<SignatureOptions> options, ILogger<SignaturesController> logger)
        {
            _signatures = signatures;
            _documents = documents;
            _db = db;
            _options = options;
            _logger = logger;
        }

        public sealed record StartSignatureRequest(string? DocumentInstanceId);

        /// <summary>Почати підписання документа. Відповідь: sessionId і signingUrl (показати як QR або кнопку).</summary>
        [HttpPost("start")]
        [AllowAnonymous]
        [EnableRateLimiting(StartRateLimitPolicy)]
        public async Task<IActionResult> Start([FromBody] StartSignatureRequest body, CancellationToken ct)
        {
            if (!SignatureValidation.IsDocumentInstanceId(body.DocumentInstanceId))
                return BadRequest(new { message = "Некоректний ідентифікатор документа" });

            try
            {
                var document = await _documents.GetAsync(body.DocumentInstanceId!, ct);
                if (document is null)
                    return NotFound(new { message = "Документ не знайдено" });

                var started = await _signatures.StartAsync(new SignatureStartRequest
                {
                    DocumentInstanceId = body.DocumentInstanceId!,
                    Pdf = document.Pdf,
                    Sha256 = document.Sha256,
                    Kupyna256 = document.Kupyna256,
                    FileName = document.FileName,
                    ExpectedSignerRnokpp = document.ExpectedSignerRnokpp,
                    DocumentType = document.DocumentType,
                    StorageCategory = document.StorageCategory
                }, ct);

                return Ok(new
                {
                    sessionId = started.SessionId,
                    provider = started.Provider,
                    signingUrl = started.SigningUrl,
                    signingUrlExpiresAtUtc = started.SigningUrlExpiresAtUtc,
                    message = SignatureMessages.For(SignatureStatus.Pending, null)
                });
            }
            catch (SignatureValidationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (SignatureConflictException ex)
            {
                return Conflict(new { message = ex.Message });
            }
            catch (Exception ex) when (ex is SignatureUnavailableException or OptionsValidationException)
            {
                _logger.LogError(ex, "Failed to start signing for {DocumentInstanceId}", body.DocumentInstanceId);
                return Unavailable();
            }
        }

        /// <summary>Опитування статусу фронтендом (раз на 2–3 с, поки isFinal = false). Персональних даних не повертає.</summary>
        [HttpGet("{sessionId}/status")]
        [AllowAnonymous]
        [EnableRateLimiting(StatusRateLimitPolicy)]
        public async Task<IActionResult> GetStatus(string sessionId, CancellationToken ct)
        {
            if (!IsSessionId(sessionId))
                return NotFound(new { message = "Сесію підписання не знайдено" });

            SignatureRecord? record;
            try
            {
                record = await _signatures.RefreshAsync(sessionId, ct);
            }
            catch (Exception ex) when (ex is SignatureUnavailableException or OptionsValidationException)
            {
                _logger.LogError(ex, "Failed to refresh signature session {SessionId}", sessionId);
                return Unavailable();
            }

            if (record is null)
                return NotFound(new { message = "Сесію підписання не знайдено" });

            var status = Enum.Parse<SignatureStatus>(record.Status);
            return Ok(new
            {
                status = record.Status,
                isFinal = SignatureStatusExtensions.IsFinal(status),
                message = SignatureMessages.For(status, record.FailureReason),
                downloadAvailable = record.ContainerPath is not null && IsPublicDownloadOpen(record)
            });
        }

        /// <summary>
        /// Підписаний контейнер (.p7s). Анонімно — лише протягом Signature:PublicDownloadMinutes після підписання
        /// (для автоматичного завантаження студентом); адміністратору — завжди.
        /// </summary>
        [HttpGet("{sessionId}/container")]
        [AllowAnonymous]
        [EnableRateLimiting(StatusRateLimitPolicy)]
        public async Task<IActionResult> DownloadContainer(string sessionId, CancellationToken ct)
        {
            if (!IsSessionId(sessionId))
                return NotFound();

            var record = await _signatures.FindAsync(sessionId, ct);
            var isAdmin = User.IsInRole("admin");
            if (record is null || (!isAdmin && !IsPublicDownloadOpen(record)))
                return NotFound();

            var container = await _signatures.GetSignedContainerAsync(record, ct);
            if (container is null)
                return NotFound();

            if (isAdmin)
                _logger.LogInformation("Admin {Admin} downloaded signature container {SessionId}", User.Identity?.Name, sessionId);

            var baseName = Path.GetFileNameWithoutExtension(record.FileName ?? record.DocumentInstanceId);
            return File(container.Content, container.ContentType, baseName + container.FileExtension);
        }

        // ── Адмін-реєстр підписів ───────────────────────────────────────────

        [HttpGet]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> List([FromQuery] string? documentInstanceId, [FromQuery] string? status,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 50, CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var query = _db.SignatureRecords.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(documentInstanceId))
                query = query.Where(r => r.DocumentInstanceId == documentInstanceId);
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<SignatureStatus>(status, ignoreCase: true, out var parsed))
                    return BadRequest(new { message = "Невідомий статус" });
                var value = parsed.ToString();
                query = query.Where(r => r.Status == value);
            }

            var total = await query.CountAsync(ct);
            var items = await query.OrderByDescending(r => r.CreatedAtUtc)
                .Skip((page - 1) * pageSize).Take(pageSize)
                .ToListAsync(ct);

            return Ok(new { total, page, pageSize, items = items.Select(ToAdminDto) });
        }

        [HttpGet("{sessionId}")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Get(string sessionId, CancellationToken ct)
        {
            if (!IsSessionId(sessionId)) return NotFound();
            var record = await _signatures.FindAsync(sessionId, ct);
            return record is null ? NotFound() : Ok(ToAdminDto(record));
        }

        /// <summary>Примусово підтягнути статус і повторити збереження/обробку (напр. після збою).</summary>
        [HttpPost("{sessionId}/refresh")]
        [Authorize(Roles = "admin")]
        public async Task<IActionResult> Refresh(string sessionId, CancellationToken ct)
        {
            if (!IsSessionId(sessionId)) return NotFound();
            try
            {
                var record = await _signatures.RefreshAsync(sessionId, ct);
                return record is null ? NotFound() : Ok(ToAdminDto(record));
            }
            catch (Exception ex) when (ex is SignatureUnavailableException or OptionsValidationException)
            {
                _logger.LogError(ex, "Admin refresh failed for {SessionId}", sessionId);
                return Unavailable();
            }
        }

        private bool IsPublicDownloadOpen(SignatureRecord record) =>
            record.Status == SignatureStatus.Signed.ToString() &&
            record.CompletedAtUtc is { } completed &&
            DateTime.UtcNow - completed <= TimeSpan.FromMinutes(_options.Value.PublicDownloadMinutes);

        private static object ToAdminDto(SignatureRecord r) => new
        {
            r.SessionId,
            r.Provider,
            r.DocumentInstanceId,
            r.DocumentType,
            r.StorageCategory,
            r.FileName,
            r.Status,
            r.FailureReason,
            r.CreatedAtUtc,
            r.CompletedAtUtc,
            r.Sha256,
            r.Kupyna256,
            signer = r.Status == SignatureStatus.Signed.ToString()
                ? new { fullName = r.SignerFullName, rnokpp = r.SignerRnokpp, certificateSerial = r.SignerCertSerial,
                        certificateIssuer = r.SignerCertIssuer, signingTimeUtc = r.SigningTimeUtc }
                : null,
            r.ContainerFormat,
            containerStored = r.ContainerPath is not null,
            r.HandledAtUtc
        };

        private ObjectResult Unavailable() => StatusCode(StatusCodes.Status503ServiceUnavailable,
            new { message = "Сервіс Дія.Підпис тимчасово недоступний. Спробуйте пізніше." });

        private static bool IsSessionId(string? value) => value is not null && SessionIdPattern().IsMatch(value);

        [GeneratedRegex(@"^[A-Za-z0-9\-]{1,64}$")]
        private static partial Regex SessionIdPattern();
    }
}
