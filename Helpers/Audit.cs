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
}
