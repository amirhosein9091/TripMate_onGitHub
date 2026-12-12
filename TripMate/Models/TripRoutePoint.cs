
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
namespace TripMate.Models
{
    public class TripRoutePoint
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "نام مکان الزامی است.")]
        [StringLength(150, ErrorMessage = "نام مکان نمی‌تواند بیشتر از ۱۵۰ کاراکتر باشد.")]
        public string Name { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "توضیحات نمی‌تواند بیشتر از ۱۰۰۰ کاراکتر باشد.")]
        public string? Description { get; set; }

        [Required]
        public DateTime VisitDateTime { get; set; }

        public int Order { get; set; }

        // مختصات جغرافیایی برای نمایش نقطه روی نقشه
        [Column(TypeName = "decimal(10,7)")]
        public decimal? Latitude { get; set; }

        [Column(TypeName = "decimal(10,7)")]
        public decimal? Longitude { get; set; }

        public int TripId { get; set; }

        [ValidateNever]
        public Trip? Trip { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
