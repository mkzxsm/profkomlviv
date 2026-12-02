using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ProfkomBackend.Data;
using ProfkomBackend.Models;

namespace ProfkomBackend.Services.Signature
{
    /// <summary>
    /// Модуль підпису для решти бекенду. Не залежить ні від конструктора документів, ні від конкретного провайдера.
    /// Типове використання з коду заяв:
    /// <code>
    /// var session = await signatures.StartAsync(new SignatureStartRequest
    /// {
    ///     DocumentInstanceId = $"application-{app.Id}",
    ///     Pdf = pdfBytes,                  // або Sha256 = SHA256.HashData(pdfBytes)
    ///     ExpectedSignerRnokpp = app.Rnokpp,
    ///     FileName = "Заява про вступ.pdf",
    ///     DocumentType = "membership-application",
    ///     StorageCategory = app.FacultyCode
    /// }, ct);
    /// // session.SessionId і session.SigningUrl передати фронтенду (QR / кнопка «Підписати через Дія»)
    /// </code>
    /// Після підписання викликається <see cref="ISignedDocumentHandler"/>.
    /// </summary>
    public interface ISignatureService
    {
        /// <exception cref="SignatureValidationException">Некоректний запит.</exception>
        /// <exception cref="SignatureConflictException">Документ уже підписано.</exception>
        /// <exception cref="SignatureUnavailableException">Провайдер недоступний.</exception>
        Task<SignatureSessionStarted> StartAsync(SignatureStartRequest request, CancellationToken ct);

        /// <summary>
        /// Підтягує актуальний статус у провайдера; якщо документ підписано, зберігає контейнер і метадані
        /// та викликає <see cref="ISignedDocumentHandler"/>. null, якщо сесії немає в реєстрі.
        /// </summary>
        Task<SignatureRecord?> RefreshAsync(string sessionId, CancellationToken ct);

        Task<SignatureRecord?> FindAsync(string sessionId, CancellationToken ct);

        /// <returns>Підписаний контейнер зі сховища або null, якщо документ не підписано.</returns>
        Task<SignedContainer?> GetSignedContainerAsync(SignatureRecord record, CancellationToken ct);
    }

    /// <summary>Документ уже підписано, нова сесія не потрібна.</summary>
    public class SignatureConflictException : Exception
    {
        public SignatureConflictException(string message) : base(message) { }
    }

    /// <summary>Блокування на рівні процесу, щоб паралельні опитування не зберігали той самий підпис двічі.</summary>
    public class SignatureLocks
    {
        private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

        public async Task<IDisposable> AcquireAsync(string key, CancellationToken ct)
        {
            var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync(ct);
            return new Releaser(semaphore);
        }

        private sealed class Releaser(SemaphoreSlim semaphore) : IDisposable
        {
            public void Dispose() => semaphore.Release();
        }
    }

    public class SignatureService : ISignatureService
    {
        private readonly AppDbContext _db;
        private readonly IEnumerable<ISignatureProvider> _providers;
        private readonly SignatureStorage _storage;
        private readonly ISignedDocumentHandler _handler;
        private readonly SignatureLocks _locks;
        private readonly IOptions<SignatureOptions> _options;
        private readonly ILogger<SignatureService> _logger;

        public SignatureService(AppDbContext db, IEnumerable<ISignatureProvider> providers, SignatureStorage storage,
            ISignedDocumentHandler handler, SignatureLocks locks, IOptions<SignatureOptions> options, ILogger<SignatureService> logger)
        {
            _db = db;
            _providers = providers;
            _storage = storage;
            _handler = handler;
            _locks = locks;
            _options = options;
            _logger = logger;
        }

