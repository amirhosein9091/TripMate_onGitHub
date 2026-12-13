using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class TripsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;
        public TripsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
        }

        private string? CurrentUserId()
        {
            return _userManager.GetUserId(User);
        }

        // فقط مالک سفر را برمی‌گرداند
        private async Task<Trip?> GetOwnedTrip(int id)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return null;

            var isAdmin = User.IsInRole("Admin");
            return await _context.Trips.FirstOrDefaultAsync(
                t => t.Id == id && (isAdmin || t.OwnerId == userId));
        }

        private static bool IsValidCoordinate(decimal lat, decimal lng) =>
            lat >= -90 && lat <= 90 && lng >= -180 && lng <= 180;

        // اعتبارسنجی مختصات مبدأ و مقصد (هر دو اجباری هستند)
        private void ValidateLocations(Trip trip)
        {
            if (!trip.OriginLatitude.HasValue || !trip.OriginLongitude.HasValue)
            {
                ModelState.AddModelError(
                    nameof(trip.OriginLatitude),
                    "مبدأ را روی نقشه انتخاب کن.");
            }
            else if (!IsValidCoordinate(
                trip.OriginLatitude.Value,
                trip.OriginLongitude.Value))
            {
                ModelState.AddModelError(
                    nameof(trip.OriginLatitude),
                    "مختصات مبدأ معتبر نیست.");
            }

            if (!trip.DestinationLatitude.HasValue || !trip.DestinationLongitude.HasValue)
            {
                ModelState.AddModelError(
                    nameof(trip.DestinationLatitude),
                    "مقصد را روی نقشه انتخاب کن.");
            }
            else if (!IsValidCoordinate(
                trip.DestinationLatitude.Value,
                trip.DestinationLongitude.Value))
            {
                ModelState.AddModelError(
                    nameof(trip.DestinationLatitude),
                    "مختصات مقصد معتبر نیست.");
            }
        }

        // کپی فیلدهای قابل ویرایش از فرم به رکورد دیتابیس
        private static void CopyEditableFields(Trip target, Trip source)
        {
            target.Title = source.Title;
            target.Destination = source.Destination;
            target.Description = source.Description;
            target.StartDate = source.StartDate;
            target.EndDate = source.EndDate;
            target.Origin = source.Origin;
            target.OriginLatitude = source.OriginLatitude;
            target.OriginLongitude = source.OriginLongitude;
            target.DestinationLatitude = source.DestinationLatitude;
            target.DestinationLongitude = source.DestinationLongitude;
        }

        // نمایش فرم ثبت سفر
        [HttpGet]
        public IActionResult Create()
        {
            return View(new Trip());
        }

        // ثبت سفر جدید
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Trip trip)
        {
            // تاریخ پایان را خود Trip.Validate() بررسی می‌کند.
            ValidateLocations(trip);

            if (!ModelState.IsValid)
                return View(trip);

            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            // جلوگیری از overposting روی فیلدهای سیستمی
            trip.Id = 0;
            trip.OwnerId = userId;
            trip.CreatedAt = DateTime.UtcNow;
            trip.FinalDestinationOptionId = null;

            _context.Trips.Add(trip);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // نمایش سفرهای مالک و سفرهایی که کاربر عضو آن‌هاست
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var isAdmin = User.IsInRole("Admin");
            var trips = await _context.Trips
                .Where(t =>
                    isAdmin ||
                    t.OwnerId == userId ||
                    _context.TripMembers.Any(m =>
                        m.TripId == t.Id &&
                        m.UserId == userId))
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            ViewBag.CurrentUserId = userId;

            return View(trips);
        }

        // نمایش جزئیات سفر
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var isAdmin = User.IsInRole("Admin");
            var trip = await _context.Trips
                .Include(t => t.Owner)
                .FirstOrDefaultAsync(t =>
                    t.Id == id &&
                    (isAdmin || t.OwnerId == userId ||
                     _context.TripMembers.Any(m =>
                         m.TripId == t.Id &&
                         m.UserId == userId)));

            if (trip == null)
                return NotFound();

            ViewBag.Members = await _context.TripMembers
                .Where(m => m.TripId == trip.Id)
                .Include(m => m.User)
                .OrderBy(m => m.JoinedAt)
                .ToListAsync();

            ViewBag.IsOwner = trip.OwnerId == userId || User.IsInRole("Admin");

            return View(trip);
        }

        // فقط مالک می‌تواند فرم ویرایش را ببیند
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var trip = await GetOwnedTrip(id);

            if (trip == null)
                return NotFound();

            return View(trip);
        }

        // ذخیره تغییرات سفر؛ فقط برای مالک
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Trip trip)
        {
            if (id != trip.Id)
                return NotFound();

            var existingTrip = await GetOwnedTrip(id);

            if (existingTrip == null)
                return NotFound();

            // تاریخ پایان را خود Trip.Validate() بررسی می‌کند.
            ValidateLocations(trip);

            if (!ModelState.IsValid)
            {
                // حفظ اطلاعات واردشده در فرم (بدون ذخیره در دیتابیس)
                CopyEditableFields(existingTrip, trip);

                return View(existingTrip);
            }

            CopyEditableFields(existingTrip, trip);

            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // فقط مالک می‌تواند سفر را حذف کند
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var trip = await GetOwnedTrip(id);

            if (trip == null)
                return NotFound();

            // نام فایل‌ها را قبل از حذف رکوردها نگه می‌داریم
            var photoFiles = await _context.TripPhotos
                .Where(p => p.TripId == id)
                .Select(p => p.FileName)
                .ToListAsync();

            _context.Trips.Remove(trip);
            await _context.SaveChangesAsync();

            var folder = Path.Combine(_env.ContentRootPath, "App_Data", "TripPhotos");

            foreach (var fileName in photoFiles)
            {
                try
                {
                    var path = Path.Combine(folder, Path.GetFileName(fileName));
                    if (System.IO.File.Exists(path))
                        System.IO.File.Delete(path);
                }
                catch
                {
                    // خطا در حذف فایل نباید جلوی حذف سفر را بگیرد
                }
            }

            return RedirectToAction(nameof(Index));
        }
    }
}