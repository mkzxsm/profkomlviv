using System.ComponentModel.DataAnnotations;

namespace ProfkomBackend.Services.Signature
{
    public class SignatureOptions
    {
        public const string SectionName = "Signature";

        /// <summary>Провайдер для нових сесій підписання.</summary>
        [Required]
        public string DefaultProvider { get; set; } = DiiaSignatureProvider.ProviderName;

        /// <summary>
        /// Корінь сховища підписаних контейнерів, відносно ContentRoot (або абсолютний шлях).
        /// Має бути поза публічними теками (uploads, wwwroot): NFR-SEC-4, FR-STORE-3.
        /// </summary>
        [Required]
        public string StorageRoot { get; set; } = "storage/signed_statements";

        /// <summary>
        /// Скільки хвилин після підписання користувач може анонімно завантажити свій контейнер за sessionId.
        /// Пізніше файл доступний лише адміністратору.
        /// </summary>
        [Range(0, 24 * 60)]
        public int PublicDownloadMinutes { get; set; } = 30;

        /// <summary>Як довго фоновий процес опитує незавершені сесії (провайдер тримає результат обмежений час).</summary>
        [Range(1, 30)]
        public int PendingSessionTrackingDays { get; set; } = 2;

        [Range(10, 3600)]
        public int BackgroundPollSeconds { get; set; } = 60;
    }
}
