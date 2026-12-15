using System.ComponentModel.DataAnnotations;

namespace TripMate.Models
{
    public class PendingRegistration
    {
        public Guid Id { get; set; }

        [Required]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(256)]
        public string NormalizedEmail { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [StringLength(512)]
        public string PasswordHash { get; set; } = string.Empty;

        [Required]
        [StringLength(64)]
        public string TokenHash { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; }

        public DateTime ExpiresAtUtc { get; set; }
    }
}
