using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

/// <summary>Khôi phục khách hàng đã ngừng chăm sóc và tài khoản nhân viên đã khóa.</summary>
[Authorize(Roles = Roles.Manager)]
public class RecycleController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        return View(new RecycleVm
        {
            Customers = await db.Customers.Where(c => !c.IsActive)
                .OrderByDescending(c => c.CreatedAt).ToListAsync(),
            Employees = await db.Employees.Where(e => !e.IsActive)
                .OrderBy(e => e.FullName).ToListAsync(),
        });
    }

    [HttpPost]
    public async Task<IActionResult> RestoreCustomer(int id)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        if (!c.IsActive)
        {
            c.IsActive = true;
            Audit.Log(db, User.GetEmployeeId(), "Khôi phục khách", "Customer", c.Id, $"{c.FullName} · {c.Phone}");
            await db.SaveChangesAsync();
        }
        TempData["Ok"] = $"Đã khôi phục khách {c.FullName}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> RestoreEmployee(int id)
    {
        var e = await db.Employees.FindAsync(id);
        if (e is null) return NotFound();
        if (!e.IsActive)
        {
            e.IsActive = true;
            Audit.Log(db, User.GetEmployeeId(), "Khôi phục tài khoản", "Employee", e.Id, e.Username);
            await db.SaveChangesAsync();
        }
        TempData["Ok"] = $"Đã mở khóa tài khoản {e.Username}";
        return RedirectToAction(nameof(Index));
    }
}
