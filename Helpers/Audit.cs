using QuanNhaLa.Data;
using QuanNhaLa.Models;

namespace QuanNhaLa.Helpers;

/// <summary>
/// Ghi nhật ký thay đổi dữ liệu. Chỉ thêm dòng, không bao giờ sửa hay xóa.
/// Dùng chung transaction với thao tác nghiệp vụ: gọi trước SaveChanges.
/// </summary>
public static class Audit
{
    public static void Log(AppDbContext db, int? employeeId, string action, string entity, int entityId, string? note = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            EmployeeId = employeeId,
            Action = action,
            Entity = entity,
            EntityId = entityId,
            Note = note,
            CreatedAt = DateTime.Now,
        });
    }

    /// <summary>Tạo chuỗi "nhãn: trước → sau" cho các trường thực sự đổi; null nếu không đổi gì.</summary>
    public static string? Diff(params (string Label, object? Before, object? After)[] fields)
    {
        var parts = fields
            .Select(f => (f.Label, Before: Format(f.Before), After: Format(f.After)))
            .Where(f => f.Before != f.After)
            .Select(f => $"{f.Label}: {f.Before} → {f.After}")
            .ToList();
        return parts.Count == 0 ? null : string.Join("; ", parts);
    }

    static string Format(object? v) => v switch
    {
        null => "—",
        DateOnly d => d.ToString("dd/MM/yyyy"),
        DateTime d => d.ToString("dd/MM/yyyy HH:mm"),
        decimal m => m.ToString("0.##"),
        bool b => b ? "Có" : "Không",
        string s when string.IsNullOrWhiteSpace(s) => "—",
        _ => v.ToString() ?? "—",
    };
}
