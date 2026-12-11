using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

/// <summary>Quản lý thêm/sửa/ẩn danh mục: món ăn, nhóm vấn đề, hướng giải quyết khiếu nại.</summary>
[Authorize(Roles = Roles.Manager)]
public class CatalogController(AppDbContext db) : Controller
{
    const string Dish = "dish";
    const string Category = "category";
    const string Resolution = "resolution";

    static string Normalize(string? kind) => kind is Category or Resolution ? kind : Dish;

    static string EntityOf(string kind) => kind switch
    {
        Category => "IssueCategory",
        Resolution => "ResolutionOption",
        _ => "Dish",
    };

    public async Task<IActionResult> Index(string kind = Dish)
    {
        kind = Normalize(kind);

        List<CatalogItem> items = kind switch
        {
            Category => await db.IssueCategories.OrderByDescending(c => c.IsActive).ThenBy(c => c.Name)
                .Select(c => new CatalogItem
                {
                    Id = c.Id, Name = c.Name, IsActive = c.IsActive,
                    Used = db.Feedbacks.Count(f => f.CategoryId == c.Id),
                }).ToListAsync(),
            Resolution => await db.ResolutionOptions.OrderByDescending(r => r.IsActive).ThenBy(r => r.Name)
                .Select(r => new CatalogItem
                {
                    Id = r.Id, Name = r.Name, IsActive = r.IsActive,
                    Used = db.Feedbacks.Count(f => f.ResolutionOptionId == r.Id),
                }).ToListAsync(),
            _ => await db.Dishes.OrderByDescending(d => d.IsActive).ThenBy(d => d.Name)
                .Select(d => new CatalogItem
                {
                    Id = d.Id, Name = d.Name, IsActive = d.IsActive,
                    Used = db.Feedbacks.Count(f => f.DishId == d.Id),
                }).ToListAsync(),
        };

        return View(new CatalogVm { Kind = kind, Items = items });
    }

    [HttpPost]
    public async Task<IActionResult> Add(string kind, string? name)
    {
        kind = Normalize(kind);
        var error = await ValidateName(kind, name, 0);
        if (error is not null) return Fail(kind, error);

        name = name!.Trim();
        switch (kind)
        {
            case Category: db.IssueCategories.Add(new IssueCategory { Name = name }); break;
            case Resolution: db.ResolutionOptions.Add(new ResolutionOption { Name = name }); break;
            default: db.Dishes.Add(new Dish { Name = name }); break;
        }
        Audit.Log(db, User.GetEmployeeId(), "Thêm danh mục", EntityOf(kind), 0, name);
        await db.SaveChangesAsync();

        TempData["Ok"] = "Đã thêm: " + name;
        return RedirectToAction(nameof(Index), new { kind });
    }

    [HttpPost]
    public async Task<IActionResult> Rename(string kind, int id, string? name)
    {
        kind = Normalize(kind);
        var error = await ValidateName(kind, name, id);
        if (error is not null) return Fail(kind, error);

        name = name!.Trim();
        switch (kind)
        {
            case Category:
                var c = await db.IssueCategories.FindAsync(id);
                if (c is null) return NotFound();
                Audit.Log(db, User.GetEmployeeId(), "Đổi tên danh mục", EntityOf(kind), id, $"{c.Name} → {name}");
                c.Name = name;
                break;
            case Resolution:
                var r = await db.ResolutionOptions.FindAsync(id);
                if (r is null) return NotFound();
                Audit.Log(db, User.GetEmployeeId(), "Đổi tên danh mục", EntityOf(kind), id, $"{r.Name} → {name}");
                r.Name = name;
                break;
            default:
                var d = await db.Dishes.FindAsync(id);
                if (d is null) return NotFound();
                Audit.Log(db, User.GetEmployeeId(), "Đổi tên danh mục", EntityOf(kind), id, $"{d.Name} → {name}");
                d.Name = name;
                break;
        }
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã đổi tên thành: " + name;
        return RedirectToAction(nameof(Index), new { kind });
    }

    /// <summary>Ẩn/hiện. Không xóa để các phản hồi cũ vẫn giữ nguyên thông tin.</summary>
    [HttpPost]
    public async Task<IActionResult> Toggle(string kind, int id)
    {
        kind = Normalize(kind);
        switch (kind)
        {
            case Category:
                var c = await db.IssueCategories.FindAsync(id);
                if (c is null) return NotFound();
                c.IsActive = !c.IsActive;
                Audit.Log(db, User.GetEmployeeId(), c.IsActive ? "Hiện danh mục" : "Ẩn danh mục", EntityOf(kind), id, c.Name);
                break;
            case Resolution:
                var r = await db.ResolutionOptions.FindAsync(id);
                if (r is null) return NotFound();
                r.IsActive = !r.IsActive;
                Audit.Log(db, User.GetEmployeeId(), r.IsActive ? "Hiện danh mục" : "Ẩn danh mục", EntityOf(kind), id, r.Name);
                break;
            default:
                var d = await db.Dishes.FindAsync(id);
                if (d is null) return NotFound();
                d.IsActive = !d.IsActive;
                Audit.Log(db, User.GetEmployeeId(), d.IsActive ? "Hiện danh mục" : "Ẩn danh mục", EntityOf(kind), id, d.Name);
                break;
        }
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã cập nhật trạng thái hiển thị";
        return RedirectToAction(nameof(Index), new { kind });
    }

    async Task<string?> ValidateName(string kind, string? name, int excludeId)
    {
        name = name?.Trim();
        if (string.IsNullOrEmpty(name)) return "Vui lòng nhập tên";
        if (name.Length > 100) return "Tên tối đa 100 ký tự";

        var exists = kind switch
        {
            Category => await db.IssueCategories.AnyAsync(c => c.Name == name && c.Id != excludeId),
            Resolution => await db.ResolutionOptions.AnyAsync(r => r.Name == name && r.Id != excludeId),
            _ => await db.Dishes.AnyAsync(d => d.Name == name && d.Id != excludeId),
        };
        return exists ? "Tên này đã có trong danh sách" : null;
    }

    IActionResult Fail(string kind, string message)
    {
        TempData["Err"] = message;
        return RedirectToAction(nameof(Index), new { kind });
    }
}
