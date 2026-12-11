using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

[Authorize(Roles = Roles.Manager)]
public class EmployeesController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index() =>
        View(await db.Employees.OrderByDescending(e => e.IsActive).ThenBy(e => e.FullName).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View(new EmployeeForm());

    [HttpPost]
    public async Task<IActionResult> Create(EmployeeForm f)
    {
        // Trim trước khi kiểm tra trùng để "abc " và "abc" không tạo được hai tài khoản.
        f.Username = f.Username.Trim();
        if (!Labels.Role.ContainsKey(f.Role))
            ModelState.AddModelError(nameof(f.Role), "Vai trò không hợp lệ");
        if (await db.Employees.AnyAsync(e => e.Username == f.Username))
            ModelState.AddModelError(nameof(f.Username), "Tên đăng nhập đã tồn tại");
        if (!ModelState.IsValid) return View(f);

        db.Employees.Add(new Employee
        {
            Username = f.Username, FullName = f.FullName.Trim(), Role = f.Role,
            PasswordHash = PasswordHelper.Hash(f.Password),
            MustChangePassword = true,
        });
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã thêm nhân viên. Nhân viên sẽ phải đổi mật khẩu ở lần đăng nhập đầu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Toggle(int id)
    {
        if (id == User.GetEmployeeId())
        {
            TempData["Err"] = "Không thể tự khóa tài khoản của chính mình";
            return RedirectToAction(nameof(Index));
        }

        var e = await db.Employees.FindAsync(id);
        if (e is null) return NotFound();
        e.IsActive = !e.IsActive;
        await db.SaveChangesAsync();
        TempData["Ok"] = e.IsActive ? "Đã mở khóa tài khoản" : "Đã khóa tài khoản";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> ResetPassword(int id, string? newPassword)
    {
        var e = await db.Employees.FindAsync(id);
        if (e is null) return NotFound();

        if (string.IsNullOrEmpty(newPassword) || newPassword.Length < 6)
        {
            TempData["Err"] = "Mật khẩu mới tối thiểu 6 ký tự";
            return RedirectToAction(nameof(Index));
        }

        e.PasswordHash = PasswordHelper.Hash(newPassword);
        e.MustChangePassword = true;
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã đặt lại mật khẩu cho " + e.FullName + ". Nhân viên sẽ phải đổi mật khẩu khi đăng nhập.";
        return RedirectToAction(nameof(Index));
    }
}
