
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class DestinationPollsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public DestinationPollsController(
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

        private bool IsAjaxRequest()
        {
            return Request.Headers["X-Requested-With"] == "XMLHttpRequest";
        }

        private async Task<Trip?> GetAccessibleTrip(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return null;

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

        private async Task<bool> IsTripOwner(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return false;

            if (User.IsInRole("Admin"))
                return await _context.Trips.AnyAsync(t => t.Id == tripId);

            return await _context.Trips
                .AnyAsync(t =>
                    t.Id == tripId &&
                    t.OwnerId == userId);
        }

        // نمایش نظرسنجی
        public async Task<IActionResult> Index(int tripId)
        {
            var trip = await GetAccessibleTrip(tripId);

            if (trip == null)
                return NotFound();

            var options = await _context.DestinationOptions
                .Where(d => d.TripId == tripId)
                .Select(d => new
                {
                    Option = d,
                    VoteCount = _context.DestinationVotes
                        .Count(v => v.DestinationOptionId == d.Id)
                })
                .OrderByDescending(x => x.VoteCount)
                .ThenBy(x => x.Option.Name)
                .ToListAsync();

            var optionIds = options
                .Select(x => x.Option.Id)
                .ToList();

            var userId = CurrentUserId();

            var userVote = await _context.DestinationVotes
                .Where(v =>
                    optionIds.Contains(v.DestinationOptionId) &&
                    v.UserId == userId)
                .Select(v => (int?)v.DestinationOptionId)
                .FirstOrDefaultAsync();

            var totalVotes = options.Sum(x => x.VoteCount);

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;
            ViewBag.IsOwner = await IsTripOwner(tripId);
            ViewBag.UserVote = userVote;
            ViewBag.TotalVotes = totalVotes;

            // مقصد نهایی انتخاب‌شده
            ViewBag.FinalDestinationOptionId =
                trip.FinalDestinationOptionId;

            ViewBag.Results = options.Select(x => new
            {
                x.Option,
                x.VoteCount,
                Percentage = totalVotes == 0
                    ? 0
                    : Math.Round(
                        x.VoteCount * 100.0 / totalVotes, 1)
            }).ToList();

            return View();
        }

        // نمایش فرم افزودن مقصد
        public async Task<IActionResult> Create(int tripId)
        {
            var trip = await GetAccessibleTrip(tripId);

            if (trip == null)
                return NotFound();

            if (!await IsTripOwner(tripId))
                return Forbid();

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;

            return View(new DestinationOption
            {
                TripId = trip.Id
            });
        }

        // افزودن مقصد با پشتیبانی از AJAX
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            int tripId,
            DestinationOption model)
        {
            var trip = await GetAccessibleTrip(tripId);

            if (trip == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new
                    {
                        success = false,
                        message = "سفر پیدا نشد یا دسترسی ندارید."
                    });

                return NotFound();
            }

            if (!await IsTripOwner(tripId))
            {
                if (IsAjaxRequest())
                    return StatusCode(403, new
                    {
                        success = false,
                        message = "فقط صاحب سفر می‌تواند مقصد اضافه کند."
                    });

                return Forbid();
            }

            ModelState.Remove(nameof(DestinationOption.Trip));
            ModelState.Remove(nameof(DestinationOption.CreatedAt));
            ModelState.Remove(nameof(DestinationOption.Id));
            ModelState.Remove(nameof(DestinationOption.TripId));

            model.Name = model.Name?.Trim() ?? string.Empty;
            model.Description = model.Description?.Trim();

            if (!ModelState.IsValid)
            {
                if (IsAjaxRequest())
                {
                    var errors = ModelState.Values
                        .SelectMany(v => v.Errors)
                        .Select(e => e.ErrorMessage)
                        .Where(e => !string.IsNullOrWhiteSpace(e))
                        .ToList();

                    return BadRequest(new
                    {
                        success = false,
                        message = errors.FirstOrDefault()
                            ?? "اطلاعات واردشده معتبر نیست."
                    });
                }

                ViewBag.TripId = trip.Id;
                ViewBag.TripTitle = trip.Title;
                return View(model);
            }

            var duplicate = await _context.DestinationOptions
                .AnyAsync(d =>
                    d.TripId == tripId &&
                    d.Name.ToLower() == model.Name.ToLower());

            if (duplicate)
            {
                if (IsAjaxRequest())
                    return BadRequest(new
                    {
                        success = false,
                        message = "این مقصد قبلاً برای همین سفر ثبت شده است."
                    });

                ModelState.AddModelError(
                    nameof(model.Name),
                    "این مقصد قبلاً ثبت شده است.");

                ViewBag.TripId = trip.Id;
                ViewBag.TripTitle = trip.Title;
                return View(model);
            }

            model.TripId = trip.Id;
            model.CreatedAt = DateTime.UtcNow;

            _context.DestinationOptions.Add(model);
            await _context.SaveChangesAsync();

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = true,
                    message = "مقصد با موفقیت اضافه شد.",
                    option = new
                    {
                        id = model.Id,
                        name = model.Name,
                        description = model.Description,
                        voteCount = 0,
                        percentage = 0
                    }
                });
            }

            TempData["SuccessMessage"] =
                "مقصد پیشنهادی با موفقیت ثبت شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }

        // ثبت یا تغییر رأی
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Vote(
            int tripId,
            int destinationOptionId)
        {
            var trip = await GetAccessibleTrip(tripId);

            if (trip == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new
                    {
                        success = false,
                        message = "سفر پیدا نشد یا دسترسی ندارید."
                    });

                return NotFound();
            }

            var userId = CurrentUserId();

            if (userId == null)
            {
                if (IsAjaxRequest())
                    return Unauthorized(new
                    {
                        success = false,
                        message = "لطفاً دوباره وارد حساب کاربری شوید."
                    });

                return Challenge();
            }

            var option = await _context.DestinationOptions
                .FirstOrDefaultAsync(d =>
                    d.Id == destinationOptionId &&
                    d.TripId == tripId);

            if (option == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new
                    {
                        success = false,
                        message = "مقصد موردنظر پیدا نشد."
                    });

                return NotFound();
            }

            var existingVote = await _context.DestinationVotes
                .FirstOrDefaultAsync(v =>
                    v.UserId == userId &&
                    v.DestinationOption.TripId == tripId);

            if (existingVote == null)
            {
                _context.DestinationVotes.Add(new DestinationVote
                {
                    UserId = userId,
                    DestinationOptionId = option.Id,
                    VotedAt = DateTime.UtcNow
                });
            }
            else
            {
                existingVote.DestinationOptionId = option.Id;
                existingVote.VotedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            if (IsAjaxRequest())
            {
                var results = await _context.DestinationOptions
                    .Where(d => d.TripId == tripId)
                    .Select(d => new
                    {
                        id = d.Id,
                        voteCount = _context.DestinationVotes
                            .Count(v => v.DestinationOptionId == d.Id)
                    })
                    .ToListAsync();

                var totalVotes = results.Sum(x => x.voteCount);

                var resultsWithPercentage = results.Select(x => new
                {
                    x.id,
                    x.voteCount,
                    percentage = totalVotes == 0
                        ? 0
                        : Math.Round(x.voteCount * 100.0 / totalVotes, 1)
                }).ToList();

                return Json(new
                {
                    success = true,
                    message = "رأی شما با موفقیت ثبت شد.",
                    userVote = option.Id,
                    totalVotes,
                    results = resultsWithPercentage
                });
            }

            TempData["SuccessMessage"] = "رأی شما ثبت شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }

        // انتخاب مقصد نهایی
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetFinalDestination(
            int tripId,
            int destinationOptionId)
        {
            var trip = await GetAccessibleTrip(tripId);

            if (trip == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new
                    {
                        success = false,
                        message = "سفر پیدا نشد یا دسترسی ندارید."
                    });

                return NotFound();
            }

            if (!await IsTripOwner(tripId))
            {
                if (IsAjaxRequest())
                    return StatusCode(403, new
                    {
                        success = false,
                        message = "فقط صاحب سفر می‌تواند مقصد نهایی را انتخاب کند."
                    });

                return Forbid();
            }

            // مقصد باید متعلق به همین سفر باشد.
            var optionExists = await _context.DestinationOptions
                .AnyAsync(d =>
                    d.Id == destinationOptionId &&
                    d.TripId == tripId);

            if (!optionExists)
            {
                if (IsAjaxRequest())
                    return BadRequest(new
                    {
                        success = false,
                        message = "مقصد انتخاب‌شده معتبر نیست."
                    });

                return NotFound();
            }

            trip.FinalDestinationOptionId = destinationOptionId;

            await _context.SaveChangesAsync();

            if (IsAjaxRequest())
            {
                var optionName = await _context.DestinationOptions
                    .Where(d => d.Id == destinationOptionId)
                    .Select(d => d.Name)
                    .FirstAsync();

                return Json(new
                {
                    success = true,
                    message = "مقصد نهایی سفر با موفقیت انتخاب شد.",
                    finalDestinationOptionId = destinationOptionId,
                    finalDestinationName = optionName
                });
            }

            TempData["SuccessMessage"] =
                "مقصد نهایی سفر با موفقیت انتخاب شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }

        // حذف مقصد با پشتیبانی از AJAX
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(
            int id,
            int tripId)
        {
            var trip = await GetAccessibleTrip(tripId);

            if (trip == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new
                    {
                        success = false,
                        message = "سفر پیدا نشد یا دسترسی ندارید."
                    });

                return NotFound();
            }

            if (!await IsTripOwner(tripId))
            {
                if (IsAjaxRequest())
                    return StatusCode(403, new
                    {
                        success = false,
                        message = "فقط صاحب سفر می‌تواند مقصد را حذف کند."
                    });

                return Forbid();
            }

            var option = await _context.DestinationOptions
                .FirstOrDefaultAsync(d =>
                    d.Id == id &&
                    d.TripId == tripId);

            if (option == null)
            {
                if (IsAjaxRequest())
                    return NotFound(new
                    {
                        success = false,
                        message = "مقصد موردنظر پیدا نشد."
                    });

                return NotFound();
            }

            var userId = CurrentUserId();

            var userVotedForThisOption = await _context.DestinationVotes
                .AnyAsync(v =>
                    v.UserId == userId &&
                    v.DestinationOptionId == id);

            // اگر مقصد حذف‌شده، مقصد نهایی باشد، انتخاب را پاک می‌کنیم.
            if (trip.FinalDestinationOptionId == id)
            {
                trip.FinalDestinationOptionId = null;
            }

            _context.DestinationOptions.Remove(option);
            await _context.SaveChangesAsync();

            if (IsAjaxRequest())
            {
                var results = await _context.DestinationOptions
                    .Where(d => d.TripId == tripId)
                    .Select(d => new
                    {
                        id = d.Id,
                        voteCount = _context.DestinationVotes
                            .Count(v => v.DestinationOptionId == d.Id)
                    })
                    .ToListAsync();

                var totalVotes = results.Sum(x => x.voteCount);

                var userVote = await _context.DestinationVotes
                    .Where(v =>
                        v.UserId == userId &&
                        v.DestinationOption.TripId == tripId)
                    .Select(v => (int?)v.DestinationOptionId)
                    .FirstOrDefaultAsync();

                return Json(new
                {
                    success = true,
                    message = "مقصد حذف شد.",
                    deletedId = id,
                    userVotedForDeletedOption = userVotedForThisOption,
                    userVote,
                    totalVotes,
                    results,
                    finalDestinationOptionId = trip.FinalDestinationOptionId
                });
            }

            TempData["SuccessMessage"] = "مقصد پیشنهادی حذف شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }
    }
}
