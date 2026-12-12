using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Models;

namespace QuanNhaLa.ViewComponents;

public class NotificationBellViewComponent(AppDbContext db) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var idText = UserClaimsPrincipal?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (UserClaimsPrincipal?.Identity?.IsAuthenticated != true || !int.TryParse(idText, out var employeeId))
            return Content("");

        var unread = await db.Notifications.CountAsync(n => n.EmployeeId == employeeId && n.ReadAt == null);
        var items = await db.Notifications.Where(n => n.EmployeeId == employeeId)
            .OrderByDescending(n => n.CreatedAt).Take(6).ToListAsync();
        return View(new NotificationBellVm { Unread = unread, Items = items });
    }
}
