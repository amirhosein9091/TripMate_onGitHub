
using System;
using System.ComponentModel.DataAnnotations;

namespace TripMate.Models
{
    public class TripInvitation
    {
        public int Id { get; set; }

        [Required]
        public int TripId { get; set; }

        public Trip Trip { get; set; } = null!;

        [Required]
        public string InvitedUserId { get; set; } = string.Empty;

        public ApplicationUser InvitedUser { get; set; } = null!;

        [Required]
        public string InvitedByUserId { get; set; } = string.Empty;

        public ApplicationUser InvitedByUser { get; set; } = null!;

        [Required]
        [StringLength(20)]
        public string Status { get; set; } = "Pending";

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? RespondedAt { get; set; }
    }
}
