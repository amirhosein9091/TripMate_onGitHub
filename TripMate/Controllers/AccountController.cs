using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    public class AccountController : Controller
    {
        private static readonly TimeSpan ConfirmationTokenLifetime = TimeSpan.FromHours(24);

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailSender emailSender,
            IConfiguration configuration,
            IWebHostEnvironment environment,
            ILogger<AccountController> logger)
        {
            _context = context;
            _userManager = userManager;
            _signInManager = signInManager;
            _emailSender = emailSender;
            _configuration = configuration;
            _environment = environment;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            model.Email = model.Email?.Trim() ?? string.Empty;
            model.FullName = model.FullName?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
                return View(model);

            var existingUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                if (!existingUser.EmailConfirmed)
                {
                    TempData["ConfirmationEmail"] = model.Email;
                    TempData["Error"] =
                        "برای این ایمیل حساب تأییدنشده‌ای وجود دارد. لینک تأیید را دوباره ارسال کن.";
                    return RedirectToAction(nameof(ConfirmationPending));
                }

                ModelState.AddModelError(
                    nameof(model.Email),
                    "این ایمیل قبلاً ثبت شده است.");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName
            };

            if (!await ValidateRegistrationAsync(user, model.Password))
                return View(model);

            var normalizedEmail = _userManager.NormalizeEmail(model.Email)
                                  ?? model.Email.ToUpperInvariant();
            var token = GenerateConfirmationToken();
            var now = DateTime.UtcNow;

            var pending = await _context.PendingRegistrations
                .SingleOrDefaultAsync(x => x.NormalizedEmail == normalizedEmail);

            if (pending == null)
            {
                pending = new PendingRegistration
                {
                    Id = Guid.NewGuid(),
                    Email = model.Email,
                    NormalizedEmail = normalizedEmail,
                    FullName = model.FullName,
                    PasswordHash = _userManager.PasswordHasher.HashPassword(
                        user,
                        model.Password),
                    TokenHash = HashConfirmationToken(token),
                    CreatedAtUtc = now,
                    ExpiresAtUtc = now.Add(ConfirmationTokenLifetime)
                };

                _context.PendingRegistrations.Add(pending);
            }
            else
            {
                pending.Email = model.Email;
                pending.FullName = model.FullName;
                pending.PasswordHash = _userManager.PasswordHasher.HashPassword(
                    user,
                    model.Password);
                pending.TokenHash = HashConfirmationToken(token);
                pending.CreatedAtUtc = now;
                pending.ExpiresAtUtc = now.Add(ConfirmationTokenLifetime);
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException exception)
            {
                _logger.LogWarning(
                    exception,
                    "Could not save pending registration for {NormalizedEmail}.",
                    normalizedEmail);

                TempData["Error"] =
                    "ثبت درخواست انجام نشد. دوباره تلاش کن.";
                return View(model);
            }

            try
            {
                await SendConfirmationEmailAsync(
                    pending.Id,
                    pending.Email,
                    pending.FullName,
                    token);

                TempData["Success"] =
                    "درخواست ثبت‌نام ذخیره شد. برای ساخت حساب، لینک ارسال‌شده به ایمیلت را تأیید کن.";
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Could not send confirmation email for pending registration {RegistrationId}.",
                    pending.Id);

                TempData["Error"] =
                    "درخواست ثبت‌نام ذخیره شد، اما ایمیل ارسال نشد. تنظیمات ایمیل را بررسی کن و از همین صفحه لینک را دوباره بفرست.";
            }

            TempData["ConfirmationEmail"] = pending.Email;
            return RedirectToAction(nameof(ConfirmationPending));
        }

        [HttpGet]
        public IActionResult ConfirmationPending(string? email)
        {
            var requestedEmail = TempData["ConfirmationEmail"] as string
                                 ?? email
                                 ?? string.Empty;
            return View(new ResendConfirmationViewModel { Email = requestedEmail });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendConfirmation(
            ResendConfirmationViewModel model)
        {
            model.Email = model.Email?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
                return View(nameof(ConfirmationPending), model);

            var normalizedEmail = _userManager.NormalizeEmail(model.Email)
                                  ?? model.Email.ToUpperInvariant();
            var pending = await _context.PendingRegistrations
                .SingleOrDefaultAsync(x => x.NormalizedEmail == normalizedEmail);

            try
            {
                if (pending != null)
                {
                    var token = GenerateConfirmationToken();
                    var now = DateTime.UtcNow;

                    pending.TokenHash = HashConfirmationToken(token);
                    pending.CreatedAtUtc = now;
                    pending.ExpiresAtUtc = now.Add(ConfirmationTokenLifetime);

                    await _context.SaveChangesAsync();

                    await SendConfirmationEmailAsync(
                        pending.Id,
                        pending.Email,
                        pending.FullName,
                        token);
                }
                else
                {
                    // Support accounts created by the previous email-confirmation flow.
                    var legacyUser = await _userManager.FindByEmailAsync(model.Email);
                    if (legacyUser != null && !legacyUser.EmailConfirmed)
                        await SendLegacyConfirmationEmailAsync(legacyUser);
                }

                TempData["Success"] =
                    "اگر درخواست تأیید معتبری برای این ایمیل وجود داشته باشد، لینک جدید ارسال خواهد شد.";
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Could not resend confirmation email for {NormalizedEmail}.",
                    normalizedEmail);

                TempData["Error"] =
                    "ارسال لینک موفق نبود. تنظیمات ایمیل را بررسی کن و دوباره تلاش کن.";
            }

            return View(nameof(ConfirmationPending), model);
        }

        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(
            string? id,
            string? token,
            string? userId)
        {
            Response.Headers.CacheControl = "no-store";
            Response.Headers["Referrer-Policy"] = "no-referrer";

            if (Guid.TryParseExact(id, "N", out var registrationId))
                return await ShowPendingConfirmationAsync(registrationId, token);

            // Legacy links remain supported, but opening the link does not confirm the account.
            if (!string.IsNullOrWhiteSpace(userId))
            {
                var user = await _userManager.FindByIdAsync(userId);
                if (user == null || string.IsNullOrWhiteSpace(token))
                {
                    TempData["Error"] = "لینک تأیید معتبر نیست. از فرم زیر لینک جدید بگیر.";
                    return View(
                        nameof(ConfirmationPending),
                        new ResendConfirmationViewModel
                        {
                            Email = user?.Email ?? string.Empty
                        });
                }

                if (user.EmailConfirmed)
                {
                    TempData["Success"] =
                        "ایمیل این حساب قبلاً تأیید شده است. اکنون می‌توانی وارد شوی.";
                    return RedirectToAction(nameof(Login));
                }

                return View("ConfirmEmail", new ConfirmEmailViewModel
                {
                    UserId = user.Id,
                    Token = token,
                    Email = user.Email ?? string.Empty
                });
            }

            TempData["Error"] = "لینک تأیید معتبر نیست. ایمیلت را وارد کن تا لینک جدید ارسال شود.";
            return View(
                nameof(ConfirmationPending),
                new ResendConfirmationViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteConfirmation(
            ConfirmEmailViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["Error"] =
                    "اطلاعات تأیید ناقص است. لینک را دوباره از ایمیلت باز کن.";
                return View(nameof(ConfirmationPending),
                    new ResendConfirmationViewModel { Email = model.Email ?? string.Empty });
            }

            if (Guid.TryParseExact(model.RegistrationId, "N", out var registrationId) &&
                string.IsNullOrWhiteSpace(model.UserId))
            {
                return await ConfirmPendingRegistrationAsync(registrationId, model.Token);
            }

            if (!string.IsNullOrWhiteSpace(model.UserId) &&
                string.IsNullOrWhiteSpace(model.RegistrationId))
            {
                return await ConfirmLegacyEmailAsync(model.UserId, model.Token);
            }

            TempData["Error"] =
                "لینک تأیید معتبر نیست. از فرم زیر لینک جدید درخواست کن.";
            return View(
                nameof(ConfirmationPending),
                new ResendConfirmationViewModel { Email = model.Email ?? string.Empty });
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            model.Email = model.Email?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
                return View(model);

            var loginIdentifier = model.Email;
            var user = await _userManager.FindByNameAsync(loginIdentifier)
                       ?? await _userManager.FindByEmailAsync(loginIdentifier);

            var result = user == null
                ? Microsoft.AspNetCore.Identity.SignInResult.Failed
                : await _signInManager.PasswordSignInAsync(
                    user.UserName!,
                    model.Password,
                    model.RememberMe,
                    lockoutOnFailure: true);

            if (result.Succeeded)
                return RedirectToAction("Index", "Trips");

            if (result.IsNotAllowed && user != null && !user.EmailConfirmed)
            {
                ViewBag.UnconfirmedEmail = true;
                ModelState.AddModelError(
                    string.Empty,
                    "برای ورود ابتدا باید آدرس ایمیل خود را تأیید کنید.");
                return View(model);
            }

            ModelState.AddModelError(
                string.Empty,
                "ایمیل یا رمز عبور صحیح نیست.");

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction(nameof(Login));
        }

        private async Task<bool> ValidateRegistrationAsync(
            ApplicationUser user,
            string password)
        {
            foreach (var validator in _userManager.UserValidators)
            {
                var result = await validator.ValidateAsync(_userManager, user);
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
            }

            foreach (var validator in _userManager.PasswordValidators)
            {
                var result = await validator.ValidateAsync(
                    _userManager,
                    user,
                    password);

                foreach (var error in result.Errors)
                    ModelState.AddModelError(nameof(RegisterViewModel.Password), error.Description);
            }

            return ModelState.IsValid;
        }

        private async Task<IActionResult> ShowPendingConfirmationAsync(
            Guid registrationId,
            string? token)
        {
            var pending = await _context.PendingRegistrations
                .AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == registrationId);

            if (pending == null)
            {
                TempData["Error"] =
                    "این لینک معتبر نیست یا قبلاً استفاده شده است. می‌توانی لینک جدید درخواست کنی.";
                return View(
                    nameof(ConfirmationPending),
                    new ResendConfirmationViewModel());
            }

            var model = new ResendConfirmationViewModel
            {
                Email = pending.Email
            };

            if (pending.ExpiresAtUtc <= DateTime.UtcNow)
            {
                TempData["Error"] =
                    "مهلت این لینک تمام شده است. از فرم زیر لینک تأیید جدید بگیر.";
                return View(nameof(ConfirmationPending), model);
            }

            if (!IsValidConfirmationToken(token, pending.TokenHash))
            {
                TempData["Error"] =
                    "لینک تأیید معتبر نیست. از فرم زیر لینک جدید درخواست کن.";
                return View(nameof(ConfirmationPending), model);
            }

            return View("ConfirmEmail", new ConfirmEmailViewModel
            {
                RegistrationId = pending.Id.ToString("N"),
                Token = token!,
                Email = pending.Email
            });
        }

        private async Task<IActionResult> ConfirmPendingRegistrationAsync(
            Guid registrationId,
            string? token)
        {
            var pending = await _context.PendingRegistrations
                .SingleOrDefaultAsync(x => x.Id == registrationId);

            if (pending == null)
            {
                TempData["Error"] =
                    "این لینک معتبر نیست یا قبلاً استفاده شده است. می‌توانی درخواست لینک جدید بدهی.";
                return View(
                    nameof(ConfirmationPending),
                    new ResendConfirmationViewModel());
            }

            var model = new ResendConfirmationViewModel
            {
                Email = pending.Email
            };

            if (pending.ExpiresAtUtc <= DateTime.UtcNow)
            {
                TempData["Error"] =
                    "مهلت این لینک تمام شده است. از فرم زیر لینک تأیید جدید بگیر.";
                return View(nameof(ConfirmationPending), model);
            }

            if (!IsValidConfirmationToken(token, pending.TokenHash))
            {
                TempData["Error"] =
                    "لینک تأیید معتبر نیست. از فرم زیر لینک جدید درخواست کن.";
                return View(nameof(ConfirmationPending), model);
            }

            var existingUser = await _userManager.FindByEmailAsync(pending.Email);
            if (existingUser != null)
            {
                if (existingUser.EmailConfirmed)
                {
                    _context.PendingRegistrations.Remove(pending);
                    await _context.SaveChangesAsync();
                    TempData["Success"] =
                        "ایمیل این حساب قبلاً تأیید شده است. اکنون می‌توانی وارد شوی.";
                    return RedirectToAction(nameof(Login));
                }

                TempData["Error"] =
                    "برای این ایمیل حساب تأییدنشده‌ای از قبل وجود دارد. لینک آن حساب را دوباره ارسال کن.";
                return View(nameof(ConfirmationPending), model);
            }

            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            try
            {
                var user = new ApplicationUser
                {
                    UserName = pending.Email,
                    Email = pending.Email,
                    FullName = pending.FullName,
                    EmailConfirmed = true,
                    PasswordHash = pending.PasswordHash
                };

                var createResult = await _userManager.CreateAsync(user);
                if (!createResult.Succeeded)
                {
                    await transaction.RollbackAsync();

                    var existingAfterFailure =
                        await _userManager.FindByEmailAsync(model.Email);

                    if (existingAfterFailure?.EmailConfirmed == true)
                    {
                        _context.PendingRegistrations.Remove(pending);
                        await _context.SaveChangesAsync();

                        TempData["Success"] =
                            "ایمیل این حساب قبلاً تأیید شده است. اکنون می‌توانی وارد شوی.";
                        return RedirectToAction(nameof(Login));
                    }

                    foreach (var error in createResult.Errors)
                        ModelState.AddModelError(string.Empty, error.Description);

                    TempData["Error"] =
                        "ساخت حساب پس از تأیید ایمیل موفق نبود. می‌توانی لینک جدید درخواست کنی.";
                    return View(nameof(ConfirmationPending), model);
                }

                _context.PendingRegistrations.Remove(pending);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["Success"] =
                    "ایمیل با موفقیت تأیید شد و حساب کاربری ساخته شد. اکنون وارد شو.";
                return RedirectToAction(nameof(Login));
            }
            catch (DbUpdateException exception)
            {
                await transaction.RollbackAsync();
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    exception,
                    "Could not create account for confirmed pending registration {RegistrationId}.",
                    registrationId);

                var createdUser = await _userManager.FindByEmailAsync(model.Email);
                if (createdUser?.EmailConfirmed == true)
                {
                    var stalePending = await _context.PendingRegistrations
                        .SingleOrDefaultAsync(x => x.Id == registrationId);

                    if (stalePending != null)
                    {
                        _context.PendingRegistrations.Remove(stalePending);
                        await _context.SaveChangesAsync();
                    }

                    TempData["Success"] =
                        "ایمیل شما تأیید شده است. اکنون می‌توانی وارد شوی.";
                    return RedirectToAction(nameof(Login));
                }

                TempData["Error"] =
                    "ساخت حساب کامل نشد. از فرم زیر لینک تأیید جدید درخواست کن.";
                return View(nameof(ConfirmationPending), model);
            }
        }

        private async Task<IActionResult> ConfirmLegacyEmailAsync(
            string userId,
            string? token)
        {
            var user = await _userManager.FindByIdAsync(userId);

            if (user == null || string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] =
                    "لینک تأیید معتبر نیست. ایمیل را وارد کن تا لینک جدید ارسال شود.";
                return View(
                    nameof(ConfirmationPending),
                    new ResendConfirmationViewModel());
            }

            if (user.EmailConfirmed)
            {
                TempData["Success"] =
                    "ایمیل این حساب قبلاً تأیید شده است. اکنون می‌توانی وارد شوی.";
                return RedirectToAction(nameof(Login));
            }

            var result = await _userManager.ConfirmEmailAsync(user, token);
            if (result.Succeeded)
            {
                TempData["Success"] =
                    "ایمیل با موفقیت تأیید شد. اکنون می‌توانی وارد شوی.";
                return RedirectToAction(nameof(Login));
            }

            TempData["Error"] =
                "لینک تأیید معتبر نیست یا منقضی شده است. از فرم زیر لینک جدید بگیر.";
            return View(
                nameof(ConfirmationPending),
                new ResendConfirmationViewModel { Email = user.Email ?? string.Empty });
        }

        private async Task SendConfirmationEmailAsync(
            Guid registrationId,
            string email,
            string fullName,
            string token)
        {
            var confirmationUrl = BuildConfirmationUrl(new
            {
                id = registrationId.ToString("N"),
                token
            });

            await SendConfirmationMessageAsync(
                email,
                fullName,
                confirmationUrl);
        }

        private async Task SendLegacyConfirmationEmailAsync(ApplicationUser user)
        {
            if (string.IsNullOrWhiteSpace(user.Email))
                return;

            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var confirmationUrl = BuildConfirmationUrl(new
            {
                userId = user.Id,
                token
            });

            await SendConfirmationMessageAsync(
                user.Email,
                user.FullName ?? user.Email,
                confirmationUrl);
        }

        private string BuildConfirmationUrl(object routeValues)
        {
            var configuredBaseUrl = _configuration["App:PublicBaseUrl"];
            var hasValidPublicUrl = Uri.TryCreate(
                    configuredBaseUrl,
                    UriKind.Absolute,
                    out var publicUri) &&
                (publicUri.Scheme == Uri.UriSchemeHttps ||
                 publicUri.Scheme == Uri.UriSchemeHttp) &&
                string.IsNullOrEmpty(publicUri.UserInfo) &&
                string.IsNullOrEmpty(publicUri.Query) &&
                string.IsNullOrEmpty(publicUri.Fragment);

            if (!hasValidPublicUrl &&
                string.IsNullOrWhiteSpace(configuredBaseUrl) &&
                _environment.IsDevelopment())
            {
                var requestOrigin = $"{Request.Scheme}://{Request.Host.Value}";
                hasValidPublicUrl = Uri.TryCreate(
                        requestOrigin,
                        UriKind.Absolute,
                        out publicUri) &&
                    (publicUri.Scheme == Uri.UriSchemeHttps ||
                     publicUri.Scheme == Uri.UriSchemeHttp);
            }

            if (!hasValidPublicUrl)
            {
                throw new InvalidOperationException(
                    "Configure App:PublicBaseUrl with the public absolute application URL.");
            }

            if (!_environment.IsDevelopment() &&
                publicUri!.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException(
                    "App:PublicBaseUrl must use HTTPS outside Development.");
            }

            var url = Url.Action(
                nameof(ConfirmEmail),
                "Account",
                routeValues,
                publicUri!.Scheme,
                publicUri.Authority);

            if (string.IsNullOrWhiteSpace(url))
                throw new InvalidOperationException(
                    "Could not generate the email confirmation URL.");

            return url;
        }

        private async Task SendConfirmationMessageAsync(
            string email,
            string? fullName,
            string confirmationUrl)
        {
            var safeName = HtmlEncoder.Default.Encode(fullName ?? email);
            var safeUrl = HtmlEncoder.Default.Encode(confirmationUrl);

            var htmlMessage = $"""
                <!doctype html>
                <html lang="fa" dir="rtl">
                <body style="font-family:Arial,sans-serif;line-height:2;color:#173247">
                    <h2>تأیید ایمیل TripMate</h2>
                    <p>سلام {safeName}،</p>
                    <p>برای تأیید ایمیل و ساخت حساب کاربری، روی لینک زیر کلیک کن:</p>
                    <p><a href="{safeUrl}">تأیید ایمیل و فعال‌سازی حساب</a></p>
                    <p>این لینک تا ۲۴ ساعت معتبر است.</p>
                    <p>اگر تو در TripMate ثبت‌نام نکرده‌ای، این پیام را نادیده بگیر.</p>
                </body>
                </html>
                """;

            await _emailSender.SendEmailAsync(
                email,
                "تأیید ایمیل حساب TripMate",
                htmlMessage);
        }

        private static string GenerateConfirmationToken()
        {
            return WebEncoders.Base64UrlEncode(
                RandomNumberGenerator.GetBytes(32));
        }

        private static string HashConfirmationToken(string token)
        {
            return Convert.ToHexString(
                SHA256.HashData(Encoding.UTF8.GetBytes(token)));
        }

        private static bool IsValidConfirmationToken(
            string? token,
            string storedTokenHash)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length > 100)
                return false;

            try
            {
                var expected = Convert.FromHexString(storedTokenHash);
                var actual = SHA256.HashData(Encoding.UTF8.GetBytes(token));

                return expected.Length == actual.Length &&
                       CryptographicOperations.FixedTimeEquals(expected, actual);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }

    public class RegisterViewModel
    {
        [Required(ErrorMessage = "نام کامل را وارد کن.")]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "ایمیل را وارد کن.")]
        [EmailAddress(ErrorMessage = "ایمیل معتبر نیست.")]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "رمز عبور را وارد کن.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "تکرار رمز عبور را وارد کن.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "رمزهای عبور یکسان نیستند.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class LoginViewModel
    {
        [Required(ErrorMessage = "ایمیل را وارد کن.")]
        [EmailAddress(ErrorMessage = "ایمیل معتبر نیست.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "رمز عبور را وارد کن.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; }
    }


    public class ConfirmEmailViewModel
    {
        [StringLength(32)]
        public string? RegistrationId { get; set; }

        [StringLength(450)]
        public string? UserId { get; set; }

        [Required]
        [StringLength(100)]
        public string Token { get; set; } = string.Empty;

        public string? Email { get; set; }
    }

    public class ResendConfirmationViewModel
    {
        [Required(ErrorMessage = "ایمیل را وارد کن.")]
        [EmailAddress(ErrorMessage = "ایمیل معتبر نیست.")]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;
    }
}
