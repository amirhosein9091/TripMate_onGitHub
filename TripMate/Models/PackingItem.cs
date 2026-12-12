
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TripMate.Models
{
    public class PackingItem
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        [Display(Name = "نام وسیله")]
        public string Name { get; set; } = string.Empty;

        [StringLength(300)]
        [Display(Name = "توضیحات")]
        public string? Description { get; set; }

        [Display(Name = "تعداد")]
        [Range(1, 1000)]
        public int Quantity { get; set; } = 1;

        [Display(Name = "آماده شده")]
        public bool IsPacked { get; set; } = false;

        [Display(Name = "مسئول آوردن")]
        public string? ResponsibleUserId { get; set; }

        [ForeignKey(nameof(ResponsibleUserId))]
        public ApplicationUser? ResponsibleUser { get; set; }

        [Required]
        public int TripId { get; set; }

        public Trip Trip { get; set; } = null!;

        public string AddedByUserId { get; set; } = string.Empty;

        [ForeignKey(nameof(AddedByUserId))]
        public ApplicationUser AddedByUser { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }
}
