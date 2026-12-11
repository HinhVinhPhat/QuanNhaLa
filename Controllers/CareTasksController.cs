using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

namespace QuanNhaLa.Controllers;

public class CareTasksController(AppDbContext db, CareTaskGenerator generator) : Controller
{
    public async Task<IActionResult> Index(string tab = "due")
    {
        var today = DateTime.Today;
        var me = User.GetEmployeeId();
        var pending = db.CareTasks.Where(t => t.Status == CareStatus.Pending);

        var counts = new Dictionary<string, int>
        {
            ["due"] = await pending.CountAsync(t => t.DueDate <= today),
            ["upcoming"] = await pending.CountAsync(t => t.DueDate > today),
            ["mine"] = await pending.CountAsync(t => t.AssignedToId == me),
        };

        IQueryable<CareTask> q = db.CareTasks.Include(t => t.Customer).Include(t => t.AssignedTo);
        q = tab switch
        {
            "upcoming" => q.Where(t => t.Status == CareStatus.Pending && t.DueDate > today).OrderBy(t => t.DueDate),
            "mine" => q.Where(t => t.Status == CareStatus.Pending && t.AssignedToId == me).OrderBy(t => t.DueDate),
            "done" => q.Where(t => t.Status != CareStatus.Pending).OrderByDescending(t => t.CompletedAt).Take(100),
            _ => q.Where(t => t.Status == CareStatus.Pending && t.DueDate <= today).OrderBy(t => t.DueDate),
        };
        if (tab is not ("upcoming" or "mine" or "done")) tab = "due";

        return View(new CareListVm { Tab = tab, Items = await q.ToListAsync(), Counts = counts });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? customerId)
    {
        await LoadLookups();
        return View(new CareForm
        {
            CustomerId = customerId ?? 0,
            DueDate = DateTime.Today,
            AssignedToId = User.GetEmployeeId(),
        });
    }

    [HttpPost]
    public async Task<IActionResult> Create(CareForm f)
    {
        if (!Labels.CareType.ContainsKey(f.Type))
            ModelState.AddModelError(nameof(f.Type), "Loại chăm sóc không hợp lệ");
        if (f.CustomerId > 0 && !await db.Customers.AnyAsync(c => c.Id == f.CustomerId && c.IsActive))
            ModelState.AddModelError(nameof(f.CustomerId), "Khách hàng không tồn tại hoặc đã ngừng chăm sóc");
        if (f.DueDate is { } due && due.Date < DateTime.Today)
            ModelState.AddModelError(nameof(f.DueDate), "Ngày hẹn không được ở quá khứ");
        if (f.AssignedToId is int staffId && !await db.Employees.AnyAsync(e => e.Id == staffId && e.IsActive))
            ModelState.AddModelError(nameof(f.AssignedToId), "Nhân viên không hợp lệ");

        if (!ModelState.IsValid)
        {
            await LoadLookups();
            return View(f);
        }

        var task = new CareTask
        {
            CustomerId = f.CustomerId, Type = f.Type, Content = f.Content.Trim(),
            DueDate = f.DueDate!.Value.Date, AssignedToId = f.AssignedToId,
        };
        db.CareTasks.Add(task);
        await db.SaveChangesAsync();
        Audit.Log(db, User.GetEmployeeId(), "Thêm việc chăm sóc", "CareTask", task.Id,
            $"{Labels.CareTypeName(task.Type)} · khách #{task.CustomerId} · hạn {task.DueDate:dd/MM/yyyy}");
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã thêm việc chăm sóc";
        return RedirectToAction(nameof(Index), new { tab = "upcoming" });
    }

    [HttpPost]
    public Task<IActionResult> Complete(int id, string? result, string tab = "due") =>
        Close(id, result, tab, CareStatus.Done, "Vui lòng ghi kết quả chăm sóc", "Đã hoàn thành việc chăm sóc");

    [HttpPost]
    public Task<IActionResult> Cancel(int id, string? result, string tab = "due") =>
        Close(id, result, tab, CareStatus.Cancelled, "Vui lòng ghi lý do hủy", "Đã hủy việc chăm sóc");

    /// <summary>Quản lý bấm để sinh việc tự động ngay (job nền cũng chạy mỗi 6 giờ).</summary>
    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> Generate()
    {
        var n = await generator.GenerateAsync();
        TempData["Ok"] = n > 0 ? $"Đã sinh {n} việc chăm sóc mới" : "Không có việc mới cần sinh";
        return RedirectToAction(nameof(Index));
    }

    async Task<IActionResult> Close(int id, string? result, string tab, string newStatus, string missingMsg, string okMsg)
    {
        var task = await db.CareTasks.FindAsync(id);
        if (task is null) return NotFound();

        // Nhân viên chỉ xử lý việc của mình hoặc việc chưa giao ai; quản lý xử lý được tất cả.
        if (!User.IsManager() && task.AssignedToId is int owner && owner != User.GetEmployeeId())
            return Forbid();

        result = result?.Trim();
        if (task.Status != CareStatus.Pending)
            TempData["Err"] = "Việc này đã được xử lý trước đó";
        else if (string.IsNullOrEmpty(result))
            TempData["Err"] = missingMsg;
        else if (result.Length > 500)
            TempData["Err"] = "Nội dung tối đa 500 ký tự";
        else
        {
            task.Status = newStatus;
            task.Result = result;
            task.CompletedAt = DateTime.Now;
            Audit.Log(db, User.GetEmployeeId(),
                newStatus == CareStatus.Done ? "Hoàn thành việc" : "Hủy việc",
                "CareTask", task.Id, result);
            await db.SaveChangesAsync();
            TempData["Ok"] = okMsg;
        }
        return RedirectToAction(nameof(Index), new { tab });
    }

    async Task LoadLookups()
    {
        ViewBag.Customers = await db.Customers.Where(c => c.IsActive).OrderBy(c => c.FullName)
            .Select(c => new SelectListItem(c.FullName + " - " + c.Phone, c.Id.ToString())).ToListAsync();
        ViewBag.Staff = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.FullName)
            .Select(e => new SelectListItem(e.FullName, e.Id.ToString())).ToListAsync();
    }
}
