namespace ProfkomBackend.Services.Signature
{
    /// <summary>
    /// Документ, готовий до підписання (рівно одне з Pdf / Sha256).
    /// Якщо передається лише Sha256, варто передати й Kupyna256 (NFR-SEC-3, див. <see cref="DocumentHashing"/>).
    /// </summary>
    public sealed record SignableDocument(
        byte[]? Pdf,
        byte[]? Sha256,
        string? FileName,
        string? ExpectedSignerRnokpp,
        string? DocumentType,
        string? StorageCategory,
        byte[]? Kupyna256 = null);

    /// <summary>
    /// Звідки ендпоінт POST /api/signatures/start бере документ за documentInstanceId.
    /// РЕАЛІЗУЄ КОД ЗАЯВ (генерація PDF): повернути згенеровану заяву або null, якщо такої немає.
    /// documentInstanceId має бути випадковим і непередбачуваним (напр. GUID), бо ендпоінт анонімний.
    /// Реєстрація: builder.Services.AddScoped&lt;ISignableDocumentSource, ВашКлас&gt;();
    /// </summary>
    public interface ISignableDocumentSource
    {
        Task<SignableDocument?> GetAsync(string documentInstanceId, CancellationToken ct);
    }

    /// <summary>Заглушка, поки модуль заяв не підключено: старт підписання з фронтенду повертає 503.</summary>
    public class NotConfiguredSignableDocumentSource : ISignableDocumentSource
    {
        public Task<SignableDocument?> GetAsync(string documentInstanceId, CancellationToken ct) =>
            throw new SignatureUnavailableException("Модуль заяв ще не підключено до підписання.");
    }
}
