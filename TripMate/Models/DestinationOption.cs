
using System;
using System.ComponentModel.DataAnnotations;

namespace TripMate.Models
{
    public class DestinationOption
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "نام مقصد الزامی است.")]
        [StringLength(150, ErrorMessage = "نام مقصد نمی‌تواند بیشتر از ۱۵۰ کاراکتر باشد.")]
        public string Name { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "توضیحات نمی‌تواند بیشتر از ۱۰۰۰ کاراکتر باشد.")]
        public string? Description { get; set; }

        public int TripId { get; set; }

        public Trip Trip { get; set; } = null!;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
