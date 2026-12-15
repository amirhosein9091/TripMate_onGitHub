
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using TripMate.Models;

namespace TripMate.Data
{
    public class ApplicationDbContext
        : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Trip> Trips { get; set; } = null!;

        public DbSet<TripMember> TripMembers { get; set; } = null!;
        public DbSet<TripInvitation> TripInvitations { get; set; }

        public DbSet<TripExpense> TripExpenses { get; set; } = null!;

        public DbSet<ExpenseShare> ExpenseShares { get; set; } = null!;

        public DbSet<PackingItem> PackingItems { get; set; } = null!;

        public DbSet<DestinationOption> DestinationOptions { get; set; } = null!;

        public DbSet<DestinationVote> DestinationVotes { get; set; } = null!;
        public DbSet<TripRoutePoint> TripRoutePoints { get; set; }
        public DbSet<TripPhoto> TripPhotos { get; set; } = null!;
        public DbSet<PendingRegistration> PendingRegistrations { get; set; } = null!;
        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<PendingRegistration>(entity =>
            {
                entity.HasKey(x => x.Id);
                entity.Property(x => x.Id).ValueGeneratedNever();
                entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
                entity.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
                entity.Property(x => x.FullName).HasMaxLength(100).IsRequired();
                entity.Property(x => x.PasswordHash).HasMaxLength(512).IsRequired();
                entity.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
                entity.HasIndex(x => x.NormalizedEmail).IsUnique();
                entity.HasIndex(x => x.ExpiresAtUtc);
            });

            // هر سفر می‌تواند چند هزینه داشته باشد.
            builder.Entity<TripExpense>()
                .HasOne(e => e.Trip)
                .WithMany()
                .HasForeignKey(e => e.TripId)
                .OnDelete(DeleteBehavior.Cascade);

            // پرداخت‌کننده هزینه باید یک کاربر معتبر باشد.
            builder.Entity<TripExpense>()
                .HasOne(e => e.PaidByUser)
                .WithMany()
                .HasForeignKey(e => e.PaidByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // هر هزینه می‌تواند چند سهم داشته باشد.
            builder.Entity<ExpenseShare>()
                .HasOne(s => s.TripExpense)
                .WithMany(e => e.Shares)
                .HasForeignKey(s => s.TripExpenseId)
                .OnDelete(DeleteBehavior.Cascade);

            // هر سهم متعلق به یک کاربر است.
            builder.Entity<ExpenseShare>()
                .HasOne(s => s.User)
                .WithMany()
                .HasForeignKey(s => s.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // جلوگیری از ثبت چند سهم برای یک کاربر در یک هزینه.
            builder.Entity<ExpenseShare>()
                .HasIndex(s => new { s.TripExpenseId, s.UserId })
                .IsUnique();

            // هر سفر چند مقصد پیشنهادی دارد.
            builder.Entity<DestinationOption>()
                .HasOne(d => d.Trip)
                .WithMany()
                .HasForeignKey(d => d.TripId)
                .OnDelete(DeleteBehavior.Cascade);

            // حذف گزینه مقصد، رأی‌های ثبت‌شده برای آن را حذف می‌کند.
            builder.Entity<DestinationVote>()
                .HasOne(v => v.DestinationOption)
                .WithMany()
                .HasForeignKey(v => v.DestinationOptionId)
                .OnDelete(DeleteBehavior.Cascade);

            // هر رأی متعلق به یک کاربر است.
            builder.Entity<DestinationVote>()
                .HasOne(v => v.User)
                .WithMany()
                .HasForeignKey(v => v.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // جلوگیری از ثبت چند رأی توسط یک کاربر برای یک گزینه مقصد.
            builder.Entity<DestinationVote>()
                .HasIndex(v => new
                {
                    v.DestinationOptionId,
                    v.UserId
                })
                .IsUnique();
            // تنظیم ارتباط دعوت‌شونده با کاربر
            builder.Entity<TripInvitation>()
                .HasOne(i => i.InvitedUser)
                .WithMany()
                .HasForeignKey(i => i.InvitedUserId)
                .OnDelete(DeleteBehavior.NoAction);

            // تنظیم ارتباط دعوت‌کننده با کاربر
            builder.Entity<TripInvitation>()
                .HasOne(i => i.InvitedByUser)
                .WithMany()
                .HasForeignKey(i => i.InvitedByUserId)
                .OnDelete(DeleteBehavior.NoAction);
            
            // هر کاربر فقط یک دعوت‌نامه در انتظار پاسخ برای هر سفر می‌تواند داشته باشد.
            builder.Entity<TripInvitation>()
                .HasIndex(i => new { i.TripId, i.InvitedUserId })
                .IsUnique()
                .HasFilter("[Status] = N'Pending'");
            // حفظ ایندکس مستقل سفر برای جست‌وجوی تمام دعوت‌نامه‌ها
            builder.Entity<TripInvitation>()
                .HasIndex(i => i.TripId);
            // هر سفر چند عکس دارد؛ با حذف سفر، رکورد عکس‌ها هم حذف می‌شود.
            builder.Entity<TripPhoto>()
                .HasOne(p => p.Trip)
                .WithMany()
                .HasForeignKey(p => p.TripId)
                .OnDelete(DeleteBehavior.Cascade);

            // آپلودکننده عکس
            builder.Entity<TripPhoto>()
                .HasOne(p => p.UploadedBy)
                .WithMany()
                .HasForeignKey(p => p.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TripPhoto>()
                .HasIndex(p => p.TripId);
        }
    }
}
