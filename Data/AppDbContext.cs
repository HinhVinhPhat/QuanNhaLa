using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Models;

namespace QuanNhaLa.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<CareTask> CareTasks => Set<CareTask>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<FeedbackLog> FeedbackLogs => Set<FeedbackLog>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Dish> Dishes => Set<Dish>();
    public DbSet<IssueCategory> IssueCategories => Set<IssueCategory>();
    public DbSet<ResolutionOption> ResolutionOptions => Set<ResolutionOption>();
    public DbSet<LoginSession> LoginSessions => Set<LoginSession>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<LoyaltyTransaction> LoyaltyTransactions => Set<LoyaltyTransaction>();
    public DbSet<Voucher> Vouchers => Set<Voucher>();
    public DbSet<VoucherCampaign> VoucherCampaigns => Set<VoucherCampaign>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Employee>(e =>
        {
            e.Property(x => x.Username).HasMaxLength(50).IsRequired();
            e.Property(x => x.PasswordHash).HasMaxLength(300).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Role).HasMaxLength(20).IsRequired();
            e.Property(x => x.Email).HasMaxLength(100);
            e.Property(x => x.TwoFactorSecret).HasMaxLength(100);
            e.Property(x => x.TwoFactorRecoveryCodes).HasMaxLength(1200);
            e.HasIndex(x => x.Username).IsUnique();
        });

        b.Entity<Customer>(e =>
        {
            e.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(15).IsRequired();
            e.Property(x => x.Email).HasMaxLength(100);
            e.Property(x => x.Gender).HasMaxLength(10);
            e.Property(x => x.Address).HasMaxLength(200);
            e.Property(x => x.Source).HasMaxLength(30).IsRequired();
            e.Property(x => x.Preferences).HasMaxLength(500);
            e.Property(x => x.Allergies).HasMaxLength(500);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.Username).HasMaxLength(50);
            e.Property(x => x.PasswordHash).HasMaxLength(300);
            e.Property(x => x.EmailVerifyTokenHash).HasMaxLength(300);
            e.Property(x => x.PasswordResetTokenHash).HasMaxLength(300);
            e.Ignore(x => x.HasAccount);
            e.Ignore(x => x.IsEmailVerified);
            e.HasIndex(x => x.Phone).IsUnique();
            e.HasIndex(x => x.Username).IsUnique().HasFilter("[Username] IS NOT NULL");
            e.HasIndex(x => x.FullName);
            e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Visit>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 0);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => x.VisitDate);
            e.HasOne(x => x.Customer).WithMany(c => c.Visits).HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CareTask>(e =>
        {
            e.Property(x => x.Type).HasMaxLength(20).IsRequired();
            e.Property(x => x.Content).HasMaxLength(500).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.Result).HasMaxLength(500);
            e.HasIndex(x => new { x.Status, x.DueDate });
            e.HasOne(x => x.Customer).WithMany(c => c.CareTasks).HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Feedback>(e =>
        {
            e.Property(x => x.Type).HasMaxLength(20).IsRequired();
            e.Property(x => x.Channel).HasMaxLength(20).IsRequired();
            e.Property(x => x.Content).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.Resolution).HasMaxLength(1000);
            e.Property(x => x.CustomerComment).HasMaxLength(1000);
            e.Property(x => x.Compensation).HasPrecision(18, 0);
            e.Ignore(x => x.IsOverdue);
            e.HasIndex(x => new { x.Status, x.DueDate });
            e.HasOne(x => x.Customer).WithMany(c => c.Feedbacks).HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.AssignedTo).WithMany().HasForeignKey(x => x.AssignedToId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Dish).WithMany().HasForeignKey(x => x.DishId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.ResolutionOption).WithMany().HasForeignKey(x => x.ResolutionOptionId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Dish>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<IssueCategory>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<ResolutionOption>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => x.Name).IsUnique();
        });

        b.Entity<FeedbackLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(40).IsRequired();
            e.Property(x => x.Note).HasMaxLength(1000);
            e.HasOne(x => x.Feedback).WithMany(f => f.Logs).HasForeignKey(x => x.FeedbackId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(50).IsRequired();
            e.Property(x => x.Entity).HasMaxLength(30).IsRequired();
            e.Property(x => x.Note).HasMaxLength(1000);
            e.HasIndex(x => new { x.Entity, x.EntityId });
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<LoginSession>(e =>
        {
            e.Property(x => x.Key).HasMaxLength(64).IsRequired();
            e.Property(x => x.Ip).HasMaxLength(45);
            e.Property(x => x.UserAgent).HasMaxLength(300);
            e.Ignore(x => x.IsActive);
            e.HasIndex(x => x.Key).IsUnique();
            e.HasIndex(x => new { x.EmployeeId, x.RevokedAt });
            e.HasOne(x => x.Employee).WithMany(x => x.Sessions).HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Notification>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Message).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Url).HasMaxLength(300);
            e.Property(x => x.Kind).HasMaxLength(30).IsRequired();
            e.Property(x => x.DedupeKey).HasMaxLength(200);
            e.Ignore(x => x.IsRead);
            e.HasIndex(x => new { x.EmployeeId, x.ReadAt });
            e.HasIndex(x => new { x.CustomerId, x.ReadAt });
            e.HasIndex(x => x.DedupeKey);
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<LoyaltyTransaction>(e =>
        {
            e.Property(x => x.Kind).HasMaxLength(20).IsRequired();
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasIndex(x => new { x.CustomerId, x.CreatedAt });
            e.HasIndex(x => x.VisitId);
            e.HasOne(x => x.Customer).WithMany(c => c.LoyaltyTransactions).HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Voucher>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(20).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.DiscountType).HasMaxLength(20).IsRequired();
            e.Property(x => x.Status).HasMaxLength(20).IsRequired();
            e.Property(x => x.Source).HasMaxLength(20).IsRequired();
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.MinSpend).HasPrecision(18, 0);
            e.Property(x => x.Note).HasMaxLength(500);
            e.Ignore(x => x.IsUsable);
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.Status, x.ExpiresAt });
            e.HasIndex(x => x.CustomerId);
            e.HasOne(x => x.Customer).WithMany(c => c.Vouchers).HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.UsedByEmployee).WithMany().HasForeignKey(x => x.UsedByEmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Campaign).WithMany(c => c.Vouchers).HasForeignKey(x => x.CampaignId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<VoucherCampaign>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.DiscountType).HasMaxLength(20).IsRequired();
            e.Property(x => x.Value).HasPrecision(18, 2);
            e.Property(x => x.MinSpend).HasPrecision(18, 0);
            e.Property(x => x.Note).HasMaxLength(500);
            e.Property(x => x.AudienceNote).HasMaxLength(300).IsRequired();
            e.HasIndex(x => x.CreatedAt);
            e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
