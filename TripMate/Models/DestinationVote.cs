
using System;
using System.ComponentModel.DataAnnotations;

namespace TripMate.Models
{
    public class DestinationVote
    {
        public int Id { get; set; }

        [Required]
        public int DestinationOptionId { get; set; }

        public DestinationOption DestinationOption { get; set; } = null!;

        [Required]
        public string UserId { get; set; } = string.Empty;

        public ApplicationUser User { get; set; } = null!;

        public DateTime VotedAt { get; set; } = DateTime.UtcNow;
    }
}
