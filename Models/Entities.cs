namespace QuanNhaLa.Models;

public class Employee
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Role { get; set; } = Roles.Staff;
    public bool IsActive { get; set; } = true;

    /// <summary>Bắt đổi mật khẩu ở lần đăng nhập kế tiếp (tài khoản mới hoặc vừa được đặt lại mật khẩu).</summary>
    public bool MustChangePassword { get; set; }

    /// <summary>Email nhận thông báo (không bắt buộc).</summary>
    public string? Email { get; set; }

    public bool TwoFactorEnabled { get; set; }
    /// <summary>Khóa TOTP dạng base32, chỉ dùng khi bật 2 lớp.</summary>
    public string? TwoFactorSecret { get; set; }
    /// <summary>Mã dự phòng đã băm, phân cách bằng dấu chấm phẩy.</summary>
    public string? TwoFactorRecoveryCodes { get; set; }

    public List<LoginSession> Sessions { get; set; } = new();
}

/// <summary>Một phiên đăng nhập (một thiết bị/trình duyệt) để có thể thu hồi từ xa.</summary>
public class LoginSession
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public string Key { get; set; } = "";
    public string? Ip { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime LastSeenAt { get; set; } = DateTime.Now;
    public DateTime? RevokedAt { get; set; }

    public bool IsActive => RevokedAt is null;
}

/// <summary>Thông báo trong ứng dụng (kèm gửi email nếu cấu hình SMTP).</summary>
public class Notification
{
    public int Id { get; set; }
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    /// <summary>Thông báo gửi cho tài khoản khách hàng (nếu có).</summary>
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Url { get; set; }
    public string Kind { get; set; } = NotificationKinds.System;
    /// <summary>Khóa chống trùng (cùng một việc chỉ báo một lần cho một người).</summary>
    public string? DedupeKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? ReadAt { get; set; }
    public DateTime? EmailedAt { get; set; }

    public bool IsRead => ReadAt is not null;
}

/// <summary>Một lần cộng/trừ điểm tích lũy. Số dư = tổng Points.</summary>
public class LoyaltyTransaction
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int Points { get; set; }
    public string Kind { get; set; } = PointKinds.Earn;
    public string? Note { get; set; }
    public int? VisitId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Một chiến dịch phát voucher hàng loạt cho một nhóm khách.</summary>
public class VoucherCampaign
{
    public int Id { get; set; }
    /// <summary>Tên chiến dịch (nội bộ, dùng để tra cứu).</summary>
    public string Name { get; set; } = "";
    public string Title { get; set; } = "";
    public string DiscountType { get; set; } = DiscountTypes.Amount;
    public decimal Value { get; set; }
    public decimal MinSpend { get; set; }
    public DateTime ExpiresAt { get; set; }
    public string? Note { get; set; }
    /// <summary>Mô tả tệp khách đã chọn (hạng, lần ghé gần nhất, điều kiện).</summary>
    public string AudienceNote { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public int? CreatedById { get; set; }
    public Employee? CreatedBy { get; set; }

    public List<Voucher> Vouchers { get; set; } = new();
}

/// <summary>Voucher/ưu đãi phát cho khách.</summary>
public class Voucher
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    /// <summary>Chiến dịch đã phát voucher này (nếu có).</summary>
    public int? CampaignId { get; set; }
    public VoucherCampaign? Campaign { get; set; }
    public string Title { get; set; } = "";
    /// <summary>Amount (số tiền) hoặc Percent (phần trăm).</summary>
    public string DiscountType { get; set; } = DiscountTypes.Amount;
    public decimal Value { get; set; }
    public decimal MinSpend { get; set; }
    public string Status { get; set; } = VoucherStatus.Active;
    public string Source { get; set; } = VoucherSources.Manual;
    public DateTime IssuedAt { get; set; } = DateTime.Now;
    public DateTime ExpiresAt { get; set; }
    public DateTime? UsedAt { get; set; }
    public int? UsedByEmployeeId { get; set; }
    public Employee? UsedByEmployee { get; set; }
    public string? Note { get; set; }

    public bool IsUsable => Status == VoucherStatus.Active && ExpiresAt.Date >= DateTime.Today;
}

