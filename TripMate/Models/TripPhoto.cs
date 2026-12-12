
using System;
using System.ComponentModel.DataAnnotations;

namespace TripMate.Models
{
    public class TripPhoto
    {
        public int Id { get; set; }

        [Required]
        public int TripId { get; set; }

        public Trip? Trip { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        public ApplicationUser? UploadedBy { get; set; }

        [Required]
        [StringLength(255)]
        public string FileName { get; set; } = string.Empty;

        [StringLength(255)]
        public string? OriginalFileName { get; set; }

        [StringLength(500)]
        public string? Caption { get; set; }

        public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    }
}
