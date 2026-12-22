using Microsoft.EntityFrameworkCore;
using ProfkomBackend.Models;
using ProfkomBackend.Utils;

namespace ProfkomBackend.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> opts) : base(opts) { }

        public DbSet<Admin> Admins { get; set; }
        public DbSet<News> News { get; set; }
        public DbSet<NewsImage> NewsImages { get; set; } // <--- НОВЕ ПОЛЕ
        public DbSet<ContactMessage> ContactMessages { get; set; }
        public DbSet<Team> Team { get; set; }
        public DbSet<Faculty> Faculties { get; set; }
        public DbSet<Department> Departments { get; set; }
        public DbSet<Document> Documents { get; set; }
        public DbSet<SignatureRecord> SignatureRecords { get; set; }
        public DbSet<DocumentTemplate> DocumentTemplates { get; set; }
        public DbSet<DocumentTemplateField> DocumentTemplateFields { get; set; }
        public DbSet<FieldValidationRule> FieldValidationRules { get; set; }
        public DbSet<TemporaryDocumentInstance> TemporaryDocumentInstances { get; set; }

        public override int SaveChanges()
        {
            NormalizeInvalidDateTimes();
            return base.SaveChanges();
        }

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            NormalizeInvalidDateTimes();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            NormalizeInvalidDateTimes();
            return base.SaveChangesAsync(cancellationToken);
        }

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            NormalizeInvalidDateTimes();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private const int MySqlDatetimeMinYear = 1000;

        private void NormalizeInvalidDateTimes()
        {
            var replacement = DateTime.UtcNow;

            foreach (var entry in ChangeTracker.Entries())
            {
                if (entry.State is not (EntityState.Added or EntityState.Modified))
                    continue;

                foreach (var property in entry.Properties)
                {
                    var clrType = property.Metadata.ClrType;
                    if (clrType != typeof(DateTime) && clrType != typeof(DateTime?))
                        continue;

                    if (property.CurrentValue is DateTime dt && dt.Year < MySqlDatetimeMinYear)
                    {
                        property.CurrentValue = replacement;
                    }
                }
            }
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Налаштування для Факультетів
            modelBuilder.Entity<Faculty>()
                .HasOne(f => f.Head)
                .WithMany()
                .HasForeignKey(f => f.HeadId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            // Налаштування для Новин (Каскадне видалення картинок)
            modelBuilder.Entity<News>()
                .HasMany(n => n.Images)
                .WithOne(i => i.News)
                .HasForeignKey(i => i.NewsId)
                .OnDelete(DeleteBehavior.Cascade);
            // Ліміти коротких рядків (назви, пошти, адреси, URL)
            modelBuilder.Entity<News>().Property(n => n.Title).HasMaxLength(FieldLimits.Title);
            modelBuilder.Entity<Document>().Property(d => d.Title).HasMaxLength(FieldLimits.Title);
            modelBuilder.Entity<Team>().Property(t => t.Name).HasMaxLength(FieldLimits.PersonName);
            modelBuilder.Entity<Team>().Property(t => t.Position).HasMaxLength(FieldLimits.Position);
            modelBuilder.Entity<Team>().Property(t => t.Email).HasMaxLength(FieldLimits.Email);
            modelBuilder.Entity<Department>().Property(d => d.Name).HasMaxLength(FieldLimits.StructureName);
            modelBuilder.Entity<Department>().Property(f => f.Instagram_Link).HasMaxLength(FieldLimits.Url);
            modelBuilder.Entity<Department>().Property(f => f.Telegram_Link).HasMaxLength(FieldLimits.Url);
            modelBuilder.Entity<Department>().Property(f => f.TikTok_Link).HasMaxLength(FieldLimits.Url);
            modelBuilder.Entity<Faculty>().Property(f => f.Name).HasMaxLength(FieldLimits.StructureName);
            modelBuilder.Entity<Faculty>().Property(f => f.Address).HasMaxLength(FieldLimits.Address);
            modelBuilder.Entity<Faculty>().Property(f => f.Room).HasMaxLength(FieldLimits.Room);
            modelBuilder.Entity<Faculty>().Property(f => f.Schedule).HasMaxLength(FieldLimits.Schedule);
            modelBuilder.Entity<Faculty>().Property(f => f.Instagram_Link).HasMaxLength(FieldLimits.Url);
            modelBuilder.Entity<Faculty>().Property(f => f.Telegram_Link).HasMaxLength(FieldLimits.Url);
            modelBuilder.Entity<Faculty>().Property(f => f.TikTok_Link).HasMaxLength(FieldLimits.Url);
            modelBuilder.Entity<Admin>().Property(a => a.Username).HasMaxLength(FieldLimits.AdminUsername);

            modelBuilder.Entity<News>()
                .HasOne(n => n.CreatedByAdmin)
                .WithMany(a => a.PublishedNews)
                .HasForeignKey(n => n.CreatedByAdminId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Document>()
                .HasOne(d => d.CreatedByAdmin)
                .WithMany(a => a.UploadedDocuments)
                .HasForeignKey(d => d.CreatedByAdminId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);

            // Реєстр підписів (Дія.Підпис тощо)
            var sig = modelBuilder.Entity<SignatureRecord>();
            sig.Property(s => s.SessionId).HasMaxLength(64).IsRequired();
            sig.Property(s => s.Provider).HasMaxLength(32).IsRequired();
            sig.Property(s => s.DocumentInstanceId).HasMaxLength(100).IsRequired();
            sig.Property(s => s.DocumentType).HasMaxLength(100);
            sig.Property(s => s.StorageCategory).HasMaxLength(32);
            sig.Property(s => s.FileName).HasMaxLength(100);
            sig.Property(s => s.Sha256).HasMaxLength(64).IsRequired();
            sig.Property(s => s.Kupyna256).HasMaxLength(64);
            sig.Property(s => s.Status).HasMaxLength(16).IsRequired();
            sig.Property(s => s.FailureReason).HasMaxLength(64);
            sig.Property(s => s.SignerFullName).HasMaxLength(300);
            sig.Property(s => s.SignerRnokpp).HasMaxLength(10);
            sig.Property(s => s.SignerCertSerial).HasMaxLength(100);
            sig.Property(s => s.SignerCertIssuer).HasMaxLength(1000);
            sig.Property(s => s.ContainerFormat).HasMaxLength(16);
            sig.Property(s => s.ContainerPath).HasMaxLength(300);
            sig.Property(s => s.ContainerSha256).HasMaxLength(64);
            sig.HasIndex(s => s.SessionId).IsUnique();
            sig.HasIndex(s => s.DocumentInstanceId);
            sig.HasIndex(s => s.CreatedAtUtc);
            sig.HasIndex(s => s.TemplateId);
            sig.HasOne(s => s.Template)
                .WithMany(t => t.SignatureRecords)
                .HasForeignKey(s => s.TemplateId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
            sig.HasOne(s => s.TemporaryInstance)
                .WithMany(i => i.SignatureRecords)
                .HasForeignKey(s => s.TemporaryInstanceId)
                .OnDelete(DeleteBehavior.SetNull)
                .IsRequired(false);

            ConfigureDocumentWorkflow(modelBuilder);
        }

        private static void ConfigureDocumentWorkflow(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<DocumentTemplate>(e =>
            {
                e.ToTable("DocumentTemplates");
                e.HasIndex(t => t.Slug).IsUnique();
                e.Property(t => t.DefaultOutputFormat).HasConversion<string>().HasMaxLength(16);
                e.Property(t => t.AllowedOutputFormats).HasMaxLength(64);
                e.Property(t => t.SourceFilePath).HasMaxLength(FieldLimits.Url);
                e.HasOne(t => t.CreatedByAdmin)
                    .WithMany(a => a.CreatedTemplates)
                    .HasForeignKey(t => t.CreatedByAdminId)
                    .OnDelete(DeleteBehavior.Restrict);
                e.HasMany(t => t.Fields)
                    .WithOne(f => f.Template)
                    .HasForeignKey(f => f.TemplateId)
                    .OnDelete(DeleteBehavior.Cascade);
                e.HasMany(t => t.Instances)
                    .WithOne(i => i.Template)
                    .HasForeignKey(i => i.TemplateId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<DocumentTemplateField>(e =>
            {
                e.ToTable("DocumentTemplateFields");
                e.HasIndex(f => new { f.TemplateId, f.OccurrenceIndex }).IsUnique();
                e.HasIndex(f => f.LinkedGroupId);
                e.HasIndex(f => new { f.TemplateId, f.FieldKey });
                e.HasMany(f => f.ValidationRules)
                    .WithOne(r => r.Field)
                    .HasForeignKey(r => r.FieldId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<FieldValidationRule>(e =>
            {
                e.ToTable("FieldValidationRules");
                e.Property(r => r.RuleType).HasConversion<string>().HasMaxLength(32);
                e.HasIndex(r => new { r.FieldId, r.RuleType }).IsUnique();
            });

            modelBuilder.Entity<TemporaryDocumentInstance>(e =>
            {
                e.ToTable("TemporaryDocumentInstances");
                e.Property(i => i.Status).HasConversion<string>().HasMaxLength(32);
                e.Property(i => i.Sha256Hash).HasMaxLength(64);
                e.Property(i => i.TempFilePath).HasMaxLength(FieldLimits.Url);
                e.HasIndex(i => i.ExpiresAt);
                e.HasIndex(i => i.Status);
                e.HasIndex(i => i.Sha256Hash);
            });
        }
    }
}
