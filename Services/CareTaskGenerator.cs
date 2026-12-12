using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Services;

/// <summary>
/// Tự sinh công việc chăm sóc:
///  - Sinh nhật trong 7 ngày tới.
///  - Khách đã từng ghé nhưng quá 45 ngày chưa quay lại.
/// Chạy lại nhiều lần vẫn an toàn (không sinh trùng).
/// </summary>
public class CareTaskGenerator(AppDbContext db)
{
    public const int BirthdayLookAheadDays = 7;
    public const int LapsedAfterDays = 45;
    public const int FollowUpCooldownDays = 30;

    public async Task<int> GenerateAsync(CancellationToken ct = default)
    {
        var today = DateTime.Today;
        var created = 0;

        var customers = await db.Customers
            .Where(c => c.IsActive)
            .Select(c => new
            {
                c.Id, c.FullName, c.BirthDate, c.AssignedToId,
                LastVisit = c.Visits.Max(v => (DateTime?)v.VisitDate),
            })
            .ToListAsync(ct);

        // Sinh nhật
        var existingBirthdays = (await db.CareTasks
                .Where(t => t.Type == CareTypes.Birthday && t.DueDate >= today)
                .Select(t => new { t.CustomerId, t.DueDate })
                .ToListAsync(ct))
            .Select(t => (t.CustomerId, t.DueDate.Date))
            .ToHashSet();

        var birthdayVoucherCustomers = (await db.Vouchers
                .Where(v => v.Source == VoucherSources.Birthday && v.IssuedAt.Year == today.Year)
                .Select(v => v.CustomerId)
                .ToListAsync(ct))
            .ToHashSet();

        foreach (var c in customers.Where(c => c.BirthDate.HasValue))
        {
            var next = BirthdayHelper.Next(c.BirthDate!.Value, today);
            if ((next - today).Days > BirthdayLookAheadDays) continue;

            // Tặng kèm voucher sinh nhật, mỗi khách mỗi năm một lần (kể cả khi việc đã có từ trước).
            if (!birthdayVoucherCustomers.Contains(c.Id))
            {
                db.Vouchers.Add(Loyalty.BirthdayVoucher(c.Id, next));
                birthdayVoucherCustomers.Add(c.Id);
            }

            if (existingBirthdays.Contains((c.Id, next))) continue;

            db.CareTasks.Add(new CareTask
            {
                CustomerId = c.Id,
                Type = CareTypes.Birthday,
                Content = $"Gửi lời chúc mừng sinh nhật {c.FullName} ({next:dd/MM}), kèm ưu đãi sinh nhật",
                DueDate = next,
                AssignedToId = c.AssignedToId,
                IsAuto = true,
            });
            created++;
        }

        // Khách lâu không quay lại
        var cooldownStart = today.AddDays(-FollowUpCooldownDays);
        var blocked = (await db.CareTasks
                .Where(t => t.Type == CareTypes.FollowUp &&
                            (t.Status == CareStatus.Pending || t.CreatedAt >= cooldownStart))
                .Select(t => t.CustomerId)
                .ToListAsync(ct))
            .ToHashSet();

        foreach (var c in customers.Where(c => c.LastVisit.HasValue &&
                                               c.LastVisit.Value < today.AddDays(-LapsedAfterDays) &&
                                               !blocked.Contains(c.Id)))
        {
            var days = (today - c.LastVisit!.Value.Date).Days;
            db.CareTasks.Add(new CareTask
            {
                CustomerId = c.Id,
                Type = CareTypes.FollowUp,
                Content = $"{c.FullName} đã {days} ngày chưa quay lại quán. Gọi hoặc nhắn hỏi thăm, mời ghé lại",
                DueDate = today,
                AssignedToId = c.AssignedToId,
                IsAuto = true,
            });
            created++;
        }

        await db.SaveChangesAsync(ct);
        return created;
    }
}
