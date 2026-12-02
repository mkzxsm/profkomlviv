using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProfkomBackend.Data;

namespace ProfkomBackend.Services.Signature
{
    /// <summary>
    /// Фоново доводить сесії підписання до кінця, навіть якщо користувач закрив сторінку:
    /// опитує незавершені сесії та повторює збереження/обробку підписаних документів.
    /// </summary>
    public class SignatureCompletionWorker : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly IOptions<SignatureOptions> _options;
        private readonly ILogger<SignatureCompletionWorker> _logger;

        public SignatureCompletionWorker(IServiceScopeFactory scopeFactory, IOptions<SignatureOptions> options,
            ILogger<SignatureCompletionWorker> logger)
        {
            _scopeFactory = scopeFactory;
            _options = options;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(_options.Value.BackgroundPollSeconds));
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await RunOnceAsync(stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "Signature completion pass failed");
                }
            }
        }

        public async Task RunOnceAsync(CancellationToken ct)
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var service = scope.ServiceProvider.GetRequiredService<ISignatureService>();

            var since = DateTime.UtcNow.AddDays(-_options.Value.PendingSessionTrackingDays);
            var pending = SignatureStatus.Pending.ToString();
            var processing = SignatureStatus.Processing.ToString();
            var signed = SignatureStatus.Signed.ToString();

            var sessionIds = await db.SignatureRecords.AsNoTracking()
                .Where(r => r.CreatedAtUtc >= since &&
                            (r.Status == pending || r.Status == processing ||
                             (r.Status == signed && (r.ContainerPath == null || r.HandledAtUtc == null))))
                .OrderBy(r => r.CreatedAtUtc)
                .Select(r => r.SessionId)
                .Take(100)
                .ToListAsync(ct);

            foreach (var sessionId in sessionIds)
            {
                try
                {
                    await service.RefreshAsync(sessionId, ct);
                }
                catch (SignatureUnavailableException ex)
                {
                    _logger.LogWarning("Signature provider unavailable while refreshing {SessionId}: {Message}", sessionId, ex.Message);
                    return; // наступна спроба на наступному тіку
                }
            }
        }
    }
}
