using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProfkomBackend.Utils;

namespace ProfkomBackend.Models
{
    public enum DocumentOutputFormat
    {
        PDF = 0,
        DOCX = 1
    }

    public enum FieldValidationRuleType
    {
        REQUIRED = 0,
        TEXT_ONLY = 1,
        NUMBER_ONLY = 2,
        ALPHANUMERIC = 3,
        FIT_UNDERLINE = 4,
        DATE_FORMAT = 5,
        CUSTOM_REGEX = 6
    }

    public enum SignatureProviderKind
    {
        Diia = 0,
        Kep = 1
    }

    public enum DocumentInstanceStatus
    {
        Generated = 0,
        PendingSignature = 1,
        Signed = 2,
        Expired = 3,
        Failed = 4
    }

    public enum SignedDocumentStatus
    {
        New = 0,
        Processed = 1
    }

    /// <summary>
    /// Шаблон динамічного документа (конструктор). Окремо від бібліотеки файлів <see cref="Document"/>.
    /// </summary>
    public class DocumentTemplate
    {
        [Key]
        public Guid Id { get; set; }

        [Required]
        [MaxLength(80)]
        public string Slug { get; set; } = string.Empty;

        [Required]
        [MaxLength(FieldLimits.Title)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Subtitle { get; set; }

        public DocumentOutputFormat DefaultOutputFormat { get; set; } = DocumentOutputFormat.PDF;

        /// <summary>CSV: PDF,DOCX</summary>
        [Required]
        [MaxLength(64)]
        public string AllowedOutputFormats { get; set; } = "PDF";

        [Required]
        public string SourceFilePath { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public int CreatedByAdminId { get; set; }

        [JsonIgnore]
        public Admin? CreatedByAdmin { get; set; }

        public ICollection<DocumentTemplateField> Fields { get; set; } = new List<DocumentTemplateField>();
        public ICollection<TemporaryDocumentInstance> Instances { get; set; } = new List<TemporaryDocumentInstance>();
        public ICollection<SignedDocumentRegistry> SignedDocuments { get; set; } = new List<SignedDocumentRegistry>();
    }

    public class DocumentTemplateField
    {
        /// <summary>SlotId розпізнаного слота підкреслення в шаблоні.</summary>
        [Key]
        public Guid Id { get; set; }

        public Guid TemplateId { get; set; }

        [JsonIgnore]
        public DocumentTemplate? Template { get; set; }

        public int OccurrenceIndex { get; set; }

        [Required]
        [MaxLength(80)]
        public string FieldKey { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string Label { get; set; } = string.Empty;

        [MaxLength(200)]
        public string? Placeholder { get; set; }

        public int UnderlineLength { get; set; }

        public bool PreserveVisualLine { get; set; } = true;

        /// <summary>Однакові Guid — одне значення в кількох слотах; ліміт = min(UnderlineLength).</summary>
        public Guid? LinkedGroupId { get; set; }

        public ICollection<FieldValidationRule> ValidationRules { get; set; } = new List<FieldValidationRule>();
    }

    public class FieldValidationRule
    {
        [Key]
        public int Id { get; set; }

        public Guid FieldId { get; set; }

        [JsonIgnore]
        public DocumentTemplateField? Field { get; set; }

        public FieldValidationRuleType RuleType { get; set; }

        [MaxLength(255)]
        public string? CustomRegexPattern { get; set; }
    }

    public class TemporaryDocumentInstance
    {
        [Key]
        public Guid Id { get; set; }

        public Guid TemplateId { get; set; }

        [JsonIgnore]
        public DocumentTemplate? Template { get; set; }

        [Required]
        [MaxLength(64)]
        public string Sha256Hash { get; set; } = string.Empty;

        [Required]
        public string TempFilePath { get; set; } = string.Empty;

        public DocumentInstanceStatus Status { get; set; } = DocumentInstanceStatus.Generated;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAt { get; set; }

        public ICollection<SignatureSession> SignatureSessions { get; set; } = new List<SignatureSession>();
    }

    public class SignatureSession
    {
        [Key]
        public Guid Id { get; set; }

        public Guid DocumentInstanceId { get; set; }

        [JsonIgnore]
        public TemporaryDocumentInstance? DocumentInstance { get; set; }

        public SignatureProviderKind SignatureProvider { get; set; } = SignatureProviderKind.Diia;

        [MaxLength(128)]
        public string? ExternalSessionId { get; set; }

        [MaxLength(128)]
        public string? DeeplinkRequestId { get; set; }

        public DocumentInstanceStatus Status { get; set; } = DocumentInstanceStatus.PendingSignature;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class SignedDocumentRegistry
    {
        [Key]
        public Guid Id { get; set; }

        public Guid TemplateId { get; set; }

        [JsonIgnore]
        public DocumentTemplate? Template { get; set; }

        /// <summary>Історичний Guid сесії; FK не обов’язковий, бо тимчасовий інстанс видаляється після TTL.</summary>
        public Guid DocumentInstanceId { get; set; }

        [Required]
        [MaxLength(64)]
        public string Sha256Hash { get; set; } = string.Empty;

        [Required]
        [MaxLength(FieldLimits.PersonName)]
        public string SignerFullName { get; set; } = string.Empty;

        public DateTime SignedAt { get; set; } = DateTime.UtcNow;

        [Required]
        public string SignedFilePath { get; set; } = string.Empty;

        public SignedDocumentStatus Status { get; set; } = SignedDocumentStatus.New;
    }
}
