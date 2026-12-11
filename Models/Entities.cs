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

    public int? AssignedToId { get; set; }
    public Employee? AssignedTo { get; set; }

    public List<Visit> Visits { get; set; } = new();
    public List<CareTask> CareTasks { get; set; } = new();
    public List<Feedback> Feedbacks { get; set; } = new();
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
