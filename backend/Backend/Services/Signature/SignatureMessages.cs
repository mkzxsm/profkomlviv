namespace ProfkomBackend.Services.Signature
{
    /// <summary>Тексти для користувача (FR-DIIA-5).</summary>
    public static class SignatureMessages
    {
        public static string For(SignatureStatus status, string? failureReason) => status switch
        {
            SignatureStatus.Pending => "Відскануйте QR-код у застосунку Дія або відкрийте посилання на телефоні.",
            SignatureStatus.Processing => "Підтвердіть підписання в застосунку Дія.",
            SignatureStatus.Signed => "Заяву успішно підписано.",
            SignatureStatus.Refused => "Ви скасували підписання в застосунку Дія. Спробуйте ще раз.",
            SignatureStatus.Expired => "Час на підписання минув. Спробуйте ще раз.",
            SignatureStatus.Rejected when failureReason == "SignerMismatch" =>
                "Заяву підписано не тією особою: РНОКПП у Дії не збігається з указаним у заяві.",
            SignatureStatus.Rejected => "Не вдалося перевірити підпис. Спробуйте ще раз.",
            _ => "Невідомий статус підписання."
        };
    }
}
