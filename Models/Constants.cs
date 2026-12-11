namespace QuanNhaLa.Models;

public static class Roles
{
    public const string Manager = "Manager";
    public const string Staff = "Staff";
}

/// <summary>Tên claim riêng dùng chung giữa lúc đăng nhập và middleware.</summary>
public static class AccountClaims
{
    public const string MustChangePassword = "must_change_password";
}

public static class CareStatus
{
    public const string Pending = "Pending";
    public const string Done = "Done";
    public const string Cancelled = "Cancelled";
}

public static class CareTypes
{
    public const string Birthday = "Birthday";
    public const string FollowUp = "FollowUp";
    public const string ThankYou = "ThankYou";
    public const string Promo = "Promo";
    public const string Other = "Other";
}

public static class FeedbackStatus
{
    public const string New = "New";
    public const string Processing = "Processing";
    public const string Resolved = "Resolved";
    public const string Closed = "Closed";
}

public static class FeedbackTypes
{
    public const string Complaint = "Complaint";
    public const string Suggestion = "Suggestion";
    public const string Praise = "Praise";
}

/// <summary>Nhãn tiếng Việt cho các mã lưu trong CSDL.</summary>
public static class Labels
{
    public static readonly Dictionary<string, string> Role = new()
    {
        [Roles.Manager] = "Quản lý",
        [Roles.Staff] = "Nhân viên",
    };

    public static readonly Dictionary<string, string> Source = new()
    {
        ["WalkIn"] = "Khách vãng lai",
        ["Facebook"] = "Facebook",
        ["Zalo"] = "Zalo",
        ["GoogleMaps"] = "Google Maps",
        ["Referral"] = "Người quen giới thiệu",
        ["Other"] = "Khác",
    };

    public static readonly Dictionary<string, string> Gender = new()
    {
        ["Nam"] = "Nam",
        ["Nữ"] = "Nữ",
        ["Khác"] = "Khác",
    };

    public static readonly Dictionary<string, string> CareType = new()
    {
        [CareTypes.Birthday] = "Chúc mừng sinh nhật",
        [CareTypes.FollowUp] = "Hỏi thăm khách lâu không quay lại",
        [CareTypes.ThankYou] = "Cảm ơn sau buổi ăn",
        [CareTypes.Promo] = "Mời ưu đãi",
        [CareTypes.Other] = "Khác",
    };

    public static readonly Dictionary<string, string> FeedbackType = new()
    {
        [FeedbackTypes.Complaint] = "Khiếu nại",
        [FeedbackTypes.Suggestion] = "Góp ý",
        [FeedbackTypes.Praise] = "Khen ngợi",
    };

    public static readonly Dictionary<string, string> Channel = new()
    {
        ["Direct"] = "Tại quán",
        ["Phone"] = "Điện thoại",
        ["Facebook"] = "Facebook",
        ["Zalo"] = "Zalo",
        ["Google"] = "Google Maps",
        ["Other"] = "Khác",
    };

    public static readonly Dictionary<string, string> Status = new()
    {
        [CareStatus.Pending] = "Chờ thực hiện",
        [CareStatus.Done] = "Đã xong",
        [CareStatus.Cancelled] = "Đã hủy",
        [FeedbackStatus.New] = "Mới tiếp nhận",
        [FeedbackStatus.Processing] = "Đang xử lý",
        [FeedbackStatus.Resolved] = "Đã giải quyết",
        [FeedbackStatus.Closed] = "Đã đóng",
    };

    static readonly Dictionary<string, string> BadgeClass = new()
    {
        [CareStatus.Pending] = "text-bg-warning",
        [CareStatus.Done] = "text-bg-success",
        [CareStatus.Cancelled] = "text-bg-secondary",
        [FeedbackStatus.New] = "text-bg-danger",
        [FeedbackStatus.Processing] = "text-bg-warning",
        [FeedbackStatus.Resolved] = "text-bg-success",
        [FeedbackStatus.Closed] = "text-bg-secondary",
        [FeedbackTypes.Complaint] = "text-bg-danger",
        [FeedbackTypes.Suggestion] = "text-bg-info",
        [FeedbackTypes.Praise] = "text-bg-success",
    };

    static string Of(Dictionary<string, string> map, string? key) =>
        key is not null && map.TryGetValue(key, out var value) ? value : key ?? "";

    public static string RoleName(string? k) => Of(Role, k);
    public static string SourceName(string? k) => Of(Source, k);
    public static string CareTypeName(string? k) => Of(CareType, k);
    public static string FeedbackTypeName(string? k) => Of(FeedbackType, k);
    public static string ChannelName(string? k) => Of(Channel, k);
    public static string StatusName(string? k) => Of(Status, k);
    public static string Badge(string? k) =>
        k is not null && BadgeClass.TryGetValue(k, out var c) ? c : "text-bg-light";
}
