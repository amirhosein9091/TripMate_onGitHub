using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TripMate.Models
{
    public class Trip : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "عنوان سفر الزامی است.")]
        [StringLength(100, ErrorMessage = "عنوان سفر نمی‌تواند بیشتر از ۱۰۰ کاراکتر باشد.")]
        public string Title { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "توضیحات نمی‌تواند بیشتر از ۱۰۰۰ کاراکتر باشد.")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "مقصد سفر الزامی است.")]
        [StringLength(150, ErrorMessage = "مقصد نمی‌تواند بیشتر از ۱۵۰ کاراکتر باشد.")]
        public string Destination { get; set; } = string.Empty;

        [Display(Name = "مبدأ سفر")]
        [StringLength(150)]
        public string? Origin { get; set; }

        [Display(Name = "عرض جغرافیایی مبدأ")]
        [Column(TypeName = "decimal(10,7)")]
        public decimal? OriginLatitude { get; set; }

        [Display(Name = "طول جغرافیایی مبدأ")]
        [Column(TypeName = "decimal(10,7)")]
        public decimal? OriginLongitude { get; set; }

        [Display(Name = "عرض جغرافیایی مقصد")]
        [Column(TypeName = "decimal(10,7)")]
        public decimal? DestinationLatitude { get; set; }

        [Display(Name = "طول جغرافیایی مقصد")]
        [Column(TypeName = "decimal(10,7)")]
        public decimal? DestinationLongitude { get; set; }

        [Required(ErrorMessage = "تاریخ شروع سفر الزامی است.")]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [Required(ErrorMessage = "تاریخ پایان سفر الزامی است.")]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public string? OwnerId { get; set; }

        public ApplicationUser? Owner { get; set; }

        // شناسه مقصد نهایی انتخاب‌شده از نظرسنجی
        public int? FinalDestinationOptionId { get; set; }

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (EndDate.Date < StartDate.Date)
            {
                yield return new ValidationResult(
                    "تاریخ پایان سفر نمی‌تواند قبل از تاریخ شروع باشد.",
                    new[] { nameof(EndDate) });
            }
        }
    }
}