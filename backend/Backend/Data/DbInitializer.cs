using BCrypt.Net;
using ProfkomBackend.Models;

namespace ProfkomBackend.Data
{
    public static class DocumentSeedIds
    {
        public static readonly Guid UnionEntryTemplateId = Guid.Parse("a0e1c001-0001-4000-8000-000000000001");
        public static readonly Guid FullNameFieldId = Guid.Parse("a0e1c001-0001-4000-8000-000000000101");
        public static readonly Guid FacultyFieldId = Guid.Parse("a0e1c001-0001-4000-8000-000000000102");
        public static readonly Guid AcademicGroupFieldId = Guid.Parse("a0e1c001-0001-4000-8000-000000000103");
    }

    public static class DbInitializer
    {
        /// <summary>
        /// Створює першого адміністратора, якщо таблиця Admins порожня.
        /// Облікові дані беруться лише з конфігурації (змінні середовища
        /// Seed__AdminUsername / Seed__AdminPassword або user-secrets), ніколи з коду.
        /// Після першого входу пароль слід змінити.
        /// </summary>
        public static void Seed(AppDbContext db, IConfiguration config)
        {
            SeedAdmins(db, config);
            SeedUnionEntryTemplate(db);
        }

        private static void SeedAdmins(AppDbContext db, IConfiguration config)
        {
            if (db.Admins.Any()) return;

            var username = config["Seed:AdminUsername"]?.Trim();
            var password = config["Seed:AdminPassword"]?.Trim();

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            {
                Console.WriteLine("Admins table is empty and Seed:AdminUsername / Seed:AdminPassword are not set; no admin was created.");
                return;
            }

            db.Admins.Add(new Admin
            {
                Username = username,
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                Role = "admin"
            });
            db.SaveChanges();
        }

        private static void SeedUnionEntryTemplate(AppDbContext db)
        {
            if (db.DocumentTemplates.Any(t => t.Slug == "union-entry")) return;

            var createdByAdminId = db.Admins
                .OrderBy(a => a.Id)
                .Select(a => a.Id)
                .FirstOrDefault();

            if (createdByAdminId == 0) return;

            var now = DateTime.UtcNow;
            var template = new DocumentTemplate
            {
                Id = DocumentSeedIds.UnionEntryTemplateId,
                Slug = "union-entry",
                Title = "Вступ до профспілки",
                Subtitle = "Заява про вступ до Профкому студентів ЛНУ ім. Івана Франка",
                DefaultOutputFormat = DocumentOutputFormat.PDF,
                AllowedOutputFormats = "PDF,DOCX",
                SourceFilePath = "storage/templates/union-entry.docx",
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now,
                CreatedByAdminId = createdByAdminId,
                Fields = new List<DocumentTemplateField>
                {
                    CreateField(
                        DocumentSeedIds.FullNameFieldId,
                        occurrenceIndex: 0,
                        fieldKey: "full_name",
                        label: "ПІБ",
                        placeholder: "Франко Іван Якович",
                        underlineLength: 42,
                        FieldValidationRuleType.REQUIRED,
                        FieldValidationRuleType.TEXT_ONLY,
                        FieldValidationRuleType.FIT_UNDERLINE),
                    CreateField(
                        DocumentSeedIds.FacultyFieldId,
                        occurrenceIndex: 1,
                        fieldKey: "faculty",
                        label: "Факультет",
                        placeholder: "Філологічний факультет",
                        underlineLength: 36,
                        FieldValidationRuleType.REQUIRED,
                        FieldValidationRuleType.TEXT_ONLY,
                        FieldValidationRuleType.FIT_UNDERLINE),
                    CreateField(
                        DocumentSeedIds.AcademicGroupFieldId,
                        occurrenceIndex: 2,
                        fieldKey: "academic_group",
                        label: "Академічна група",
                        placeholder: "ФЛФ-11",
                        underlineLength: 14,
                        FieldValidationRuleType.REQUIRED,
                        FieldValidationRuleType.ALPHANUMERIC,
                        FieldValidationRuleType.FIT_UNDERLINE)
                }
            };

            db.DocumentTemplates.Add(template);
            db.SaveChanges();
        }

        private static DocumentTemplateField CreateField(
            Guid id,
            int occurrenceIndex,
            string fieldKey,
            string label,
            string placeholder,
            int underlineLength,
            params FieldValidationRuleType[] rules)
        {
            return new DocumentTemplateField
            {
                Id = id,
                OccurrenceIndex = occurrenceIndex,
                FieldKey = fieldKey,
                Label = label,
                Placeholder = placeholder,
                UnderlineLength = underlineLength,
                PreserveVisualLine = true,
                LinkedGroupId = null,
                ValidationRules = rules
                    .Select(rule => new FieldValidationRule { RuleType = rule })
                    .ToList()
            };
        }
    }
}
