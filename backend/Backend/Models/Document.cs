using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;
using ProfkomBackend.Utils;

namespace ProfkomBackend.Models
{
    public class Document
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(FieldLimits.Title)]
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Required]
        public string FilePath { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public DateTime CreatedAt { get; set; }

        public DateTime? UpdatedAt { get; set; }

        public int? CreatedByAdminId { get; set; }

        [JsonIgnore]
        public Admin? CreatedByAdmin { get; set; }

        [NotMapped]
        public string? CreatedByAdminUsername => CreatedByAdmin?.Username;
    }
}