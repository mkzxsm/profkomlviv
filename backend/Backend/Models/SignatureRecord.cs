using System.Text.Json.Serialization;

namespace ProfkomBackend.Models
{
    /// <summary>
    /// Запис реєстру підписів: одна сесія підписання документа у провайдера (Дія.Підпис тощо).
    /// Після успішного підписання містить метадані підписанта та відносний шлях до підписаного контейнера.
    /// </summary>
    public class SignatureRecord
    {
        public int Id { get; set; }

        /// <summary>Ідентифікатор сесії у провайдера (для Дії — requestId, UUID v4). Унікальний.</summary>
        public string SessionId { get; set; } = string.Empty;

        public string Provider { get; set; } = string.Empty;

        public string DocumentInstanceId { get; set; } = string.Empty;
        public string? DocumentType { get; set; }
        public string? StorageCategory { get; set; }
        public string? FileName { get; set; }

        /// <summary>SHA-256 документа, base64.</summary>
        public string Sha256 { get; set; } = string.Empty;

        /// <summary>Купина-256 (ДСТУ 7564) документа, base64; null, якщо провайдеру передавали лише SHA-256.</summary>
        public string? Kupyna256 { get; set; }

        /// <summary>Значення <see cref="Services.Signature.SignatureStatus"/>.</summary>
        public string Status { get; set; } = string.Empty;
        public string? FailureReason { get; set; }

        public DateTime CreatedAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }

        // ── Результат підписання ─────────────────────────────────────────────
        public DateTime? SigningTimeUtc { get; set; }
        public string? SignerFullName { get; set; }
        public string? SignerRnokpp { get; set; }
        public string? SignerCertSerial { get; set; }
        public string? SignerCertIssuer { get; set; }

        /// <summary>Значення <see cref="Services.Signature.SignatureContainerFormat"/>.</summary>
        public string? ContainerFormat { get; set; }

        /// <summary>Шлях до контейнера відносно кореня сховища підписів (поза публічними теками).</summary>
        public string? ContainerPath { get; set; }

        /// <summary>SHA-256 збереженого контейнера, base64: для перевірки цілісності файлу на диску.</summary>
        public string? ContainerSha256 { get; set; }

        /// <summary>Коли <see cref="Services.Signature.ISignedDocumentHandler"/> успішно обробив підписаний документ.</summary>
        public DateTime? HandledAtUtc { get; set; }

        /// <summary>Шаблон конструктора, якщо сесія створена з гостьової форми. Інакше null.</summary>
        public Guid? TemplateId { get; set; }

        [JsonIgnore]
        public DocumentTemplate? Template { get; set; }

        /// <summary>Тимчасовий PDF гостя; після TTL інстанс видаляється, цей FK стає null, рядок реєстру лишається.</summary>
        public Guid? TemporaryInstanceId { get; set; }

        [JsonIgnore]
        public TemporaryDocumentInstance? TemporaryInstance { get; set; }
    }
}
