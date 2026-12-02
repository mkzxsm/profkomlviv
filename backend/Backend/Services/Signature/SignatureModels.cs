using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace ProfkomBackend.Services.Signature
{
    /// <summary>Стан сесії підписання, незалежний від провайдера.</summary>
    public enum SignatureStatus
    {
        /// <summary>Сесію створено, користувач ще не відкрив посилання/QR.</summary>
        Pending,
        /// <summary>Користувач відкрив посилання у застосунку провайдера.</summary>
        Processing,
        /// <summary>Підпис отримано і перевірено.</summary>
        Signed,
        /// <summary>Підпис не пройшов перевірку (див. FailureReason).</summary>
        Rejected,
        /// <summary>Користувач скасував підписання.</summary>
        Refused,
        /// <summary>Час на підписання минув.</summary>
        Expired
    }

    /// <summary>Формат підписаного контейнера.</summary>
    public enum SignatureContainerFormat
    {
        /// <summary>Відокремлений CAdES-підпис (.p7s), який зберігається поруч із PDF.</summary>
        CadesDetached,
        /// <summary>Підпис, вбудований у PDF (PAdES). Поки що жоден провайдер його не повертає.</summary>
        Pades
    }

    /// <summary>
    /// Запит на підписання документа.
    /// Потрібно передати рівно одне з двох: <see cref="Sha256"/> (SHA-256 PDF, 32 байти) або сам <see cref="Pdf"/>.
    /// Якщо передано PDF, провайдер додатково порахує Купину-256 (NFR-SEC-3).
    /// </summary>
    public sealed record SignatureStartRequest
    {
        /// <summary>Ідентифікатор екземпляра документа (заяви) у системі: [A-Za-z0-9_.:-]{1,100}.</summary>
        public required string DocumentInstanceId { get; init; }

        public byte[]? Sha256 { get; init; }
        public byte[]? Pdf { get; init; }

        /// <summary>
        /// Купина-256 PDF (32 байти) для режиму «лише SHA-256»: зберігається в реєстрі для контролю цілісності (NFR-SEC-3).
        /// Порахувати: <see cref="DocumentHashing.Kupyna256"/>. Якщо передано <see cref="Pdf"/>, рахується автоматично.
        /// </summary>
        public byte[]? Kupyna256 { get; init; }

        /// <summary>Назва файлу, яку користувач побачить у застосунку Дія.</summary>
        public string? FileName { get; init; }

        /// <summary>РНОКПП з форми: якщо підпише інша особа, сесія завершиться як Rejected/SignerMismatch.</summary>
        public string? ExpectedSignerRnokpp { get; init; }

        /// <summary>Тип документа для реєстру (напр. "membership-application").</summary>
        public string? DocumentType { get; init; }

        /// <summary>Підкаталог сховища (напр. код факультету) для /storage/signed_statements/{year}/{category}/.</summary>
        public string? StorageCategory { get; init; }

        public byte[] ResolveSha256() => Sha256 ?? SHA256.HashData(Pdf!);

        public byte[]? ResolveKupyna256() => Pdf is not null ? DocumentHashing.Kupyna256(Pdf) : Kupyna256;
    }

    /// <summary>Результат старту підписання: посилання (deeplink) треба показати користувачу як QR або кнопку.</summary>
    public sealed record SignatureSessionStarted(
        string SessionId,
        string Provider,
        string SigningUrl,
        DateTime SigningUrlExpiresAtUtc,
        string Sha256Base64,
        string? Kupyna256Base64);

    public sealed record SignerInfo(
        string? FullName,
        string? Rnokpp,
        string? CertificateSerial,
        string? CertificateIssuer,
        DateTime? SigningTimeUtc);

    public sealed record SignatureProviderStatus(
        string SessionId,
        SignatureStatus Status,
        string? FailureReason,
        // Заповнений лише для Signed.
        SignerInfo? Signer)
    {
        public bool IsFinal => SignatureStatusExtensions.IsFinal(Status);
    }

    public sealed record SignedContainer(byte[] Content, SignatureContainerFormat Format)
    {
        public string ContentType => Format == SignatureContainerFormat.Pades ? "application/pdf" : "application/pkcs7-signature";
        public string FileExtension => Format == SignatureContainerFormat.Pades ? ".pdf" : ".p7s";
    }

    public static class SignatureStatusExtensions
    {
        public static bool IsFinal(SignatureStatus status) => status is SignatureStatus.Signed
            or SignatureStatus.Rejected or SignatureStatus.Refused or SignatureStatus.Expired;
    }

    /// <summary>Провайдер підпису або його сервіс недоступні: користувачу варто показати «спробуйте пізніше».</summary>
    public class SignatureUnavailableException : Exception
    {
        public SignatureUnavailableException(string message, Exception? inner = null) : base(message, inner) { }
    }

    /// <summary>Некоректні вхідні дані запиту на підписання.</summary>
    public class SignatureValidationException : Exception
    {
        public SignatureValidationException(string message) : base(message) { }
    }

    public static partial class SignatureValidation
    {
        public static void Validate(SignatureStartRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.DocumentInstanceId) || !DocumentInstanceIdPattern().IsMatch(request.DocumentInstanceId))
                throw new SignatureValidationException("documentInstanceId має містити 1-100 символів [A-Za-z0-9_.:-].");
            if ((request.Sha256 is null) == (request.Pdf is null))
                throw new SignatureValidationException("Потрібно передати або SHA-256 документа, або сам PDF.");
            if (request.Sha256 is not null && request.Sha256.Length != 32)
                throw new SignatureValidationException("SHA-256 має бути довжиною 32 байти.");
            if (request.Pdf is not null && (request.Pdf.Length == 0 || !request.Pdf.AsSpan().StartsWith("%PDF-"u8)))
                throw new SignatureValidationException("Документ не є PDF.");
            if (request.Kupyna256 is not null && request.Kupyna256.Length != 32)
                throw new SignatureValidationException("Купина-256 має бути довжиною 32 байти.");
            if (request.ExpectedSignerRnokpp is not null && !RnokppPattern().IsMatch(request.ExpectedSignerRnokpp))
                throw new SignatureValidationException("РНОКПП має складатися з 10 цифр.");
            if (request.DocumentType is { Length: > 100 })
                throw new SignatureValidationException("Тип документа задовгий.");
            if (request.StorageCategory is not null && !StorageCategoryPattern().IsMatch(request.StorageCategory))
                throw new SignatureValidationException("Категорія сховища має містити 1-32 символи [A-Za-z0-9_-].");
        }

        public static bool IsDocumentInstanceId(string? value) =>
            value is not null && DocumentInstanceIdPattern().IsMatch(value);

        [GeneratedRegex(@"^[A-Za-z0-9_.:\-]{1,100}$")]
        private static partial Regex DocumentInstanceIdPattern();

        [GeneratedRegex(@"^\d{10}$")]
        private static partial Regex RnokppPattern();

        [GeneratedRegex(@"^[A-Za-z0-9_\-]{1,32}$")]
        private static partial Regex StorageCategoryPattern();
    }
}
