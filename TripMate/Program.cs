using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using TripMate.Data;
using TripMate.Models;
using TripMate.Services;

var builder = WebApplication.CreateBuilder(args);

// Register MVC and email delivery services.
builder.Services.AddControllersWithViews();
builder.Services.AddMemoryCache();
builder.Services.Configure<SmtpEmailOptions>(
    builder.Configuration.GetSection("Email:Smtp"));
builder.Services.AddTransient<IEmailSender, SmtpEmailSender>();

// Register SQL Server database.
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = true;

        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
});

var app = builder.Build();

// Warn at startup when confirmation emails cannot be sent (see EMAIL_SETUP.md).
if (string.IsNullOrWhiteSpace(app.Configuration["Email:Smtp:Username"]) ||
    string.IsNullOrWhiteSpace(app.Configuration["Email:Smtp:Password"]))
{
    app.Logger.LogWarning(
        "Email:Smtp:Username or Email:Smtp:Password is empty. No real email will be sent; in Development messages are saved to App_Data/DevEmails. See EMAIL_SETUP.md.");
}

// Seed the permanent administrator account when its password is supplied
// through the hosting environment (AdminAccount__Password).
await using (var scope = app.Services.CreateAsyncScope())
{
    var services = scope.ServiceProvider;
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var logger = services.GetRequiredService<ILogger<Program>>();

    const string adminRole = "Admin";
    const string adminEmail = "admin@tripmate.local";
    const string adminUserName = "admin";
    var adminPassword = builder.Configuration["AdminAccount:Password"];

    if (!await roleManager.RoleExistsAsync(adminRole))
    {
        var roleResult = await roleManager.CreateAsync(new IdentityRole(adminRole));
        if (!roleResult.Succeeded)
            throw new InvalidOperationException(
                "Could not create the Admin role: " +
                string.Join("; ", roleResult.Errors.Select(e => e.Description)));
    }

    if (string.IsNullOrWhiteSpace(adminPassword))
    {
        logger.LogWarning("Admin account was not seeded. Set AdminAccount__Password in the hosting environment.");
    }
    else
    {
        var admin = await userManager.FindByNameAsync(adminUserName)
                    ?? await userManager.FindByEmailAsync(adminEmail);

        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = adminUserName,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "مدیر سیستم"
            };
            var createResult = await userManager.CreateAsync(admin, adminPassword);
            if (!createResult.Succeeded)
                throw new InvalidOperationException("Could not create the admin account: " +
                    string.Join("; ", createResult.Errors.Select(e => e.Description)));
        }
        else
        {
            var emailOwner = await userManager.FindByEmailAsync(adminEmail);
            if (emailOwner != null && emailOwner.Id != admin.Id)
                throw new InvalidOperationException("The admin email is already used by another account.");

            admin.UserName = adminUserName;
            admin.Email = adminEmail;
            admin.EmailConfirmed = true;
            admin.FullName ??= "مدیر سیستم";

            var updateResult = await userManager.UpdateAsync(admin);
            if (!updateResult.Succeeded)
                throw new InvalidOperationException("Could not update the admin account: " +
                    string.Join("; ", updateResult.Errors.Select(e => e.Description)));

            if (!await userManager.CheckPasswordAsync(admin, adminPassword))
            {
                var resetToken = await userManager.GeneratePasswordResetTokenAsync(admin);
                var resetResult = await userManager.ResetPasswordAsync(admin, resetToken, adminPassword);
                if (!resetResult.Succeeded)
                    throw new InvalidOperationException("Could not reset the admin password: " +
                        string.Join("; ", resetResult.Errors.Select(e => e.Description)));
            }
        }

        await userManager.SetLockoutEndDateAsync(admin, null);
        //await userManager.SetAccessFailedCountAsync(admin, 0);
        await userManager.ResetAccessFailedCountAsync(admin);

        if (!await userManager.IsInRoleAsync(admin, adminRole))
        {
            var roleResult = await userManager.AddToRoleAsync(admin, adminRole);
            if (!roleResult.Succeeded)
                throw new InvalidOperationException("Could not assign the Admin role: " +
                    string.Join("; ", roleResult.Errors.Select(e => e.Description)));
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