        public async Task<SignatureSessionStarted> StartAsync(SignatureStartRequest request, CancellationToken ct)
        {
            SignatureValidation.Validate(request);

            var signed = SignatureStatus.Signed.ToString();
            if (await _db.SignatureRecords.AnyAsync(r => r.DocumentInstanceId == request.DocumentInstanceId && r.Status == signed, ct))
                throw new SignatureConflictException("Документ уже підписано.");

            var provider = GetProvider(_options.Value.DefaultProvider);
            var expectedSha256 = Convert.ToBase64String(request.ResolveSha256());
            var kupyna = request.ResolveKupyna256() is { } k ? Convert.ToBase64String(k) : null;
            var started = await provider.StartAsync(request, ct);

            if (!string.Equals(started.Sha256Base64, expectedSha256, StringComparison.Ordinal))
            {
                _logger.LogError("Provider {Provider} reported a different SHA-256 for {DocumentInstanceId}", provider.Name, request.DocumentInstanceId);
                throw new SignatureUnavailableException("Сервіс підпису повернув некоректний хеш документа.");
            }
            if (kupyna is not null && started.Kupyna256Base64 is not null && started.Kupyna256Base64 != kupyna)
            {
                _logger.LogError("Provider {Provider} reported a different Kupyna-256 for {DocumentInstanceId}", provider.Name, request.DocumentInstanceId);
                throw new SignatureUnavailableException("Сервіс підпису повернув некоректний хеш документа.");
            }

            _db.SignatureRecords.Add(new SignatureRecord
            {
                SessionId = started.SessionId,
                Provider = provider.Name,
                DocumentInstanceId = request.DocumentInstanceId,
                DocumentType = request.DocumentType,
                StorageCategory = request.StorageCategory,
                FileName = request.FileName is { Length: > 100 } name ? name[..100] : request.FileName,
                Sha256 = expectedSha256,
                Kupyna256 = kupyna ?? started.Kupyna256Base64,
                Status = SignatureStatus.Pending.ToString(),
                CreatedAtUtc = DateTime.UtcNow
            });
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("Signature session {SessionId} ({Provider}) started for {DocumentInstanceId}",
                started.SessionId, provider.Name, request.DocumentInstanceId);
            return started;
        }

        public Task<SignatureRecord?> FindAsync(string sessionId, CancellationToken ct) =>
            _db.SignatureRecords.AsNoTracking().FirstOrDefaultAsync(r => r.SessionId == sessionId, ct);

        public async Task<SignatureRecord?> RefreshAsync(string sessionId, CancellationToken ct)
        {
            var snapshot = await FindAsync(sessionId, ct);
            if (snapshot is null || IsComplete(snapshot))
                return snapshot;

            using (await _locks.AcquireAsync(sessionId, ct))
            {
                // Після очікування блокування стан міг змінитися.
                var record = await _db.SignatureRecords.FirstAsync(r => r.SessionId == sessionId, ct);
                if (!IsFinal(record))
                    await PullStatusAsync(record, ct);

                if (record.Status == SignatureStatus.Signed.ToString())
                {
                    if (record.ContainerPath is null)
                        await StoreContainerAsync(record, ct);
                    if (record.ContainerPath is not null && record.HandledAtUtc is null)
                        await InvokeHandlerAsync(record, ct);
                }
                return record;
            }
        }

        public async Task<SignedContainer?> GetSignedContainerAsync(SignatureRecord record, CancellationToken ct)
        {
            if (record.Status != SignatureStatus.Signed.ToString() || record.ContainerPath is null ||
                !Enum.TryParse<SignatureContainerFormat>(record.ContainerFormat, out var format))
                return null;

            var content = await _storage.ReadAsync(record.ContainerPath, ct);
            if (content is null)
            {
                _logger.LogError("Signature container for {SessionId} is missing at {Path}", record.SessionId, record.ContainerPath);
                return null;
            }
            if (record.ContainerSha256 is not null && SignatureStorage.Sha256Base64(content) != record.ContainerSha256)
            {
                _logger.LogError("Signature container for {SessionId} failed the integrity check", record.SessionId);
                return null;
            }
            return new SignedContainer(content, format);
        }

