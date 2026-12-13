
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;
using TripMate.ViewModels;

namespace TripMate.Controllers
{
    [Authorize]
    public class ExpensesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ExpensesController(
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

        // سفرهایی که کاربر مالک یا عضو آن‌هاست
        private async Task<Trip?> GetAccessibleTrip(
            int tripId,
            string userId)
        {
            var isAdmin = User.IsInRole("Admin");
            return await _context.Trips.FirstOrDefaultAsync(t =>
                t.Id == tripId &&
                (isAdmin || t.OwnerId == userId ||
                 _context.TripMembers.Any(m =>
                     m.TripId == t.Id &&
                     m.UserId == userId)));
        }

        // فقط مالک سفر اجازه ویرایش و حذف دارد
        private async Task<Trip?> GetOwnedTrip(
            int tripId,
            string userId)
        {
            var isAdmin = User.IsInRole("Admin");
            return await _context.Trips.FirstOrDefaultAsync(t =>
                t.Id == tripId &&
                (isAdmin || t.OwnerId == userId));
        }

        // دریافت مالک و اعضای ثبت‌شده سفر
        private async Task<List<ApplicationUser>> GetTripUsers(
            int tripId,
            string? ownerId)
        {
            var memberIds = await _context.TripMembers
                .Where(m => m.TripId == tripId && m.UserId != null)
                .Select(m => m.UserId!)
                .ToListAsync();

            if (!string.IsNullOrEmpty(ownerId))
            {
                memberIds.Add(ownerId);
            }

            var uniqueIds = memberIds.Distinct().ToList();

            return await _context.Users
                .Where(u => uniqueIds.Contains(u.Id))
                .OrderBy(u => u.FullName)
                .ToListAsync();
        }

        // آماده‌سازی اعضا با حفظ انتخاب‌ها و سهم‌های قبلی فرم
        private async Task PrepareParticipants(
            ExpenseCreateViewModel model,
            Trip trip)
        {
            var users = await GetTripUsers(trip.Id, trip.OwnerId);

            var submitted = model.Participants
                ?? new List<ExpenseParticipantInput>();

            var hasSubmittedParticipants = submitted.Count > 0;

            model.Participants = users.Select(u =>
            {
                var previous = submitted.FirstOrDefault(
                    p => p.UserId == u.Id);

                return new ExpenseParticipantInput
                {
                    UserId = u.Id,
                    FullName = u.FullName ?? u.Email ?? "کاربر",
                    IsSelected = previous != null
                        ? previous.IsSelected
                        : !hasSubmittedParticipants,
                    ShareAmount = previous?.ShareAmount ?? 0
                };
            }).ToList();
        }

        // ثبت هزینه - نمایش فرم
        [HttpGet]
        public async Task<IActionResult> Create(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);

            if (trip == null)
                return NotFound();

            var model = new ExpenseCreateViewModel
            {
                TripId = trip.Id,
                ExpenseDate = DateTime.Today,
                PaidByUserId = userId
            };

            await PrepareParticipants(model, trip);

            return View(model);
        }

