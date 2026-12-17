using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class TripRoutePointsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TripRoutePointsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private string? CurrentUserId()
        {
            return _userManager.GetUserId(User);
        }

        private async Task<bool> CanAccessTrip(int tripId, string userId)
        {
            var isAdmin = User.IsInRole("Admin");
            return await _context.Trips.AnyAsync(t =>
                t.Id == tripId &&
                (isAdmin || t.OwnerId == userId ||
                 _context.TripMembers.Any(m =>
                     m.TripId == tripId &&
                     m.UserId == userId)));
        }

        private static double DistanceKm(
            double lat1, double lon1, double lat2, double lon2)
        {
            const double r = 6371.0;
            var dLat = (lat2 - lat1) * Math.PI / 180.0;
            var dLon = (lon2 - lon1) * Math.PI / 180.0;
            var a = Math.Pow(Math.Sin(dLat / 2), 2) +
                    Math.Cos(lat1 * Math.PI / 180.0) *
                    Math.Cos(lat2 * Math.PI / 180.0) *
                    Math.Pow(Math.Sin(dLon / 2), 2);
            return 2 * r * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        // Order همه نقاط را بر اساس فاصله از مبدأ سفر از نو می‌چیند.
        private static void ApplyDistanceOrder(
            Trip trip, List<TripRoutePoint> points)
        {
            List<TripRoutePoint> ordered;

            if (trip.OriginLatitude.HasValue && trip.OriginLongitude.HasValue)
            {
                var oLat = (double)trip.OriginLatitude.Value;
                var oLng = (double)trip.OriginLongitude.Value;

                ordered = points
                    .OrderBy(p => p.Latitude.HasValue && p.Longitude.HasValue
                        ? DistanceKm(
                            oLat, oLng,
                            (double)p.Latitude.Value,
                            (double)p.Longitude.Value)
                        : double.MaxValue)
                    .ThenBy(p => p.VisitDateTime)
                    .ThenBy(p => p.Id)
                    .ToList();
            }
            else
            {
                // مبدأ ندارد: ترتیب فعلی حفظ می‌شود و نقطه جدید (Order=0) آخر می‌رود.
                ordered = points
                    .OrderBy(p => p.Order == 0 ? int.MaxValue : p.Order)
                    .ThenBy(p => p.VisitDateTime)
                    .ToList();
            }

            for (var i = 0; i < ordered.Count; i++)
                ordered[i].Order = i + 1;
        }

        // نمایش نقاط مسیر سفر
        public async Task<IActionResult> Index(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            if (!await CanAccessTrip(tripId, userId))
                return Forbid();

            var trip = await _context.Trips
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return NotFound();

            var points = await _context.TripRoutePoints
                .AsNoTracking()
                .Where(p => p.TripId == tripId)
                .OrderBy(p => p.Order)
                .ThenBy(p => p.VisitDateTime)
                .ToListAsync();

            ViewBag.TripId = tripId;
            ViewBag.TripTitle = trip.Title;
            ViewBag.Origin = trip.Origin;
            ViewBag.OriginLatitude = trip.OriginLatitude;
            ViewBag.OriginLongitude = trip.OriginLongitude;
            ViewBag.Destination = trip.Destination;
            ViewBag.DestinationLatitude = trip.DestinationLatitude;
            ViewBag.DestinationLongitude = trip.DestinationLongitude;
            ViewBag.IsOwner = trip.OwnerId == userId || User.IsInRole("Admin");

            return View(points);
        }

        // نمایش فرم ثبت نقطه جدید
        public async Task<IActionResult> Create(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            if (!await CanAccessTrip(tripId, userId))
                return Forbid();

            var tripExists = await _context.Trips
                .AnyAsync(t => t.Id == tripId);

            if (!tripExists)
                return NotFound();

            ViewBag.TripId = tripId;

            return View(new TripRoutePoint
            {
                TripId = tripId,
                VisitDateTime = DateTime.Now
            });
        }

        // ثبت نقطه جدید
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            int tripId,
            TripRoutePoint model)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            if (!await CanAccessTrip(tripId, userId))
                return Forbid();

            var trip = await _context.Trips
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return NotFound();

            model.Id = 0;
            model.TripId = tripId;

            if (model.Latitude.HasValue &&
                (model.Latitude.Value < -90 ||
                 model.Latitude.Value > 90))
            {
                ModelState.AddModelError(
                    nameof(model.Latitude),
                    "عرض جغرافیایی باید بین ۹۰- و ۹۰ باشد.");
            }

            if (model.Longitude.HasValue &&
                (model.Longitude.Value < -180 ||
                 model.Longitude.Value > 180))
            {
                ModelState.AddModelError(
                    nameof(model.Longitude),
                    "طول جغرافیایی باید بین ۱۸۰- و ۱۸۰ باشد.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.TripId = tripId;
                return View(model);
            }

            var points = await _context.TripRoutePoints
                .Where(p => p.TripId == tripId)
                .ToListAsync();

            model.CreatedAt = DateTime.UtcNow;
            points.Add(model);
            ApplyDistanceOrder(trip, points);

            _context.TripRoutePoints.Add(model);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "نقطه مسیر با موفقیت ثبت شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }

        // حذف نقطه از مسیر سفر
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            if (!await CanAccessTrip(tripId, userId))
                return Forbid();

            var points = await _context.TripRoutePoints
                .Where(p => p.TripId == tripId)
                .OrderBy(p => p.Order)
                .ThenBy(p => p.VisitDateTime)
                .ThenBy(p => p.Id)
                .ToListAsync();

            var point = points.FirstOrDefault(p => p.Id == id);

            if (point == null)
                return NotFound();

            points.Remove(point);
            _context.TripRoutePoints.Remove(point);

            // شماره‌گذاری مجدد بدون به‌هم‌زدن ترتیب فعلی؛ همه در یک ذخیره
            for (var i = 0; i < points.Count; i++)
                points[i].Order = i + 1;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "نقطه مسیر با موفقیت حذف شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }

        // افزودن مکان پیشنهادی به نقاط مسیر (بر اساس فاصله از مبدأ جایگذاری می‌شود)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddSuggested(
            int tripId,
            string name,
            double latitude,
            double longitude,
            string? description)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Unauthorized();

            name = (name ?? "").Trim();

            if (name.Length == 0 || name.Length > 150)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "نام مکان نامعتبر است (حداکثر ۱۵۰ کاراکتر)."
                });
            }

            description = description?.Trim();
            if (description != null && description.Length > 1000)
                description = description[..1000];

            if (!double.IsFinite(latitude) || !double.IsFinite(longitude) ||
                latitude < -90 || latitude > 90 ||
                longitude < -180 || longitude > 180)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "مختصات مکان معتبر نیست."
                });
            }

            if (!await CanAccessTrip(tripId, userId))
                return Forbid();

            var trip = await _context.Trips
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return NotFound();

            var lat = Math.Round((decimal)latitude, 7);
            var lng = Math.Round((decimal)longitude, 7);

            var existing = await _context.TripRoutePoints
                .Where(p => p.TripId == tripId)
                .ToListAsync();

            if (existing.Any(p =>
                    p.Name == name &&
                    p.Latitude == lat &&
                    p.Longitude == lng))
            {
                return Conflict(new
                {
                    success = false,
                    message = "این مکان قبلاً به نقاط سفر اضافه شده است."
                });
            }

            var point = new TripRoutePoint
            {
                TripId = tripId,
                Name = name,
                Description = description,
                Latitude = lat,
                Longitude = lng,
                VisitDateTime = DateTime.Now,
                CreatedAt = DateTime.UtcNow
            };

            existing.Add(point);
            ApplyDistanceOrder(trip, existing);

            _context.TripRoutePoints.Add(point);
            await _context.SaveChangesAsync();

            return Json(new
            {
                success = true,
                message = "مکان به نقاط سفر اضافه شد.",
                id = point.Id,
                date = point.VisitDateTime.ToString("yyyy/MM/dd - HH:mm"),
                orderedIds = existing
                    .OrderBy(p => p.Order)
                    .Select(p => p.Id)
                    .ToList()
            });
        }
    }
}