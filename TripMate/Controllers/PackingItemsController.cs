
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class PackingItemsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PackingItemsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private Task<string?> CurrentUserId()
        {
            return Task.FromResult(_userManager.GetUserId(User));
        }

        // بررسی دسترسی کاربر به سفر
        private async Task<Trip?> GetAccessibleTrip(
            int tripId,
            string userId)
        {
            var trip = await _context.Trips
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return null;

            if (User.IsInRole("Admin") || trip.OwnerId == userId)
                return trip;

            var isMember = await _context.TripMembers
                .AnyAsync(m =>
                    m.TripId == tripId &&
                    m.UserId == userId);

            return isMember ? trip : null;
        }

        // بررسی عضویت کاربر در سفر
        private async Task<bool> IsTripUser(
            int tripId,
            string ownerId,
            string userId)
        {
            if (ownerId == userId)
                return true;

            return await _context.TripMembers.AnyAsync(m =>
                m.TripId == tripId &&
                m.UserId == userId);
        }

        // بررسی اجازه ویرایش یا حذف وسیله
        private bool CanManageItem(
            PackingItem item,
            Trip trip,
            string userId)
        {
            return User.IsInRole("Admin") ||
                   trip.OwnerId == userId ||
                   item.AddedByUserId == userId;
        }

        // آماده‌سازی فهرست اعضای سفر برای انتخاب مسئول
        private async Task PrepareUsers(
            int tripId,
            string ownerId)
        {
            var users = await _context.Users
                .Where(u =>
                    u.Id == ownerId ||
                    _context.TripMembers.Any(m =>
                        m.TripId == tripId &&
                        m.UserId == u.Id))
                .OrderBy(u => u.FullName)
                .ToListAsync();

            ViewBag.TripUsers = users;
        }

        // نمایش فهرست وسایل سفر
        public async Task<IActionResult> Index(int tripId)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);

            if (trip == null)
                return NotFound();

            var items = await _context.PackingItems
                .Include(p => p.ResponsibleUser)
                .Include(p => p.AddedByUser)
                .Where(p => p.TripId == tripId)
                .OrderBy(p => p.IsPacked)
                .ThenBy(p => p.Name)
                .ToListAsync();

            ViewBag.TripId = tripId;
            ViewBag.TripTitle = trip.Title;
            ViewBag.IsOwner = trip.OwnerId == userId || User.IsInRole("Admin");

            return View(items);
        }

        // نمایش فرم ثبت وسیله
        [HttpGet]
        public async Task<IActionResult> Create(int tripId)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);

            if (trip == null)
                return NotFound();

            await PrepareUsers(tripId, trip.OwnerId);

            ViewBag.TripId = tripId;

            return View(new PackingItem
            {
                TripId = tripId,
                Quantity = 1
            });
        }

        // ثبت وسیله
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(PackingItem model)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(model.TripId, userId);

            if (trip == null)
                return NotFound();

            ModelState.Remove(nameof(PackingItem.Trip));
            ModelState.Remove(nameof(PackingItem.ResponsibleUser));
            ModelState.Remove(nameof(PackingItem.AddedByUser));
            ModelState.Remove(nameof(PackingItem.AddedByUserId));
            ModelState.Remove(nameof(PackingItem.Id));
            ModelState.Remove(nameof(PackingItem.CreatedAt));

            model.Name = model.Name?.Trim() ?? string.Empty;
            model.Description = model.Description?.Trim();

            if (!string.IsNullOrWhiteSpace(model.ResponsibleUserId))
            {
                var validUser = await IsTripUser(
                    model.TripId,
                    trip.OwnerId,
                    model.ResponsibleUserId);

                if (!validUser)
                {
                    ModelState.AddModelError(
                        nameof(model.ResponsibleUserId),
                        "مسئول انتخاب‌شده عضو این سفر نیست.");
                }
            }

            if (!ModelState.IsValid)
            {
                await PrepareUsers(model.TripId, trip.OwnerId);
                ViewBag.TripId = model.TripId;

                return View(model);
            }

            model.AddedByUserId = userId;
            model.CreatedAt = DateTime.Now;
            model.TripId = trip.Id;

            _context.PackingItems.Add(model);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "وسیله با موفقیت ثبت شد.";

            return RedirectToAction(
                nameof(Index),
                new { tripId = model.TripId });
        }

        // نمایش فرم ویرایش وسیله
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var item = await _context.PackingItems
                .FirstOrDefaultAsync(p => p.Id == id);

            if (item == null)
                return NotFound();

            var trip = await GetAccessibleTrip(item.TripId, userId);

            if (trip == null)
                return NotFound();

            if (!CanManageItem(item, trip, userId))
                return Forbid();

            await PrepareUsers(item.TripId, trip.OwnerId);

            ViewBag.TripId = item.TripId;
            ViewBag.TripTitle = trip.Title;

            return View(item);
        }

        // ذخیره تغییرات وسیله
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            PackingItem model)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var item = await _context.PackingItems
                .FirstOrDefaultAsync(p => p.Id == id);

            if (item == null)
                return NotFound();

            var trip = await GetAccessibleTrip(item.TripId, userId);

            if (trip == null)
                return NotFound();

            if (!CanManageItem(item, trip, userId))
                return Forbid();

            // اطلاعات سیستمی و روابط از درخواست کاربر پذیرفته نمی‌شوند.
            ModelState.Remove(nameof(PackingItem.Id));
            ModelState.Remove(nameof(PackingItem.TripId));
            ModelState.Remove(nameof(PackingItem.Trip));
            ModelState.Remove(nameof(PackingItem.ResponsibleUser));
            ModelState.Remove(nameof(PackingItem.AddedByUser));
            ModelState.Remove(nameof(PackingItem.AddedByUserId));
            ModelState.Remove(nameof(PackingItem.CreatedAt));

            model.Name = model.Name?.Trim() ?? string.Empty;
            model.Description = model.Description?.Trim();

            if (!string.IsNullOrWhiteSpace(model.ResponsibleUserId))
            {
                var validUser = await IsTripUser(
                    item.TripId,
                    trip.OwnerId,
                    model.ResponsibleUserId);

                if (!validUser)
                {
                    ModelState.AddModelError(
                        nameof(model.ResponsibleUserId),
                        "مسئول انتخاب‌شده عضو این سفر نیست.");
                }
            }

            if (!ModelState.IsValid)
            {
                model.Id = item.Id;
                model.TripId = item.TripId;
                model.AddedByUserId = item.AddedByUserId;
                model.CreatedAt = item.CreatedAt;

                await PrepareUsers(item.TripId, trip.OwnerId);

                ViewBag.TripId = item.TripId;
                ViewBag.TripTitle = trip.Title;

                return View(model);
            }

            // فقط فیلدهای مجاز تغییر می‌کنند.
            item.Name = model.Name;
            item.Description = model.Description;
            item.Quantity = model.Quantity;
            item.ResponsibleUserId = model.ResponsibleUserId;
            item.IsPacked = model.IsPacked;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "وسیله با موفقیت ویرایش شد.";

            return RedirectToAction(
                nameof(Index),
                new { tripId = item.TripId });
        }

        // تغییر وضعیت آماده‌شدن وسیله
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePacked(int id)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var item = await _context.PackingItems
                .FirstOrDefaultAsync(p => p.Id == id);

            if (item == null)
                return NotFound();

            var trip = await GetAccessibleTrip(item.TripId, userId);

            if (trip == null)
                return NotFound();

            item.IsPacked = !item.IsPacked;

            await _context.SaveChangesAsync();

            return RedirectToAction(
                nameof(Index),
                new { tripId = item.TripId });
        }

        // حذف وسیله؛ فقط صاحب سفر یا ثبت‌کننده وسیله
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = await CurrentUserId();

            if (userId == null)
                return Challenge();

            var item = await _context.PackingItems
                .FirstOrDefaultAsync(p => p.Id == id);

            if (item == null)
                return NotFound();

            var trip = await GetAccessibleTrip(item.TripId, userId);

            if (trip == null)
                return NotFound();

            if (!CanManageItem(item, trip, userId))
                return Forbid();

            var tripId = item.TripId;

            _context.PackingItems.Remove(item);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "وسیله حذف شد.";

            return RedirectToAction(
                nameof(Index),
                new { tripId });
        }
    }
}
