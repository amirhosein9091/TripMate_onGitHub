using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;

namespace TripMate.Controllers
{
    [Authorize]
    public class TripPhotosController : Controller
    {
        private const long MaxFileSize = 5 * 1024 * 1024;   // ۵ مگابایت برای هر عکس
        private const int MaxFilesPerUpload = 10;
        private const long MaxRequestBytes = 55_000_000;    // کل درخواست

        private static readonly Dictionary<string, string> AllowedTypes =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".png"] = "image/png",
                [".webp"] = "image/webp"
            };

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<TripPhotosController> _logger;

        public TripPhotosController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment env,
            ILogger<TripPhotosController> logger)
        {
            _context = context;
            _userManager = userManager;
            _env = env;
            _logger = logger;
        }

        // پوشه ذخیره عکس‌ها؛ بیرون از wwwroot
        private string StorageFolder =>
            Path.Combine(_env.ContentRootPath, "App_Data", "TripPhotos");

        private string? CurrentUserId() => _userManager.GetUserId(User);

        private async Task<Trip?> GetAccessibleTrip(int tripId, string userId)
        {
            var isAdmin = User.IsInRole("Admin");
            return await _context.Trips
                .AsNoTracking()
                .FirstOrDefaultAsync(t =>
                    t.Id == tripId &&
                    (isAdmin || t.OwnerId == userId ||
                     _context.TripMembers.Any(m =>
                         m.TripId == t.Id &&
                         m.UserId == userId)));
        }

        // بررسی امضای واقعی فایل (نه فقط پسوند)
        private static async Task<bool> HasValidSignature(
            IFormFile file, string extension)
        {
            var header = new byte[12];

            await using var stream = file.OpenReadStream();
            var read = await stream.ReadAtLeastAsync(
                header.AsMemory(), header.Length, throwOnEndOfStream: false);

            if (read < header.Length)
                return false;

            return extension.ToLowerInvariant() switch
            {
                ".jpg" or ".jpeg" =>
                    header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

                ".png" =>
                    header[0] == 0x89 && header[1] == 0x50 &&
                    header[2] == 0x4E && header[3] == 0x47 &&
                    header[4] == 0x0D && header[5] == 0x0A &&
                    header[6] == 0x1A && header[7] == 0x0A,

                ".webp" =>
                    header[0] == 0x52 && header[1] == 0x49 &&
                    header[2] == 0x46 && header[3] == 0x46 &&
                    header[8] == 0x57 && header[9] == 0x45 &&
                    header[10] == 0x42 && header[11] == 0x50,

                _ => false
            };
        }

        // نمایش آلبوم
        [HttpGet]
        public async Task<IActionResult> Index(int tripId)
        {
            var userId = CurrentUserId();
            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);
            if (trip == null)
                return NotFound();

            var photos = await _context.TripPhotos
                .AsNoTracking()
                .Include(p => p.UploadedBy)
                .Where(p => p.TripId == tripId)
                .OrderByDescending(p => p.UploadedAt)
                .ToListAsync();

            ViewBag.TripId = trip.Id;
            ViewBag.TripTitle = trip.Title;
            ViewBag.CurrentUserId = userId;
            ViewBag.IsOwner = trip.OwnerId == userId || User.IsInRole("Admin");

            return View(photos);
        }

        // آپلود یک یا چند عکس
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(MaxRequestBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
        public async Task<IActionResult> Upload(
            int tripId,
            List<IFormFile> files,
            string? caption)
        {
            var userId = CurrentUserId();
            if (userId == null)
                return Challenge();

            var trip = await GetAccessibleTrip(tripId, userId);
            if (trip == null)
                return NotFound();

            if (files == null || files.Count == 0)
            {
                TempData["Error"] = "هیچ عکسی انتخاب نشده است.";
                return RedirectToAction(nameof(Index), new { tripId });
            }

            if (files.Count > MaxFilesPerUpload)
            {
                TempData["Error"] =
                    $"در هر بار آپلود حداکثر {MaxFilesPerUpload} عکس مجاز است.";
                return RedirectToAction(nameof(Index), new { tripId });
            }

            caption = caption?.Trim();
            if (!string.IsNullOrEmpty(caption) && caption.Length > 500)
            {
                TempData["Error"] = "توضیح عکس نباید بیشتر از ۵۰۰ کاراکتر باشد.";
                return RedirectToAction(nameof(Index), new { tripId });
            }

            Directory.CreateDirectory(StorageFolder);

            var errors = new List<string>();
            var savedPaths = new List<string>();

            foreach (var file in files)
            {
                var originalName = Path.GetFileName(file.FileName);

                if (file.Length == 0)
                {
                    errors.Add($"{originalName}: فایل خالی است.");
                    continue;
                }

                if (file.Length > MaxFileSize)
                {
                    errors.Add($"{originalName}: حجم فایل بیشتر از ۵ مگابایت است.");
                    continue;
                }

                var extension = Path.GetExtension(originalName).ToLowerInvariant();

                if (!AllowedTypes.ContainsKey(extension))
                {
                    errors.Add($"{originalName}: فقط JPG، PNG و WEBP مجاز است.");
                    continue;
                }

                if (!await HasValidSignature(file, extension))
                {
                    errors.Add($"{originalName}: فایل یک تصویر معتبر نیست.");
                    continue;
                }

                var storedName = $"{Guid.NewGuid():N}{extension}";
                var fullPath = Path.Combine(StorageFolder, storedName);

                await using (var stream = new FileStream(
                    fullPath, FileMode.CreateNew))
                {
                    await file.CopyToAsync(stream);
                }

                savedPaths.Add(fullPath);

                if (originalName.Length > 255)
                    originalName = originalName[^255..];

                _context.TripPhotos.Add(new TripPhoto
                {
                    TripId = tripId,
                    UserId = userId,
                    FileName = storedName,
                    OriginalFileName = originalName,
                    Caption = string.IsNullOrWhiteSpace(caption) ? null : caption,
                    UploadedAt = DateTime.UtcNow
                });
            }

            if (savedPaths.Count > 0)
            {
                try
                {
                    await _context.SaveChangesAsync();
                    TempData["Success"] =
                        $"{savedPaths.Count} عکس با موفقیت اضافه شد.";
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Saving trip photos failed for trip {TripId}", tripId);

                    // جلوگیری از باقی ماندن فایل‌های بدون رکورد
                    foreach (var path in savedPaths)
                    {
                        try { System.IO.File.Delete(path); } catch { }
                    }

                    TempData["Error"] = "ذخیره عکس‌ها ناموفق بود. دوباره تلاش کن.";
                    return RedirectToAction(nameof(Index), new { tripId });
                }
            }

            if (errors.Count > 0)
                TempData["Error"] = string.Join("\n", errors);

            return RedirectToAction(nameof(Index), new { tripId });
        }

        // نمایش خود فایل تصویر؛ فقط برای اعضای سفر
        [HttpGet]
        public async Task<IActionResult> Image(int id)
        {
            var userId = CurrentUserId();
            if (userId == null)
                return Challenge();

            var photo = await _context.TripPhotos
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == id);

            if (photo == null)
                return NotFound();

            if (await GetAccessibleTrip(photo.TripId, userId) == null)
                return NotFound();

            // Path.GetFileName جلوگیری از Path Traversal
            var fullPath = Path.Combine(
                StorageFolder, Path.GetFileName(photo.FileName));

            if (!System.IO.File.Exists(fullPath))
                return NotFound();

            var extension = Path.GetExtension(fullPath);

            if (!AllowedTypes.TryGetValue(extension, out var contentType))
                return NotFound();

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "private, max-age=86400";

            return PhysicalFile(fullPath, contentType);
        }

        // حذف عکس: مالک سفر یا خود آپلودکننده
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = CurrentUserId();
            if (userId == null)
                return Challenge();

            var photo = await _context.TripPhotos
                .FirstOrDefaultAsync(p => p.Id == id);

            if (photo == null)
                return NotFound();

            var trip = await GetAccessibleTrip(photo.TripId, userId);
            if (trip == null)
                return NotFound();

            if (trip.OwnerId != userId && photo.UserId != userId && !User.IsInRole("Admin"))
                return Forbid();

            var tripId = photo.TripId;
            var fullPath = Path.Combine(
                StorageFolder, Path.GetFileName(photo.FileName));

            _context.TripPhotos.Remove(photo);
            await _context.SaveChangesAsync();

            try
            {
                if (System.IO.File.Exists(fullPath))
                    System.IO.File.Delete(fullPath);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not delete photo file {Path}", fullPath);
            }

            TempData["Success"] = "عکس حذف شد.";

            return RedirectToAction(nameof(Index), new { tripId });
        }
    }
}