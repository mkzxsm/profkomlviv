using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using ProfkomBackend.Utils;

namespace ProfkomBackend.Models
{
    public class Admin
    {
        [Key]
        public int Id { get; set; }
        [Required, MaxLength(FieldLimits.AdminUsername)]
        [RegularExpression(FieldLimits.EmailPattern, ErrorMessage = FieldLimits.EmailFormatMessage)]
        public string Username { get; set; } = string.Empty;
        [Required]
        [JsonIgnore]
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "admin";

        [JsonIgnore]
        public ICollection<DocumentTemplate> CreatedTemplates { get; set; } = new List<DocumentTemplate>();

        [JsonIgnore]
        public ICollection<News> PublishedNews { get; set; } = new List<News>();

        [JsonIgnore]
        public ICollection<Document> UploadedDocuments { get; set; } = new List<Document>();
    }
}