        private async Task PullStatusAsync(SignatureRecord record, CancellationToken ct)
        {
            var status = await GetProvider(record.Provider).GetStatusAsync(record.SessionId, ct);
            if (status is null)
            {
                _logger.LogWarning("Provider {Provider} no longer knows session {SessionId}", record.Provider, record.SessionId);
                return;
            }

            var newStatus = status.Status.ToString();
            if (newStatus == record.Status && status.FailureReason == record.FailureReason)
                return;

            record.Status = newStatus;
            record.FailureReason = status.FailureReason;
            if (status.IsFinal)
                record.CompletedAtUtc ??= DateTime.UtcNow;
            if (status is { Status: SignatureStatus.Signed, Signer: { } signer })
            {
                record.SignerFullName = signer.FullName;
                record.SignerRnokpp = signer.Rnokpp;
                record.SignerCertSerial = signer.CertificateSerial;
                record.SignerCertIssuer = signer.CertificateIssuer;
                record.SigningTimeUtc = signer.SigningTimeUtc;
            }
            await _db.SaveChangesAsync(ct);

            _logger.LogInformation("Signature session {SessionId}: {Status} {Reason}", record.SessionId, record.Status, record.FailureReason);
        }

        private async Task StoreContainerAsync(SignatureRecord record, CancellationToken ct)
        {
            var container = await GetProvider(record.Provider).GetSignedContainerAsync(record.SessionId, ct);
            if (container is null)
            {
                _logger.LogWarning("Session {SessionId} is signed but the container is not available yet", record.SessionId);
                return;
            }

            // Не прив'язуємо до CancellationToken запиту: якщо клієнт відключився, збереження все одно має завершитися.
            record.ContainerPath = await _storage.SaveAsync(record.DocumentInstanceId, record.SessionId, record.StorageCategory,
                record.SigningTimeUtc ?? record.CompletedAtUtc ?? DateTime.UtcNow, container, CancellationToken.None);
            record.ContainerFormat = container.Format.ToString();
            record.ContainerSha256 = SignatureStorage.Sha256Base64(container.Content);
            await _db.SaveChangesAsync(CancellationToken.None);
        }

        private async Task InvokeHandlerAsync(SignatureRecord record, CancellationToken ct)
        {
            var container = await GetSignedContainerAsync(record, ct);
            if (container is null) return;

            var document = new SignedDocument(
                record.SessionId, record.Provider, record.DocumentInstanceId, record.DocumentType, record.StorageCategory,
                new SignerInfo(record.SignerFullName, record.SignerRnokpp, record.SignerCertSerial, record.SignerCertIssuer, record.SigningTimeUtc),
                container.Format, record.ContainerPath!, container.Content, record.Sha256, record.Kupyna256);
            try
            {
                await _handler.HandleSignedAsync(document, CancellationToken.None);
                record.HandledAtUtc = DateTime.UtcNow;
                await _db.SaveChangesAsync(CancellationToken.None);
            }
            catch (Exception ex)
            {
                // Підпис уже збережено в реєстрі; обробник буде викликано повторно фоновим процесом.
                _logger.LogError(ex, "ISignedDocumentHandler failed for {SessionId}; will retry", record.SessionId);
            }
        }

        private ISignatureProvider GetProvider(string name) =>
            _providers.FirstOrDefault(p => p.Name == name)
            ?? throw new SignatureUnavailableException($"Провайдер підпису '{name}' не налаштований.");

        private static bool IsFinal(SignatureRecord record) =>
            Enum.TryParse<SignatureStatus>(record.Status, out var s) && SignatureStatusExtensions.IsFinal(s);

        private static bool IsComplete(SignatureRecord record) =>
            IsFinal(record) && (record.Status != SignatureStatus.Signed.ToString() ||
                                (record.ContainerPath is not null && record.HandledAtUtc is not null));
    }
}