/// <summary>Nhật ký thay đổi dữ liệu: ai làm gì, trên bản ghi nào, khi nào.</summary>
public class AuditLog
{
    public int Id { get; set; }
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public int EntityId { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

public class Customer
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? Gender { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? Address { get; set; }
    public string Source { get; set; } = "WalkIn";
    public string? Preferences { get; set; }
    public string? Allergies { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public bool IsActive { get; set; } = true;

    /// <summary>Tên đăng nhập của tài khoản khách (thường là số điện thoại); null nếu chưa có tài khoản.</summary>
    public string? Username { get; set; }
    /// <summary>Mật khẩu đã băm; null nếu khách chưa tự đăng ký tài khoản.</summary>
    public string? PasswordHash { get; set; }
    public DateTime? AccountCreatedAt { get; set; }
    /// <summary>Tài khoản bị khóa đăng nhập (không ảnh hưởng việc chăm sóc khách).</summary>
    public bool AccountLocked { get; set; }

    public bool HasAccount => !string.IsNullOrEmpty(PasswordHash);

    /// <summary>Thời điểm khách xác minh quyền sở hữu email; null = chưa xác minh.</summary>
    public DateTime? EmailVerifiedAt { get; set; }
    public string? EmailVerifyTokenHash { get; set; }
    public DateTime? EmailVerifyExpiresAt { get; set; }

    /// <summary>Mã đặt lại mật khẩu (đã băm) và hạn dùng.</summary>
    public string? PasswordResetTokenHash { get; set; }
    public DateTime? PasswordResetExpiresAt { get; set; }

    public bool IsEmailVerified => EmailVerifiedAt is not null;

    public int? AssignedToId { get; set; }
    public Employee? AssignedTo { get; set; }

    public List<Visit> Visits { get; set; } = new();
    public List<CareTask> CareTasks { get; set; } = new();
    public List<Feedback> Feedbacks { get; set; } = new();
    public List<LoyaltyTransaction> LoyaltyTransactions { get; set; } = new();
    public List<Voucher> Vouchers { get; set; } = new();
}

/// <summary>Một lần khách ghé quán.</summary>
public class Visit
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public DateTime VisitDate { get; set; }
    public decimal Amount { get; set; }
    public int PartySize { get; set; } = 1;
    public string? Note { get; set; }
}

public class CareTask
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Type { get; set; } = CareTypes.Other;
    public string Content { get; set; } = "";
    public DateTime DueDate { get; set; }
    public string Status { get; set; } = CareStatus.Pending;
    public int? AssignedToId { get; set; }
    public Employee? AssignedTo { get; set; }
    public string? Result { get; set; }
    public bool IsAuto { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime? CompletedAt { get; set; }
}

public class Feedback
{
    public int Id { get; set; }
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public string Type { get; set; } = FeedbackTypes.Complaint;
    public string Channel { get; set; } = "Direct";
    public string Content { get; set; } = "";
    public int? Rating { get; set; }
    public string Status { get; set; } = FeedbackStatus.New;
    public int? AssignedToId { get; set; }
    public Employee? AssignedTo { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime DueDate { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public string? Resolution { get; set; }

    /// <summary>Món khách phản hồi (nếu có).</summary>
    public int? DishId { get; set; }
    public Dish? Dish { get; set; }
    public int? CategoryId { get; set; }
    public IssueCategory? Category { get; set; }
    /// <summary>Hướng giải quyết: xin lỗi, tặng món, giảm giá, hoàn tiền...</summary>
    public int? ResolutionOptionId { get; set; }
    public ResolutionOption? ResolutionOption { get; set; }
    /// <summary>Giá trị đền bù (tiền món tặng, voucher, hoàn tiền).</summary>
    public decimal? Compensation { get; set; }
    /// <summary>Sau xử lý khách có hài lòng không (null = chưa xác nhận).</summary>
    public bool? CustomerSatisfied { get; set; }
    /// <summary>Khách tự chấm điểm kết quả xử lý 1-5 sao trong ứng dụng khách (null = chưa chấm).</summary>
    public int? CustomerRating { get; set; }
    public string? CustomerComment { get; set; }
    public DateTime? CustomerRatedAt { get; set; }
    public List<FeedbackLog> Logs { get; set; } = new();

    public bool IsOverdue =>
        Status is FeedbackStatus.New or FeedbackStatus.Processing && DueDate < DateTime.Now;
}

public class FeedbackLog
{
    public int Id { get; set; }
    public int FeedbackId { get; set; }
    public Feedback? Feedback { get; set; }
    public int? EmployeeId { get; set; }
    public Employee? Employee { get; set; }
    public string Action { get; set; } = "";
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}

/// <summary>Danh mục món ăn do quản lý quản lý.</summary>
public class Dish
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

/// <summary>Danh mục hướng giải quyết khiếu nại do quản lý quản lý.</summary>
public class ResolutionOption
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

/// <summary>Danh mục nhóm vấn đề của phản hồi (chất lượng món, phục vụ chậm...).</summary>
public class IssueCategory
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}
