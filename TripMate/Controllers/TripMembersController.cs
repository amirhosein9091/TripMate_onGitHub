
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class TripMembersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TripMembersController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Create(int tripId)
        {
            var userId = _userManager.GetUserId(User);

            var isAdmin = User.IsInRole("Admin");
            var trip = await _context.Trips.FirstOrDefaultAsync(
                t => t.Id == tripId && (isAdmin || t.OwnerId == userId));

            if (trip == null)
                return NotFound();

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            int tripId, string? email)
        {
            var userId = _userManager.GetUserId(User);

            var isAdmin = User.IsInRole("Admin");
            var trip = await _context.Trips.FirstOrDefaultAsync(
                t => t.Id == tripId && (isAdmin || t.OwnerId == userId));

            if (trip == null)
                return NotFound();

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;

            if (string.IsNullOrWhiteSpace(email))
            {
                ModelState.AddModelError(
                    "Email", "ایمیل کاربر را وارد کن.");

                return View();
            }

            email = email.Trim();

            var invitedUser = await _userManager.FindByEmailAsync(email);

            if (invitedUser == null)
            {
                ModelState.AddModelError(
                    "Email",
                    "کاربری با این ایمیل پیدا نشد. ابتدا باید ثبت‌نام کند.");

                return View();
            }

            if (invitedUser.Id == userId)
            {
                ModelState.AddModelError(
                    "Email",
                    "نمی‌توانی خودت را دوباره به سفر اضافه کنی.");

                return View();
            }

            var alreadyMember = await _context.TripMembers.AnyAsync(
                m => m.TripId == tripId && m.UserId == invitedUser.Id);

            if (alreadyMember)
            {
                ModelState.AddModelError(
                    "Email",
                    "این کاربر قبلاً به سفر اضافه شده است.");

                return View();
            }

            var member = new TripMember
            {
                TripId = tripId,
                UserId = invitedUser.Id,
                FullName = invitedUser.FullName
                    ?? invitedUser.Email
                    ?? email,
                Role = "عضو",
                JoinedAt = DateTime.UtcNow
            };

            _context.TripMembers.Add(member);
            await _context.SaveChangesAsync();

            return RedirectToAction(
                "Details", "Trips", new { id = tripId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = _userManager.GetUserId(User);

            // پیدا کردن عضویت و بررسی مالکیت سفر
            var member = await _context.TripMembers
                .Include(m => m.Trip)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (member == null)
                return NotFound();

            // فقط مالک سفر اجازه حذف عضو را دارد
            if (member.Trip.OwnerId != userId && !User.IsInRole("Admin"))
                return Forbid();

            // جلوگیری از حذف مالک به‌عنوان عضو
            if (member.UserId == userId)
                return BadRequest("مالک سفر را نمی‌توان از اعضا حذف کرد.");

            int tripId = member.TripId;

            _context.TripMembers.Remove(member);
            await _context.SaveChangesAsync();

            return RedirectToAction("Details", "Trips", new { id = tripId });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Leave(int tripId)
        {
            var userId = _userManager.GetUserId(User);

            if (userId == null)
                return Challenge();

            // پیدا کردن سفر
            var trip = await _context.Trips
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return NotFound();

            // جلوگیری از خروج مالک از سفر خودش
            if (trip.OwnerId == userId)
                return Forbid();

            // پیدا کردن عضویت کاربر در این سفر
            var member = await _context.TripMembers
                .FirstOrDefaultAsync(m =>
                    m.TripId == tripId &&
                    m.UserId == userId);

            if (member == null)
                return NotFound();

            // حذف فقط عضویت خود کاربر
            _context.TripMembers.Remove(member);

            await _context.SaveChangesAsync();

            return RedirectToAction("Index", "Trips");
        }

    }
}
