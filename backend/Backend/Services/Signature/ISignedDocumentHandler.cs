namespace ProfkomBackend.Services.Signature
{
    /// <summary>Підписаний документ, уже збережений у реєстрі підписів і сховищі.</summary>
    public sealed record SignedDocument(
        string SessionId,
        string Provider,
        string DocumentInstanceId,
        string? DocumentType,
        string? StorageCategory,
        SignerInfo Signer,
        SignatureContainerFormat ContainerFormat,
        // Шлях відносно Signature:StorageRoot.
        string ContainerPath,
        byte[] Container,
        string Sha256,
        string? Kupyna256);

    /// <summary>
    /// Точка розширення для бізнес-логіки заяв (генерація номера, випуск картки тощо).
    /// Викликається після того, як підпис перевірено і збережено в реєстрі.
    /// Реєстрація: builder.Services.AddScoped&lt;ISignedDocumentHandler, ВашКлас&gt;();
    /// Вимоги:
    ///  • ідемпотентність: може бути викликаний повторно для того самого SessionId;
    ///  • виняток означає «не оброблено», і виклик буде повторено пізніше (фоновий процес або наступне опитування статусу).
    /// </summary>
    public interface ISignedDocumentHandler
    {
        Task HandleSignedAsync(SignedDocument document, CancellationToken ct);
    }

    /// <summary>Типовий обробник: підпис уже збережено в реєстрі, додаткових дій немає.</summary>
    public class LoggingSignedDocumentHandler : ISignedDocumentHandler
    {
        private readonly ILogger<LoggingSignedDocumentHandler> _logger;

        public LoggingSignedDocumentHandler(ILogger<LoggingSignedDocumentHandler> logger) => _logger = logger;

        public Task HandleSignedAsync(SignedDocument document, CancellationToken ct)
        {
            _logger.LogInformation("Document {DocumentInstanceId} signed via {Provider} (session {SessionId}); stored at {Path}",
                document.DocumentInstanceId, document.Provider, document.SessionId, document.ContainerPath);
            return Task.CompletedTask;
        }
    }
}
