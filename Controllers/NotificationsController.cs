using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

public class NotificationsController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(bool unread = false)
    {
        var me = User.GetEmployeeId();
        var query = db.Notifications.Where(n => n.EmployeeId == me);
        if (unread) query = query.Where(n => n.ReadAt == null);
        ViewData["UnreadOnly"] = unread;
        ViewData["UnreadCount"] = await db.Notifications.CountAsync(n => n.EmployeeId == me && n.ReadAt == null);
        return View(await query.OrderByDescending(n => n.CreatedAt).Take(200).ToListAsync());
    }

    /// <summary>Mở thông báo: đánh dấu đã đọc rồi chuyển tới đúng trang liên quan.</summary>
    [HttpGet]
    public async Task<IActionResult> Go(int id)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == id && x.EmployeeId == User.GetEmployeeId());
        if (n is null) return NotFound();

        if (n.ReadAt is null)
        {
            n.ReadAt = DateTime.Now;
            await db.SaveChangesAsync();
        }

        if (!string.IsNullOrWhiteSpace(n.Url) && Url.IsLocalUrl(n.Url))
            return LocalRedirect(n.Url);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead()
    {
        var me = User.GetEmployeeId();
        var now = DateTime.Now;
        await db.Notifications.Where(n => n.EmployeeId == me && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now));
        TempData["Ok"] = "Đã đánh dấu tất cả thông báo là đã đọc";
        return RedirectToAction(nameof(Index));
    }
}
