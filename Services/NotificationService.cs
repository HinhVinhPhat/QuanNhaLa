using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Models;

namespace QuanNhaLa.Services;

/// <summary>
/// Tạo thông báo trong ứng dụng, chống trùng bằng DedupeKey và gửi email nếu nhân viên có email.
/// </summary>
public class NotificationService(AppDbContext db, IEmailSender email)
{
    public async Task<bool> NotifyAsync(int employeeId, string title, string message,
        string? url, string kind, string? dedupeKey = null, bool sendEmail = true)
    {
        if (dedupeKey is not null &&
            await db.Notifications.AnyAsync(n => n.EmployeeId == employeeId && n.DedupeKey == dedupeKey))
            return false;

        var n = new Notification
        {
            EmployeeId = employeeId,
            Title = title,
            Message = message,
            Url = url,
            Kind = kind,
            DedupeKey = dedupeKey,
        };
        db.Notifications.Add(n);
        await db.SaveChangesAsync();

        if (sendEmail)
        {
            var emp = await db.Employees.FindAsync(employeeId);
            if (!string.IsNullOrWhiteSpace(emp?.Email) &&
                await email.SendAsync(emp.Email, "[Quán Nhà Lá] " + title, message))
            {
                n.EmailedAt = DateTime.Now;
                await db.SaveChangesAsync();
            }
        }
        return true;
    }

    /// <summary>Gửi thông báo trong ứng dụng cho một tài khoản khách hàng (kèm email nếu có).</summary>
    public async Task<bool> NotifyCustomerAsync(int customerId, string title, string message,
        string? url, string kind, string? dedupeKey = null, bool sendEmail = true)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId);
        if (customer is null || !customer.HasAccount) return false;

        if (dedupeKey is not null &&
            await db.Notifications.AnyAsync(n => n.CustomerId == customerId && n.DedupeKey == dedupeKey))
            return false;

        var n = new Notification
        {
            CustomerId = customerId,
            Title = title,
            Message = message,
            Url = url,
            Kind = kind,
            DedupeKey = dedupeKey,
        };
        db.Notifications.Add(n);
        await db.SaveChangesAsync();

        if (sendEmail && !string.IsNullOrWhiteSpace(customer.Email) &&
            await email.SendAsync(customer.Email, "[Quán Nhà Lá] " + title, message))
        {
            n.EmailedAt = DateTime.Now;
            await db.SaveChangesAsync();
        }
        return true;
    }

    public async Task<int> NotifyManagersAsync(string title, string message, string? url,
        string kind, string dedupePrefix, bool sendEmail = true)
    {
        var managers = await db.Employees.Where(e => e.IsActive && e.Role == Roles.Manager)
            .Select(e => e.Id).ToListAsync();
        var sent = 0;
        foreach (var id in managers)
            if (await NotifyAsync(id, title, message, url, kind, $"{dedupePrefix}-m{id}", sendEmail))
                sent++;
        return sent;
    }

    /// <summary>Báo cho một nhân viên cụ thể; nếu chưa phân công thì báo cho toàn bộ quản lý.</summary>
    public async Task<int> NotifyEmployeeOrManagersAsync(int? employeeId, string title, string message,
        string? url, string kind, string dedupePrefix, bool sendEmail = true)
    {
        if (employeeId is int id && await db.Employees.AnyAsync(e => e.Id == id && e.IsActive))
            return await NotifyAsync(id, title, message, url, kind, $"{dedupePrefix}-e{id}", sendEmail) ? 1 : 0;
        return await NotifyManagersAsync(title, message, url, kind, dedupePrefix, sendEmail);
    }
}
