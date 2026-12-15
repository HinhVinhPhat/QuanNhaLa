using System.ComponentModel.DataAnnotations;
using QuanNhaLa.Helpers;

namespace QuanNhaLa.Models;

public class LoginVm
{
    string _username = "";

    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập")]
    public string Username
    {
        // Trim ngay khi nhận dữ liệu để dán kèm dấu cách vẫn đăng nhập được.
        get => _username;
        set => _username = (value ?? "").Trim();
    }

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    public string Password { get; set; } = "";

    public bool RememberMe { get; set; }
    public string? ReturnUrl { get; set; }
}

public class ChangePasswordVm
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại")]
    public string Current { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
    [MinLength(6, ErrorMessage = "Mật khẩu mới tối thiểu 6 ký tự")]
    public string New { get; set; } = "";

    [Compare(nameof(New), ErrorMessage = "Mật khẩu nhập lại không khớp")]
    public string Confirm { get; set; } = "";
}

public class TwoFactorLoginVm
{
    [Required(ErrorMessage = "Vui lòng nhập mã xác thực")]
    [StringLength(20, ErrorMessage = "Mã xác thực không hợp lệ")]
    public string Code { get; set; } = "";

    public string? ReturnUrl { get; set; }
}

public class TwoFactorSetupVm
{
    [Required(ErrorMessage = "Vui lòng nhập mã từ ứng dụng xác thực")]
    [StringLength(20, ErrorMessage = "Mã xác thực không hợp lệ")]
    public string Code { get; set; } = "";
}

public class CustomerForm
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập họ tên"), StringLength(100)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    public string Phone { get; set; } = "";

    [EmailAddress(ErrorMessage = "Email không hợp lệ"), StringLength(100)]
    public string? Email { get; set; }

    public string? Gender { get; set; }
    public DateOnly? BirthDate { get; set; }

    [StringLength(200)] public string? Address { get; set; }
    public string Source { get; set; } = "WalkIn";
    [StringLength(500)] public string? Preferences { get; set; }
    [StringLength(500)] public string? Allergies { get; set; }
    [StringLength(1000)] public string? Notes { get; set; }
    public int? AssignedToId { get; set; }
}

public class CustomerRegisterVm
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên"), StringLength(100)]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập số điện thoại")]
    [RegularExpression(@"^0\d{9,10}$", ErrorMessage = "Số điện thoại phải bắt đầu bằng 0 và có 10-11 chữ số")]
    public string Phone { get; set; } = "";

    [EmailAddress(ErrorMessage = "Email không hợp lệ"), StringLength(100)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    public string Password { get; set; } = "";

    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp")]
    public string Confirm { get; set; } = "";
}

public class CustomerPortalVm
{
    public Customer Customer { get; set; } = null!;
    public int Points { get; set; }
    public int VisitCount { get; set; }
    public decimal TotalSpent { get; set; }
    public List<Voucher> Vouchers { get; set; } = new();
    public List<Visit> Visits { get; set; } = new();
    public List<Feedback> Feedbacks { get; set; } = new();
    public int UnreadNotifications { get; set; }
    public int PendingRatings { get; set; }
    public string Tier => Helpers.CustomerTier.Of(VisitCount, TotalSpent);
}

public class CustomerRatingVm
{
    public int FeedbackId { get; set; }
    public Feedback? Feedback { get; set; }

    [Range(1, 5, ErrorMessage = "Vui lòng chọn từ 1 đến 5 sao")]
    public int Rating { get; set; } = 5;

    [StringLength(1000, ErrorMessage = "Nhận xét tối đa 1000 ký tự")]
    public string? Comment { get; set; }
}

public class CustomerFeedbackVm
{
    public string Type { get; set; } = FeedbackTypes.Suggestion;

    [Required(ErrorMessage = "Vui lòng nhập nội dung phản hồi"), StringLength(2000)]
    public string Content { get; set; } = "";

    [Range(1, 5, ErrorMessage = "Điểm từ 1 đến 5")]
    public int? Rating { get; set; }

    public int? DishId { get; set; }
    public int? CategoryId { get; set; }
}

public class CustomerForgotPasswordVm
{
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại hoặc email")]
    [StringLength(100)]
    public string PhoneOrEmail { get; set; } = "";
}

public class CustomerResetPasswordVm
{
    [Required]
    public string Token { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới")]
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    public string Password { get; set; } = "";

    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp")]
    public string Confirm { get; set; } = "";
}

public class CustomerProfileVm
{
    [Required(ErrorMessage = "Vui lòng nhập họ tên"), StringLength(100)]
    public string FullName { get; set; } = "";

