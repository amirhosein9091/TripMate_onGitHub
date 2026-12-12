
using System;
using System.ComponentModel.DataAnnotations;

namespace TripMate.Models
{
    public class TripMember
    {
        public int Id { get; set; }

        [Required]
        public int TripId { get; set; }

        public Trip Trip { get; set; } = null!;

        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Role { get; set; }

        public DateTime JoinedAt { get; set; } = DateTime.UtcNow;
        public string? UserId { get; set; }

        public ApplicationUser? User { get; set; }
    }
}
