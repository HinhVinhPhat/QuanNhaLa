using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Models;

namespace QuanNhaLa.Services;

/// <summary>
/// Quét dữ liệu đến hạn và tạo thông báo: phản hồi quá hạn, việc chăm sóc đến hạn,
/// sinh nhật sắp tới, voucher sắp hết hạn. Chạy định kỳ, chống trùng theo DedupeKey.
/// </summary>
public class NotificationGenerator(AppDbContext db, NotificationService notify)
{
    public const int VoucherWarnDays = 3;
    public const int BirthdayWarnDays = 3;

    public async Task<int> GenerateAsync(CancellationToken ct = default)
    {
        var today = DateTime.Today;
        var now = DateTime.Now;
        var day = today.ToString("yyyyMMdd");
        var count = 0;

        // 1. Phản hồi đang mở nhưng quá hạn xử lý.
        var overdue = await db.Feedbacks
            .Where(f => (f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing) && f.DueDate < now)
            .Select(f => new
            {
                f.Id, f.AssignedToId, f.DueDate,
                Customer = f.Customer != null ? f.Customer.FullName : "Ẩn danh",
            })
            .Take(200).ToListAsync(ct);
        foreach (var f in overdue)
        {
            count += await notify.NotifyEmployeeOrManagersAsync(
                f.AssignedToId,
                "Phản hồi quá hạn xử lý",
                $"Phản hồi #{f.Id} của {f.Customer} đã quá hạn từ {f.DueDate:dd/MM HH:mm}. Cần xử lý ngay.",
                $"/Feedbacks/Details/{f.Id}",
                NotificationKinds.Feedback,
                $"fb-overdue-{f.Id}-{day}");
        }

        // 2. Việc chăm sóc đến hạn hôm nay hoặc đã quá hạn.
        var dueTasks = await db.CareTasks
            .Where(t => t.Status == CareStatus.Pending && t.DueDate <= today)
            .Select(t => new
            {
                t.Id, t.AssignedToId, t.DueDate, t.Type, t.Content,
                Customer = t.Customer != null ? t.Customer.FullName : "Khách",
            })
            .Take(200).ToListAsync(ct);
        foreach (var t in dueTasks)
        {
            var overdueText = t.DueDate < today ? $"đã quá hạn từ {t.DueDate:dd/MM}" : "đến hạn hôm nay";
            var content = t.Content.Length > 160 ? t.Content[..160] + "…" : t.Content;
            count += await notify.NotifyEmployeeOrManagersAsync(
                t.AssignedToId,
                "Việc chăm sóc đến hạn",
                $"{t.Customer} · {content} ({overdueText}).",
                "/CareTasks",
                NotificationKinds.CareTask,
                $"care-due-{t.Id}-{day}");
        }

        // 3. Sinh nhật trong vài ngày tới.
        var withBirthday = await db.Customers
            .Where(c => c.IsActive && c.BirthDate != null)
            .Select(c => new { c.Id, c.FullName, c.BirthDate, c.AssignedToId })
            .ToListAsync(ct);
        foreach (var c in withBirthday)
        {
            var next = Helpers.BirthdayHelper.Next(c.BirthDate!.Value, today);
            if ((next - today).Days > BirthdayWarnDays) continue;
            count += await notify.NotifyEmployeeOrManagersAsync(
                c.AssignedToId,
                "Sinh nhật khách sắp tới",
                $"{c.FullName} sinh nhật ngày {next:dd/MM}. Nhớ gửi lời chúc và voucher sinh nhật.",
                $"/Customers/Details/{c.Id}",
                NotificationKinds.Birthday,
                $"birthday-{c.Id}-{today.Year}");
        }

        // 4. Voucher sắp hết hạn.
        var expiring = await db.Vouchers
            .Where(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= today &&
                        v.ExpiresAt <= today.AddDays(VoucherWarnDays))
            .Select(v => new
            {
                v.Id, v.Code, v.Title, v.ExpiresAt, v.CustomerId,
                CustomerName = v.Customer != null ? v.Customer.FullName : "Khách",
                v.Customer!.AssignedToId,
                HasAccount = v.Customer!.PasswordHash != null,
            })
            .Take(200).ToListAsync(ct);
        foreach (var v in expiring)
        {
            count += await notify.NotifyEmployeeOrManagersAsync(
                v.AssignedToId,
                "Voucher sắp hết hạn",
                $"Voucher {v.Code} ({v.Title}) của {v.CustomerName} hết hạn ngày {v.ExpiresAt:dd/MM/yyyy}.",
                $"/Customers/Details/{v.CustomerId}",
                NotificationKinds.Voucher,
                $"voucher-exp-{v.Id}-{today.Year}");

            if (v.HasAccount)
            {
                count += await notify.NotifyCustomerAsync(
                    v.CustomerId,
                    "Ưu đãi sắp hết hạn",
                    $"Voucher {v.Code} ({v.Title}) của bạn sẽ hết hạn vào {v.ExpiresAt:dd/MM/yyyy}. " +
                    "Hãy ghé quán sử dụng trước khi hết hạn nhé!",
                    "/CustomerPortal",
                    NotificationKinds.Voucher,
                    $"voucher-exp-c-{v.Id}-{today.Year}") ? 1 : 0;
            }
        }

        return count;
    }
}