    [EmailAddress(ErrorMessage = "Email không hợp lệ"), StringLength(100)]
    public string? Email { get; set; }

    public string? Gender { get; set; }
    public DateOnly? BirthDate { get; set; }

    [StringLength(200)] public string? Address { get; set; }
    [StringLength(500)] public string? Preferences { get; set; }
    [StringLength(500)] public string? Allergies { get; set; }
}

public class CareForm
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn khách hàng")]
    public int CustomerId { get; set; }

    public string Type { get; set; } = CareTypes.Other;

    [Required(ErrorMessage = "Vui lòng nhập nội dung"), StringLength(500)]
    public string Content { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng chọn ngày hẹn")]
    public DateTime? DueDate { get; set; }

    public int? AssignedToId { get; set; }
}

public class FeedbackForm
{
    public int? CustomerId { get; set; }
    public string Type { get; set; } = FeedbackTypes.Complaint;
    public string Channel { get; set; } = "Direct";

    [Required(ErrorMessage = "Vui lòng nhập nội dung phản hồi"), StringLength(2000)]
    public string Content { get; set; } = "";

    [Range(1, 5, ErrorMessage = "Điểm từ 1 đến 5")]
    public int? Rating { get; set; }

    public int? DishId { get; set; }

    public int? CategoryId { get; set; }
}

public class EmployeeForm
{
    string _username = "";

    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập"), StringLength(50, MinimumLength = 3, ErrorMessage = "Tên đăng nhập 3-50 ký tự")]
    [RegularExpression(@"^[a-zA-Z0-9_.]+$", ErrorMessage = "Chỉ dùng chữ không dấu, số, dấu chấm và gạch dưới")]
    public string Username
    {
        // Trim trước khi kiểm tra để " nv1 " và "nv1" không thành hai tài khoản khác nhau.
        get => _username;
        set => _username = (value ?? "").Trim();
    }

    [Required(ErrorMessage = "Vui lòng nhập họ tên"), StringLength(100)]
    public string FullName { get; set; } = "";

    public string Role { get; set; } = Roles.Staff;

    [EmailAddress(ErrorMessage = "Email không hợp lệ"), StringLength(100)]
    public string? Email { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    public string Password { get; set; } = "";
}

public class EmployeeEditForm
{
    string _username = "";

    [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập"), StringLength(50, MinimumLength = 3, ErrorMessage = "Tên đăng nhập 3-50 ký tự")]
    [RegularExpression(@"^[a-zA-Z0-9_.]+$", ErrorMessage = "Chỉ dùng chữ không dấu, số, dấu chấm và gạch dưới")]
    public string Username
    {
        get => _username;
        set => _username = (value ?? "").Trim();
    }

    [Required(ErrorMessage = "Vui lòng nhập họ tên"), StringLength(100)]
    public string FullName { get; set; } = "";

    public string Role { get; set; } = Roles.Staff;

    [EmailAddress(ErrorMessage = "Email không hợp lệ"), StringLength(100)]
    public string? Email { get; set; }
}

// ---- Dữ liệu hiển thị ----

public class CustomerListItem
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public bool IsActive { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? AssignedName { get; set; }
    public int VisitCount { get; set; }
    public decimal TotalSpent { get; set; }
    public DateTime? LastVisit { get; set; }
    public string Tier => Helpers.CustomerTier.Of(VisitCount, TotalSpent);
}

public class CustomerListVm
{
    public List<CustomerListItem> Items { get; set; } = new();
    public string? Q { get; set; }
    public string Status { get; set; } = "active";
    public string Tier { get; set; } = "all";
    public string Sort { get; set; } = "name";
    public int? BirthMonth { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
}

public class CustomerImportVm
{
    public int Imported { get; set; }
    public int Skipped { get; set; }
    public List<string> Errors { get; set; } = new();
}

public class CustomerAccountItem
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? Username { get; set; }
    public bool AccountLocked { get; set; }
    public bool IsActive { get; set; }
    public bool IsEmailVerified { get; set; }
    public DateTime? AccountCreatedAt { get; set; }
}

public class CustomerAccountListVm
{
    public List<CustomerAccountItem> Items { get; set; } = new();
    public string? Q { get; set; }
    public string Status { get; set; } = "all";
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
    public int LockedCount { get; set; }
    public int UnverifiedCount { get; set; }
    public int AllCount { get; set; }
}

public class CustomerDetailVm
{
    public Customer Customer { get; set; } = null!;
    public List<Visit> Visits { get; set; } = new();
    public List<CareTask> Tasks { get; set; } = new();
    public List<Feedback> Feedbacks { get; set; } = new();
    public List<AuditLog> Audits { get; set; } = new();
    public List<LoyaltyTransaction> LoyaltyTransactions { get; set; } = new();
    public List<Voucher> Vouchers { get; set; } = new();
    public int Points { get; set; }
    public int VisitCount { get; set; }
    public decimal TotalSpent { get; set; }
    public string Tier => Helpers.CustomerTier.Of(VisitCount, TotalSpent);
}

public class VoucherListVm
{
    public List<Voucher> Items { get; set; } = new();
    public string Status { get; set; } = "active";
    public string? Q { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
    public int ActiveCount { get; set; }
    public int UsedCount { get; set; }
    public int ExpiredCount { get; set; }
}

public class VoucherCreateForm
{
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn khách hàng")]
    public int CustomerId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên ưu đãi"), StringLength(200)]
    public string Title { get; set; } = "";

