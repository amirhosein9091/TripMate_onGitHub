
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class TripInvitationsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public TripInvitationsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // ارسال دعوت‌نامه
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(int tripId, string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["Error"] = "ایمیل کاربر را وارد کنید.";
                return RedirectToAction(
                    "Details", "Trips", new { id = tripId });
            }

            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Challenge();

            var trip = await _context.Trips
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return NotFound();

            // فقط سازنده سفر اجازه ارسال دعوت‌نامه دارد.
            if (trip.OwnerId != currentUser.Id && !User.IsInRole("Admin"))
                return Forbid();

            var invitedUser =
                await _userManager.FindByEmailAsync(email.Trim());

            if (invitedUser == null)
            {
                TempData["Error"] = "کاربری با این ایمیل پیدا نشد.";
                return RedirectToAction(
                    "Details", "Trips", new { id = tripId });
            }

            if (invitedUser.Id == currentUser.Id)
            {
                TempData["Error"] = "نمی‌توانید خودتان را دعوت کنید.";
                return RedirectToAction(
                    "Details", "Trips", new { id = tripId });
            }

            var alreadyMember = await _context.TripMembers
                .AnyAsync(m =>
                    m.TripId == tripId &&
                    m.UserId == invitedUser.Id);

            if (alreadyMember)
            {
                TempData["Error"] = "این کاربر از قبل عضو سفر است.";
                return RedirectToAction(
                    "Details", "Trips", new { id = tripId });
            }

            var pendingInvitation = await _context.TripInvitations
                .AnyAsync(i =>
                    i.TripId == tripId &&
                    i.InvitedUserId == invitedUser.Id &&
                    i.Status == "Pending");

            if (pendingInvitation)
            {
                TempData["Error"] =
                    "برای این کاربر قبلاً دعوت‌نامه ارسال شده است.";

                return RedirectToAction(
                    "Details", "Trips", new { id = tripId });
            }

            var invitation = new TripInvitation
            {
                TripId = tripId,
                InvitedUserId = invitedUser.Id,
                InvitedByUserId = currentUser.Id,
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            _context.TripInvitations.Add(invitation);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // درخواست هم‌زمان دیگری ممکن است همین دعوت‌نامه را ثبت کرده باشد.
                var duplicatePendingInvitation = await _context.TripInvitations
                    .AsNoTracking()
                    .AnyAsync(i =>
                        i.TripId == tripId &&
                        i.InvitedUserId == invitedUser.Id &&
                        i.Status == "Pending");

                if (!duplicatePendingInvitation)
                    throw;

                TempData["Error"] =
                    "برای این کاربر قبلاً دعوت‌نامه ارسال شده است.";

                return RedirectToAction(
                    "Details", "Trips", new { id = tripId });
            }

            TempData["Success"] = "دعوت‌نامه با موفقیت ارسال شد.";

            return RedirectToAction(
                "Details", "Trips", new { id = tripId });
        }

        // نمایش دعوت‌نامه‌های دریافتی کاربر فعلی
        [HttpGet]
        public async Task<IActionResult> MyInvitations()
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Challenge();

            var invitations = await _context.TripInvitations
                .Include(i => i.Trip)
                .Include(i => i.InvitedByUser)
                .Where(i =>
                    i.InvitedUserId == currentUser.Id &&
                    i.Status == "Pending")
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            return View(invitations);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Respond(int id, string response)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Challenge();

            var invitation = await _context.TripInvitations
                .Include(i => i.Trip)
                .FirstOrDefaultAsync(i =>
                    i.Id == id &&
                    i.InvitedUserId == currentUser.Id);

            if (invitation == null)
                return NotFound();

            if (invitation.Status != "Pending")
            {
                TempData["Error"] = "این دعوت‌نامه قبلاً تعیین تکلیف شده است.";
                return RedirectToAction(nameof(MyInvitations));
            }

            if (response == "Accept")
            {
                var alreadyMember = await _context.TripMembers
                    .AnyAsync(m =>
                        m.TripId == invitation.TripId &&
                        m.UserId == currentUser.Id);

                if (!alreadyMember)
                {
                    var member = new TripMember
                    {
                        TripId = invitation.TripId,
                        UserId = currentUser.Id,
                        FullName = currentUser.UserName ?? currentUser.Email ?? "عضو",
                        Role = "عضو",
                        JoinedAt = DateTime.UtcNow
                    };

                    _context.TripMembers.Add(member);
                }

                invitation.Status = "Accepted";
                invitation.RespondedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                TempData["Success"] = "دعوت را قبول کردید و به سفر اضافه شدید.";
            }
            else if (response == "Reject")
            {
                invitation.Status = "Rejected";
                invitation.RespondedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                TempData["Success"] = "دعوت‌نامه رد شد.";
            }
            else
            {
                return BadRequest();
            }

            return RedirectToAction(nameof(MyInvitations));
        }
        // نمایش وضعیت دعوت‌نامه‌های ارسال‌شده توسط مالک سفر
        [HttpGet]
        public async Task<IActionResult> Sent(int tripId)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Challenge();

            var trip = await _context.Trips
                .FirstOrDefaultAsync(t => t.Id == tripId);

            if (trip == null)
                return NotFound();

            // فقط مالک سفر می‌تواند وضعیت دعوت‌نامه‌ها را ببیند.
            if (trip.OwnerId != currentUser.Id && !User.IsInRole("Admin"))
                return Forbid();

            var invitations = await _context.TripInvitations
                .Include(i => i.InvitedUser)
                .Where(i => i.TripId == tripId)
                .OrderByDescending(i => i.CreatedAt)
                .ToListAsync();

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;

            return View(invitations);
        }
        // لغو دعوت‌نامه توسط مالک سفر
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id)
        {
            var currentUser = await _userManager.GetUserAsync(User);

            if (currentUser == null)
                return Challenge();

            var invitation = await _context.TripInvitations
                .Include(i => i.Trip)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (invitation == null)
                return NotFound();

            // فقط مالک سفر اجازه لغو دعوت‌نامه را دارد.
            if (invitation.Trip.OwnerId != currentUser.Id && !User.IsInRole("Admin"))
                return Forbid();

            // فقط دعوت‌نامه‌های در انتظار پاسخ قابل لغو هستند.
            if (invitation.Status != "Pending")
            {
                TempData["Error"] =
                    "فقط دعوت‌نامه‌های در انتظار پاسخ قابل لغو هستند.";

                return RedirectToAction(
                    nameof(Sent),
                    new { tripId = invitation.TripId });
            }

            invitation.Status = "Cancelled";
            invitation.RespondedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            TempData["Success"] = "دعوت‌نامه با موفقیت لغو شد.";

            return RedirectToAction(
                nameof(Sent),
                new { tripId = invitation.TripId });
        }
    }
}
