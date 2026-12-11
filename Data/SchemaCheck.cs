using Microsoft.EntityFrameworkCore;

namespace QuanNhaLa.Data;

/// <summary>
/// EnsureCreated() chỉ dựng CSDL khi chưa có, không nâng cấp CSDL của bản cũ.
/// Nếu máy đã từng chạy phiên bản trước, bảng có thể thiếu cột/bảng mới: kiểm tra và báo
/// lỗi rõ ràng thay vì để ứng dụng chết với lỗi SQL "Invalid object name" khó hiểu.
/// </summary>
public static class SchemaCheck
{
    static readonly string[] RequiredTables =
    [
        "Employees", "Customers", "Visits", "CareTasks", "Feedbacks", "FeedbackLogs",
        "Dishes", "IssueCategories", "ResolutionOptions",
    ];

    public static void EnsureUpToDate(AppDbContext db)
    {
        var existing = db.Database.SqlQueryRaw<string>("SELECT name FROM sys.tables").ToList();
        var missing = RequiredTables
            .Where(t => !existing.Contains(t, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (missing.Count == 0) return;

        throw new InvalidOperationException(
            $"CSDL \"{db.Database.GetDbConnection().Database}\" đang ở phiên bản cũ, thiếu bảng: {string.Join(", ", missing)}. " +
            "Ứng dụng tạo CSDL bằng EnsureCreated() nên không tự nâng cấp được. " +
            "Hãy xóa CSDL này (SSMS: chuột phải vào database → Delete) rồi chạy lại ứng dụng.");
    }
}