        // ثبت هزینه - پردازش فرم
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            ExpenseCreateViewModel model)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();
            var trip = await GetAccessibleTrip(model.TripId, userId);

            if (trip == null)
                return NotFound();

            var users = await GetTripUsers(trip.Id, trip.OwnerId);
            var validIds = users.Select(u => u.Id).ToHashSet();

            var participants = model.Participants
                ?? new List<ExpenseParticipantInput>();

            // اعتبارسنجی مبلغ
            if (model.Amount <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.Amount),
                    "مبلغ هزینه باید بیشتر از صفر باشد.");
            }

            if (model.Amount != decimal.Round(model.Amount, 2))
            {
                ModelState.AddModelError(
                    nameof(model.Amount),
                    "مبلغ هزینه حداکثر می‌تواند دو رقم اعشار داشته باشد.");
            }

            // اعتبارسنجی تاریخ
            if (model.ExpenseDate == default)
            {
                ModelState.AddModelError(
                    nameof(model.ExpenseDate),
                    "تاریخ هزینه معتبر نیست.");
            }

            // اعتبارسنجی فهرست اعضا
            if (model.Participants == null)
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "فهرست اعضای شرکت‌کننده معتبر نیست.");
            }

            if (participants.Any(p =>
                    string.IsNullOrWhiteSpace(p.UserId) ||
                    !validIds.Contains(p.UserId)) ||
                participants.GroupBy(p => p.UserId)
                    .Any(g => g.Count() > 1))
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "فهرست اعضا نامعتبر است یا شامل اعضای تکراری است.");
            }

            if (participants.Any(p =>
                p.ShareAmount != decimal.Round(p.ShareAmount, 2)))
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "سهم هر عضو حداکثر می‌تواند دو رقم اعشار داشته باشد.");
            }

            // اعتبارسنجی پرداخت‌کننده
            if (string.IsNullOrWhiteSpace(model.PaidByUserId) ||
                !validIds.Contains(model.PaidByUserId))
            {
                ModelState.AddModelError(
                    nameof(model.PaidByUserId),
                    "پرداخت‌کننده باید عضو همین سفر یا مالک آن باشد.");
            }

            // اعتبارسنجی روش تقسیم
            if (model.SplitMethod != ExpenseSplitMethod.Equal &&
                model.SplitMethod != ExpenseSplitMethod.Custom)
            {
                ModelState.AddModelError(
                    nameof(model.SplitMethod),
                    "روش تقسیم هزینه معتبر نیست.");
            }

            var selected = participants
                .Where(p => p.IsSelected)
                .ToList();

            if (selected.Count == 0)
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "حداقل یک نفر را برای تقسیم هزینه انتخاب کن.");
            }

            // اعتبارسنجی سهم‌های سفارشی
            if (model.SplitMethod == ExpenseSplitMethod.Custom)
            {
                if (selected.Any(p => p.ShareAmount < 0))
                {
                    ModelState.AddModelError(
                        nameof(model.Participants),
                        "مبلغ سهم نمی‌تواند منفی باشد.");
                }
                else if (decimal.Round(selected.Sum(p => p.ShareAmount), 2)
                         != decimal.Round(model.Amount, 2))
                {
                    ModelState.AddModelError(
                        nameof(model.Participants),
                        "مجموع سهم اعضا باید دقیقاً برابر مبلغ هزینه باشد.");
                }
            }

            // در صورت خطا، ورودی‌های کاربر حفظ می‌شوند
            if (!ModelState.IsValid)
            {
                ViewBag.DebugError = "تست: فرم نامعتبر تشخیص داده شد.";

                await PrepareParticipants(model, trip);

                return View("Create", model);
            }

            var expense = new TripExpense
            {
                TripId = trip.Id,
                Title = model.Title.Trim(),
                Amount = decimal.Round(model.Amount, 2),
                Description = model.Description?.Trim(),
                ExpenseDate = model.ExpenseDate,
                PaidByUserId = model.PaidByUserId,
                SplitMethod = model.SplitMethod
            };

            foreach (var participant in selected)
            {
                expense.Shares.Add(new ExpenseShare
                {
                    UserId = participant.UserId,
                    Amount = model.SplitMethod == ExpenseSplitMethod.Custom
                        ? decimal.Round(participant.ShareAmount, 2)
                        : 0
                });
            }

            // تقسیم مساوی با حفظ مجموع دقیق هزینه
            if (model.SplitMethod == ExpenseSplitMethod.Equal)
            {
                var baseShare = decimal.Round(
                    expense.Amount / selected.Count,
                    2,
                    MidpointRounding.ToZero);

                var remaining = expense.Amount;

                for (var i = 0; i < expense.Shares.Count; i++)
                {
                    var share = i == expense.Shares.Count - 1
                        ? remaining
                        : baseShare;

                    expense.Shares.ElementAt(i).Amount = share;
                    remaining -= share;
                }
            }

            _context.TripExpenses.Add(expense);
            await _context.SaveChangesAsync();

            return RedirectToAction(
                "Details",
                "Trips",
                new { id = trip.Id });
        }

        // فهرست هزینه‌های سفر
        [HttpGet]
        public async Task<IActionResult> Index(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);

            if (trip == null)
                return NotFound();

            var expenses = await _context.TripExpenses
                .Where(e => e.TripId == tripId)
                .Include(e => e.PaidByUser)
                .Include(e => e.Shares)
                    .ThenInclude(s => s.User)
                .OrderByDescending(e => e.ExpenseDate)
                .ToListAsync();

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;
            ViewBag.IsOwner = trip.OwnerId == userId || User.IsInRole("Admin");

            return View(expenses);
        }

        // تراز مالی اعضا
        [HttpGet]
        public async Task<IActionResult> Balances(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);

            if (trip == null)
                return NotFound();

            var users = await GetTripUsers(tripId, trip.OwnerId);

            var expenses = await _context.TripExpenses
                .Where(e => e.TripId == tripId)
                .Include(e => e.Shares)
                .ToListAsync();

            var balances = new List<TripBalanceViewModel>();

            foreach (var user in users)
            {
                var totalPaid = expenses
                    .Where(e => e.PaidByUserId == user.Id)
                    .Sum(e => e.Amount);

                var totalShare = expenses
                    .SelectMany(e => e.Shares)
                    .Where(s => s.UserId == user.Id)
                    .Sum(s => s.Amount);

                balances.Add(new TripBalanceViewModel
                {
                    UserId = user.Id,
                    FullName = user.FullName ?? user.Email ?? "کاربر",
                    TotalPaid = totalPaid,
                    TotalShare = totalShare
                });
            }

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;

            return View(balances);
        }

        // پیشنهاد تسویه‌حساب بین اعضا
        [HttpGet]
        public async Task<IActionResult> Settlements(int tripId)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);

            if (trip == null)
                return NotFound();

            var users = await GetTripUsers(tripId, trip.OwnerId);

            var expenses = await _context.TripExpenses
                .Where(e => e.TripId == tripId)
                .Include(e => e.Shares)
                .ToListAsync();

            var creditors =
                new List<(string Id, string Name, decimal Balance)>();

            var debtors =
                new List<(string Id, string Name, decimal Balance)>();

            foreach (var user in users)
            {
                var paid = expenses
                    .Where(e => e.PaidByUserId == user.Id)
                    .Sum(e => e.Amount);

                var share = expenses
                    .SelectMany(e => e.Shares)
                    .Where(s => s.UserId == user.Id)
                    .Sum(s => s.Amount);

                var balance = decimal.Round(paid - share, 2);

                if (balance > 0)
                {
                    creditors.Add((
                        user.Id,
                        user.FullName ?? user.Email ?? "کاربر",
                        balance));
                }
                else if (balance < 0)
                {
                    debtors.Add((
                        user.Id,
                        user.FullName ?? user.Email ?? "کاربر",
                        -balance));
                }
            }

            var settlements = new List<SettlementViewModel>();

            var i = 0;
            var j = 0;

            while (i < debtors.Count && j < creditors.Count)
            {
                var amount = Math.Min(
                    debtors[i].Balance,
                    creditors[j].Balance);

                if (amount > 0)
                {
                    settlements.Add(new SettlementViewModel
                    {
                        PayerUserId = debtors[i].Id,
                        PayerName = debtors[i].Name,
                        ReceiverUserId = creditors[j].Id,
                        ReceiverName = creditors[j].Name,
                        Amount = amount
                    });
                }

                var debtor = debtors[i];
                debtor.Balance -= amount;
                debtors[i] = debtor;

                var creditor = creditors[j];
                creditor.Balance -= amount;
                creditors[j] = creditor;

                if (debtors[i].Balance == 0)
                    i++;

                if (creditors[j].Balance == 0)
                    j++;
            }

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;

            return View(settlements);
        }

        // ویرایش هزینه - نمایش فرم
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var expense = await _context.TripExpenses
                .Include(e => e.Trip)
                .Include(e => e.Shares)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (expense == null)
                return NotFound();

            var trip = await GetOwnedTrip(expense.TripId, userId);

            if (trip == null)
                return Forbid();

            var users = await GetTripUsers(trip.Id, trip.OwnerId);

            var model = new ExpenseCreateViewModel
            {
                TripId = trip.Id,
                Title = expense.Title,
                Amount = expense.Amount,
                Description = expense.Description,
                ExpenseDate = expense.ExpenseDate,
                PaidByUserId = expense.PaidByUserId,
                SplitMethod = expense.SplitMethod,

                Participants = users.Select(u =>
                {
                    var share = expense.Shares
                        .FirstOrDefault(s => s.UserId == u.Id);

                    return new ExpenseParticipantInput
                    {
                        UserId = u.Id,
                        FullName = u.FullName ?? u.Email ?? "کاربر",
                        IsSelected = share != null,
                        ShareAmount = share?.Amount ?? 0
                    };
                }).ToList()
            };

            ViewBag.ExpenseId = expense.Id;

            return View(model);
        }

        // ویرایش هزینه - پردازش فرم
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            ExpenseCreateViewModel model)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var expense = await _context.TripExpenses
                .Include(e => e.Shares)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (expense == null)
                return NotFound();

            var trip = await GetOwnedTrip(expense.TripId, userId);

            if (trip == null)
                return Forbid();

            // جلوگیری از انتقال هزینه به سفر دیگر
            if (model.TripId != expense.TripId)
                return BadRequest();

            var users = await GetTripUsers(trip.Id, trip.OwnerId);
            var validIds = users.Select(u => u.Id).ToHashSet();

            var participants = model.Participants
                ?? new List<ExpenseParticipantInput>();

            // اعتبارسنجی مبلغ
            if (model.Amount <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.Amount),
                    "مبلغ هزینه باید بیشتر از صفر باشد.");
            }

            if (model.Amount != decimal.Round(model.Amount, 2))
            {
                ModelState.AddModelError(
                    nameof(model.Amount),
                    "مبلغ هزینه حداکثر می‌تواند دو رقم اعشار داشته باشد.");
            }

            // اعتبارسنجی تاریخ
            if (model.ExpenseDate == default)
            {
                ModelState.AddModelError(
                    nameof(model.ExpenseDate),
                    "تاریخ هزینه معتبر نیست.");
            }

            // اعتبارسنجی عنوان
            if (string.IsNullOrWhiteSpace(model.Title))
            {
                ModelState.AddModelError(
                    nameof(model.Title),
                    "عنوان هزینه الزامی است.");
            }

            // اعتبارسنجی پرداخت‌کننده
            if (string.IsNullOrWhiteSpace(model.PaidByUserId) ||
                !validIds.Contains(model.PaidByUserId))
            {
                ModelState.AddModelError(
                    nameof(model.PaidByUserId),
                    "پرداخت‌کننده باید عضو همین سفر یا مالک آن باشد.");
            }

            // اعتبارسنجی روش تقسیم
            if (model.SplitMethod != ExpenseSplitMethod.Equal &&
                model.SplitMethod != ExpenseSplitMethod.Custom)
            {
                ModelState.AddModelError(
                    nameof(model.SplitMethod),
                    "روش تقسیم هزینه معتبر نیست.");
            }

            // اعتبارسنجی فهرست اعضا
            if (model.Participants == null)
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "فهرست اعضای شرکت‌کننده معتبر نیست.");
            }

            if (participants.Any(p =>
                    string.IsNullOrWhiteSpace(p.UserId) ||
                    !validIds.Contains(p.UserId)) ||
                participants.GroupBy(p => p.UserId)
                    .Any(g => g.Count() > 1))
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "فهرست اعضا نامعتبر است یا شامل اعضای تکراری است.");
            }

            if (participants.Any(p =>
                p.ShareAmount != decimal.Round(p.ShareAmount, 2)))
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "سهم هر عضو حداکثر می‌تواند دو رقم اعشار داشته باشد.");
            }

            var selected = participants
                .Where(p => p.IsSelected)
                .ToList();

            if (selected.Count == 0)
            {
                ModelState.AddModelError(
                    nameof(model.Participants),
                    "حداقل یک نفر باید برای تقسیم هزینه انتخاب شود.");
            }

            // اعتبارسنجی تقسیم سفارشی
            if (model.SplitMethod == ExpenseSplitMethod.Custom)
            {
                if (selected.Any(p => p.ShareAmount < 0))
                {
                    ModelState.AddModelError(
                        nameof(model.Participants),
                        "سهم اعضا نمی‌تواند منفی باشد.");
                }
                else if (decimal.Round(selected.Sum(p => p.ShareAmount), 2)
                         != decimal.Round(model.Amount, 2))
                {
                    ModelState.AddModelError(
                        nameof(model.Participants),
                        "مجموع سهم‌ها باید برابر مبلغ هزینه باشد.");
                }
            }

            if (!ModelState.IsValid)
            {
                // حفظ انتخاب‌ها و سهم‌ها در صورت خطا
                model.Participants = users.Select(u =>
                {
                    var input = participants.FirstOrDefault(
                        p => p.UserId == u.Id);

                    return new ExpenseParticipantInput
                    {
                        UserId = u.Id,
                        FullName = u.FullName ?? u.Email ?? "کاربر",
                        IsSelected = input?.IsSelected ?? false,
                        ShareAmount = input?.ShareAmount ?? 0
                    };
                }).ToList();

                ViewBag.ExpenseId = id;

                return View(model);
            }

            // به‌روزرسانی اطلاعات هزینه
            expense.Title = model.Title.Trim();
            expense.Amount = decimal.Round(model.Amount, 2);
            expense.Description = model.Description?.Trim();
            expense.ExpenseDate = model.ExpenseDate;
            expense.PaidByUserId = model.PaidByUserId;
            expense.SplitMethod = model.SplitMethod;

            // حذف سهم‌های قبلی
            _context.ExpenseShares.RemoveRange(expense.Shares);
            expense.Shares.Clear();

            // ساخت سهم‌های جدید
            foreach (var participant in selected)
            {
                expense.Shares.Add(new ExpenseShare
                {
                    UserId = participant.UserId,
                    Amount = model.SplitMethod == ExpenseSplitMethod.Custom
                        ? decimal.Round(participant.ShareAmount, 2)
                        : 0
                });
            }

            // تقسیم مساوی با حفظ مجموع دقیق هزینه
            if (model.SplitMethod == ExpenseSplitMethod.Equal)
            {
                var baseShare = decimal.Round(
                    expense.Amount / selected.Count,
                    2,
                    MidpointRounding.ToZero);

                var remaining = expense.Amount;

                for (var i = 0; i < expense.Shares.Count; i++)
                {
                    var share = i == expense.Shares.Count - 1
                        ? remaining
                        : baseShare;

                    expense.Shares.ElementAt(i).Amount = share;
                    remaining -= share;
                }
            }

            await _context.SaveChangesAsync();

            return RedirectToAction(
                nameof(Index),
                new { tripId = trip.Id });
        }

        // حذف هزینه - فقط مالک سفر
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = CurrentUserId();

            if (userId == null)
                return Challenge();

            var expense = await _context.TripExpenses
                .FirstOrDefaultAsync(e => e.Id == id);

            if (expense == null)
                return NotFound();

            var trip = await GetOwnedTrip(expense.TripId, userId);

            if (trip == null)
                return Forbid();

            // سهم‌ها طبق تنظیم Cascade در دیتابیس حذف می‌شوند
            _context.TripExpenses.Remove(expense);

            await _context.SaveChangesAsync();

            return RedirectToAction(
                nameof(Index),
                new { tripId = trip.Id });
        }
    }
}
