using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

/// <summary>Nhật ký thay đổi dữ liệu, chỉ quản lý xem.</summary>
[Authorize(Roles = Roles.Manager)]
public class AuditController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index(string? q, string entity = "all")
    {
        IQueryable<AuditLog> query = db.AuditLogs.Include(a => a.Employee);

        if (entity != "all")
            query = query.Where(a => a.Entity == entity);
        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(a => a.Action.Contains(q) ||
                                     (a.Note != null && a.Note.Contains(q)) ||
                                     (a.Employee != null && a.Employee.FullName.Contains(q)));
        }

        ViewBag.Entities = await db.AuditLogs.Select(a => a.Entity).Distinct().OrderBy(e => e).ToListAsync();
        ViewBag.Q = q;
        ViewBag.Entity = entity;
        return View(await query.OrderByDescending(a => a.CreatedAt).Take(200).ToListAsync());
    }
}