    public string DiscountType { get; set; } = DiscountTypes.Amount;

    [Range(1, 100_000_000, ErrorMessage = "Giá trị ưu đãi không hợp lệ")]
    public decimal Value { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Điều kiện chi tiêu không hợp lệ")]
    public decimal MinSpend { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn hạn dùng")]
    public DateTime? ExpiresAt { get; set; }

    [StringLength(500)] public string? Note { get; set; }
}

// ---- Chiến dịch ưu đãi ----

public class CampaignForm : CampaignFilter
{
    [Required(ErrorMessage = "Vui lòng nhập tên chiến dịch"), StringLength(100)]
    public string Name { get; set; } = "";

    [Required(ErrorMessage = "Vui lòng nhập tên ưu đãi"), StringLength(200)]
    public string Title { get; set; } = "";

    public string DiscountType { get; set; } = DiscountTypes.Amount;

    [Range(1, 100_000_000, ErrorMessage = "Giá trị ưu đãi không hợp lệ")]
    public decimal Value { get; set; }

    [Range(0, 1_000_000_000, ErrorMessage = "Điều kiện chi tiêu không hợp lệ")]
    public decimal MinSpend { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn hạn dùng")]
    public DateTime? ExpiresAt { get; set; }

    [StringLength(500)] public string? Note { get; set; }
}

public class CampaignPreviewItem
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Tier { get; set; } = "";
    public int VisitCount { get; set; }
    public DateTime? LastVisit { get; set; }
    public bool HasAccount { get; set; }
    public bool HasUsableVoucher { get; set; }
}

public class CampaignCreateVm
{
    public CampaignForm Form { get; set; } = new();
    public List<CampaignPreviewItem> Preview { get; set; } = new();
    public int MatchCount { get; set; }
    public bool Previewed { get; set; }
    public string AudienceNote { get; set; } = "";
}

public class CampaignListItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string DiscountType { get; set; } = DiscountTypes.Amount;
    public decimal Value { get; set; }
    public decimal MinSpend { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedByName { get; set; }
    public string AudienceNote { get; set; } = "";
    public int Issued { get; set; }
    public int Used { get; set; }
    public int Usable { get; set; }
    public int UsedPercent => Issued == 0 ? 0 : Used * 100 / Issued;
}

public class CampaignListVm
{
    public List<CampaignListItem> Items { get; set; } = new();
    public int Total { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int TotalIssued { get; set; }
    public int TotalUsed { get; set; }
    public int Running { get; set; }
}

public class CampaignDetailsVm
{
    public VoucherCampaign Campaign { get; set; } = null!;
    public List<Voucher> Vouchers { get; set; } = new();
    public int Issued { get; set; }
    public int Used { get; set; }
    public int Usable { get; set; }
    public int ExpiredOrVoid { get; set; }
    public decimal UsedValue { get; set; }
    public string? Q { get; set; }
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
    public int UsedPercent => Issued == 0 ? 0 : Used * 100 / Issued;
}

public class TopCustomer
{    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int Visits { get; set; }
    public decimal Spent { get; set; }
}

public class MonthRevenue
{
    public string Label { get; set; } = "";
    public decimal Total { get; set; }
}

public class BirthdayItem
{
    public int CustomerId { get; set; }
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateTime Date { get; set; }
}

public class DashboardVm
{
    public int ActiveCustomers { get; set; }
    public int NewCustomersThisMonth { get; set; }
    public decimal RevenueThisMonth { get; set; }
    public int TasksDue { get; set; }
    public int TasksOverdue { get; set; }
    public int OpenFeedbacks { get; set; }
    public int OverdueFeedbacks { get; set; }
    public double? AvgRating { get; set; }
    public List<TopCustomer> TopCustomers { get; set; } = new();
    public List<MonthRevenue> Months { get; set; } = new();
    public List<BirthdayItem> Birthdays { get; set; } = new();
    public List<CareTask> MyTasks { get; set; } = new();
    public List<Feedback> RecentFeedbacks { get; set; } = new();
}

public class CareListVm
{
    public string Tab { get; set; } = "due";
    public List<CareTask> Items { get; set; } = new();
    public Dictionary<string, int> Counts { get; set; } = new();
}

public class FeedbackListVm
{
    public string Filter { get; set; } = "open";
    public string? Q { get; set; }
    public List<Feedback> Items { get; set; } = new();
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;
    public int Total { get; set; }
}

public class FeedbackDetailVm
{
    public Feedback Feedback { get; set; } = null!;
    public bool CanHandle { get; set; }
    public List<Employee> Staff { get; set; } = new();
    public List<ResolutionOption> Options { get; set; } = new();
}

public class StatRow
{
    public string Label { get; set; } = "";
    public int Count { get; set; }
    public int Count2 { get; set; }
    public decimal Amount { get; set; }
    public double? Avg { get; set; }
}

public class FeedbackStatsVm
{
    public int Days { get; set; }
    public int Total { get; set; }
    public int Complaints { get; set; }
    public int Open { get; set; }
    public int Overdue { get; set; }
    public int Resolved { get; set; }
    public double? AvgResolveHours { get; set; }
    public int SatisfiedYes { get; set; }
    public int SatisfiedNo { get; set; }
    /// <summary>Số ca khách tự chấm điểm trong ứng dụng.</summary>
    public int RatedCount { get; set; }
    public double? AvgCustomerRating { get; set; }
    /// <summary>Số ca khách chấm 4-5 sao.</summary>
    public int CsatPositive { get; set; }
    /// <summary>Số ca theo từng mức 1-5 sao, chỉ số 0..4.</summary>
    public int[] RatingCounts { get; set; } = new int[5];
    public decimal TotalCompensation { get; set; }
    public List<StatRow> ByCategory { get; set; } = new();
    public List<StatRow> Dishes { get; set; } = new();
    public List<StatRow> Resolutions { get; set; } = new();
}

public class CatalogItem
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int Used { get; set; }
}

public class CatalogVm
{
    public string Kind { get; set; } = "dish";
    public List<CatalogItem> Items { get; set; } = new();
}

public class NotificationBellVm
{
    public int Unread { get; set; }
    public List<Notification> Items { get; set; } = new();
}

// ---- Báo cáo doanh thu ----

public class ReportVm
{
    public DateTime From { get; set; }
    public DateTime To { get; set; }
    /// <summary>day hoặc month.</summary>
    public string GroupBy { get; set; } = "day";

    public decimal Revenue { get; set; }
    public decimal PrevRevenue { get; set; }
    public int Visits { get; set; }
    public int PrevVisits { get; set; }
    public int UniqueCustomers { get; set; }
    public int PrevUniqueCustomers { get; set; }
    public decimal AvgBill => Visits == 0 ? 0 : Revenue / Visits;
    public decimal PrevAvgBill => PrevVisits == 0 ? 0 : PrevRevenue / PrevVisits;

    public int NewCustomers { get; set; }

    public List<ReportPoint> Series { get; set; } = new();
    public List<ReportRow> TopCustomers { get; set; } = new();
    public List<ReportRow> BySource { get; set; } = new();
    public List<ReportRow> ByTier { get; set; } = new();
    public List<ReportRow> ByStaff { get; set; } = new();

    /// <summary>Phần trăm thay đổi so với kỳ trước; null khi kỳ trước bằng 0.</summary>
    public decimal? RevenueChange => PrevRevenue == 0 ? null : (Revenue - PrevRevenue) / PrevRevenue * 100;
    public decimal? VisitChange => PrevVisits == 0 ? null : (Visits - PrevVisits) * 100m / PrevVisits;
    public decimal? CustomerChange => PrevUniqueCustomers == 0 ? null : (UniqueCustomers - PrevUniqueCustomers) * 100m / PrevUniqueCustomers;

    public decimal MaxRevenue => Series.Count == 0 ? 0 : Series.Max(p => Math.Max(p.Revenue, p.PrevRevenue));
}

public class ReportPoint
{
    public string Label { get; set; } = "";
    public decimal Revenue { get; set; }
    public decimal PrevRevenue { get; set; }
    public int Visits { get; set; }
}

public class ReportRow
{
    public string Label { get; set; } = "";
    public string? Sub { get; set; }
    public int Count { get; set; }
    public decimal Amount { get; set; }
    public decimal Share { get; set; }
}

// ---- Khôi phục dữ liệu đã ngừng/khóa ----

public class RecycleVm
{
    public List<Customer> Customers { get; set; } = new();
    public List<Employee> Employees { get; set; } = new();
}
