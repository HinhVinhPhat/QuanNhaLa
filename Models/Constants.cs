namespace QuanNhaLa.Models;

public static class Roles
{
    public const string Manager = "Manager";
    public const string Staff = "Staff";
    /// <summary>Tài khoản khách hàng tự đăng ký, chỉ dùng trong khu vực /CustomerPortal.</summary>
    public const string Customer = "Customer";
}

/// <summary>Tên claim riêng dùng chung giữa lúc đăng nhập và middleware.</summary>
public static class AccountClaims
{
    public const string MustChangePassword = "must_change_password";
    public const string SessionKey = "session_key";
    /// <summary>Cookie tạm sau khi đúng mật khẩu nhưng chưa nhập mã 2 lớp.</summary>
    public const string TwoFactorScheme = "TwoFactor";
    public const string PendingRemember = "2fa_remember";
    public const string PendingReturnUrl = "2fa_return";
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

public static class PointKinds
{
    public const string Earn = "Earn";
    public const string Redeem = "Redeem";
    public const string Birthday = "Birthday";
    public const string Adjust = "Adjust";
}

public static class VoucherStatus
{
    public const string Active = "Active";
    public const string Used = "Used";
    public const string Expired = "Expired";
    public const string Void = "Void";
}

public static class VoucherSources
{
    public const string Manual = "Manual";
    public const string Birthday = "Birthday";
    public const string Points = "Points";
    public const string Feedback = "Feedback";
    public const string Campaign = "Campaign";
}

public static class DiscountTypes
{
    public const string Amount = "Amount";
    public const string Percent = "Percent";
}

public static class NotificationKinds
{
    public const string Feedback = "Feedback";
    public const string CareTask = "CareTask";
    public const string Birthday = "Birthday";
    public const string Voucher = "Voucher";
    public const string System = "System";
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
        ["Online"] = "Tự đăng ký",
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
        ["Portal"] = "Ứng dụng khách hàng",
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

    public static readonly Dictionary<string, string> VoucherStatus = new()
    {
        [Models.VoucherStatus.Active] = "Đang dùng được",
        [Models.VoucherStatus.Used] = "Đã dùng",
        [Models.VoucherStatus.Expired] = "Hết hạn",
        [Models.VoucherStatus.Void] = "Đã hủy",
    };

    public static readonly Dictionary<string, string> VoucherSource = new()
    {
        [VoucherSources.Manual] = "Quản lý phát",
        [VoucherSources.Birthday] = "Sinh nhật",
        [VoucherSources.Points] = "Đổi điểm",
        [VoucherSources.Feedback] = "Đền bù phản hồi",
        [VoucherSources.Campaign] = "Chiến dịch ưu đãi",
    };

    public static readonly Dictionary<string, string> PointKind = new()
    {
        [PointKinds.Earn] = "Tích điểm",
        [PointKinds.Redeem] = "Đổi quà",
        [PointKinds.Birthday] = "Quà sinh nhật",
        [PointKinds.Adjust] = "Điều chỉnh",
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
    public static string GenderName(string? k) => Of(Gender, k);
    public static string SourceName(string? k) => Of(Source, k);
    public static string CareTypeName(string? k) => Of(CareType, k);
    public static string FeedbackTypeName(string? k) => Of(FeedbackType, k);
    public static string ChannelName(string? k) => Of(Channel, k);
    public static string StatusName(string? k) => Of(Status, k);
    public static string VoucherStatusName(string? k) => Of(VoucherStatus, k);
    public static string VoucherSourceName(string? k) => Of(VoucherSource, k);
    public static string PointKindName(string? k) => Of(PointKind, k);
    public static string DiscountText(string? type, decimal value) =>
        type == DiscountTypes.Percent ? $"{value:0.#}%" : QuanNhaLa.Helpers.Fmt.Money(value);
    public static string NotificationKindName(string? k) => k switch
    {
        NotificationKinds.Feedback => "Phản hồi",
        NotificationKinds.CareTask => "Chăm sóc",
        NotificationKinds.Birthday => "Sinh nhật",
        NotificationKinds.Voucher => "Ưu đãi",
        _ => "Hệ thống",
    };
    public static string Badge(string? k) =>
        k is not null && BadgeClass.TryGetValue(k, out var c) ? c : "text-bg-light";

    /// <summary>Lớp Tailwind cho nhãn trạng thái/loại.</summary>
    public static string Tone(string? k) => k switch
    {
        CareStatus.Pending or FeedbackStatus.Processing => "bg-amber-50 text-amber-700 ring-1 ring-inset ring-amber-200",
        CareStatus.Done or FeedbackStatus.Resolved or FeedbackTypes.Praise => "bg-brand-50 text-brand-700 ring-1 ring-inset ring-brand-200",
        CareStatus.Cancelled or FeedbackStatus.Closed => "bg-slate-100 text-slate-600 ring-1 ring-inset ring-slate-200",
        FeedbackStatus.New or FeedbackTypes.Complaint => "bg-rose-50 text-rose-700 ring-1 ring-inset ring-rose-200",
        FeedbackTypes.Suggestion => "bg-sky-50 text-sky-700 ring-1 ring-inset ring-sky-200",
        _ => "bg-slate-100 text-slate-600 ring-1 ring-inset ring-slate-200",
    };
}
