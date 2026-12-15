using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using TripMate.Models;

namespace TripMate.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IEmailSender _emailSender;
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IEmailSender emailSender,
            IConfiguration configuration,
            IWebHostEnvironment environment,
            ILogger<AccountController> logger)
        {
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

            if (!ModelState.IsValid)
                return View(model);

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName.Trim()
            };

            var result = await _userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                try
                {
                    await SendEmailConfirmationAsync(user);
                    TempData["Success"] =
                        "حساب ساخته شد. لینک تأیید به ایمیل شما ارسال شد.";
                }
                catch (Exception exception)
                {
                    _logger.LogError(
                        exception,
                        "Could not send the confirmation email for user {UserId}.",
                        user.Id);

                    TempData["Error"] =
                        "حساب ساخته شد، اما ارسال ایمیل موفق نبود. تنظیمات ایمیل را بررسی کنید و دوباره درخواست ارسال لینک بدهید.";
                }

                TempData["ConfirmationEmail"] = user.Email;
                return RedirectToAction(nameof(ConfirmationPending));
            }

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        [HttpGet]
        public IActionResult ConfirmationPending()
        {
            var email = TempData["ConfirmationEmail"] as string ?? string.Empty;
            return View(new ResendConfirmationViewModel { Email = email });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResendConfirmation(
            ResendConfirmationViewModel model)
        {
            model.Email = model.Email?.Trim() ?? string.Empty;

            if (!ModelState.IsValid)
                return View(nameof(ConfirmationPending), model);

            var user = await _userManager.FindByEmailAsync(model.Email);

            if (user != null && !user.EmailConfirmed)
            {
                try
                {
                    await SendEmailConfirmationAsync(user);
                }
                catch (Exception exception)
                {
                    _logger.LogError(
                        exception,
                        "Could not resend the confirmation email for user {UserId}.",
                        user.Id);
                }
            }

            // Keep the response identical whether or not the account exists.
            TempData["Success"] =
                "اگر حساب تأییدنشده‌ای با این ایمیل وجود داشته باشد، لینک تأیید جدید ارسال خواهد شد.";
            TempData["ConfirmationEmail"] = model.Email;

            return RedirectToAction(nameof(ConfirmationPending));
        }

        [HttpGet]
        public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
        {
            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(token))
            {
                TempData["Error"] = "لینک تأیید ایمیل معتبر نیست.";
                return RedirectToAction(nameof(Login));
            }

            var user = await _userManager.FindByIdAsync(userId);

            if (user == null)
            {
                TempData["Error"] = "لینک تأیید ایمیل معتبر نیست یا حساب کاربری پیدا نشد.";
                return RedirectToAction(nameof(Login));
            }

            if (user.EmailConfirmed)
            {
                TempData["Success"] = "ایمیل این حساب قبلاً تأیید شده است. می‌توانید وارد شوید.";
                return RedirectToAction(nameof(Login));
            }

            var result = await _userManager.ConfirmEmailAsync(user, token);

            if (result.Succeeded)
            {
                TempData["Success"] = "ایمیل شما با موفقیت تأیید شد. اکنون می‌توانید وارد شوید.";
            }
            else
            {
                TempData["Error"] =
                    "لینک تأیید نامعتبر یا منقضی شده است. برای دریافت لینک جدید درخواست بدهید.";
            }

            return RedirectToAction(nameof(Login));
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

        private async Task SendEmailConfirmationAsync(ApplicationUser user)
        {
            var email = user.Email;

            if (string.IsNullOrWhiteSpace(email))
                throw new InvalidOperationException(
                    "A valid email address is required for confirmation.");

            var configuredBaseUrl = _configuration["App:PublicBaseUrl"];

            if (!Uri.TryCreate(
                    configuredBaseUrl,
                    UriKind.Absolute,
                    out var publicUri) ||
                (publicUri.Scheme != Uri.UriSchemeHttps &&
                 publicUri.Scheme != Uri.UriSchemeHttp) ||
                !string.IsNullOrEmpty(publicUri.UserInfo) ||
                !string.IsNullOrEmpty(publicUri.Query) ||
                !string.IsNullOrEmpty(publicUri.Fragment))
            {
                throw new InvalidOperationException(
                    "Configure App:PublicBaseUrl with the public absolute application URL.");
            }

            if (!_environment.IsDevelopment() &&
                publicUri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException(
                    "App:PublicBaseUrl must use HTTPS outside Development.");
            }

            var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
            var confirmationUrl = Url.Action(
                nameof(ConfirmEmail),
                "Account",
                new { userId = user.Id, token },
                publicUri.Scheme,
                publicUri.Authority);

            if (string.IsNullOrWhiteSpace(confirmationUrl))
                throw new InvalidOperationException(
                    "Could not generate the email confirmation URL.");

            var safeName = HtmlEncoder.Default.Encode(
                user.FullName ?? email);
            var safeUrl = HtmlEncoder.Default.Encode(confirmationUrl);

            var htmlMessage = $"""
                <!doctype html>
                <html lang="fa" dir="rtl">
                <body style="font-family:Arial,sans-serif;line-height:2;color:#173247">
                    <h2>تأیید ایمیل TripMate</h2>
                    <p>سلام {safeName}،</p>
                    <p>برای فعال‌کردن حساب خود، روی لینک زیر کلیک کنید:</p>
                    <p><a href="{safeUrl}">تأیید آدرس ایمیل</a></p>
                    <p>اگر شما در TripMate ثبت‌نام نکرده‌اید، این پیام را نادیده بگیرید.</p>
                </body>
                </html>
                """;

            await _emailSender.SendEmailAsync(
                email,
                "تأیید آدرس ایمیل حساب TripMate",
                htmlMessage);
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

    public class ResendConfirmationViewModel
    {
        [Required(ErrorMessage = "ایمیل را وارد کن.")]
        [EmailAddress(ErrorMessage = "ایمیل معتبر نیست.")]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;
    }
}
