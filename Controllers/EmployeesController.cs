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

        var employee = new Employee
        {
            Username = f.Username, FullName = f.FullName.Trim(), Role = f.Role,
            Email = string.IsNullOrWhiteSpace(f.Email) ? null : f.Email.Trim(),
            PasswordHash = PasswordHelper.Hash(f.Password),
            MustChangePassword = true,
        };
        db.Employees.Add(employee);
        Audit.Log(db, User.GetEmployeeId(), "Thêm nhân viên", "Employee", 0, $"{employee.FullName} ({employee.Username}) · {Labels.RoleName(employee.Role)}");
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã thêm nhân viên. Nhân viên sẽ phải đổi mật khẩu ở lần đăng nhập đầu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var e = await db.Employees.FindAsync(id);
        if (e is null) return NotFound();
        return View(new EmployeeEditForm { Username = e.Username, FullName = e.FullName, Role = e.Role, Email = e.Email });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, EmployeeEditForm f)
    {
        var e = await db.Employees.FindAsync(id);
        if (e is null) return NotFound();

        if (!Labels.Role.ContainsKey(f.Role))
            ModelState.AddModelError(nameof(f.Role), "Vai trò không hợp lệ");
        if (await db.Employees.AnyAsync(x => x.Username == f.Username && x.Id != id))
            ModelState.AddModelError(nameof(f.Username), "Tên đăng nhập đã tồn tại");

        // Tự hạ quyền mình sẽ mất luôn quyền quản lý, dễ khóa cứng hệ thống.
        if (id == User.GetEmployeeId() && f.Role != Roles.Manager)
            ModelState.AddModelError(nameof(f.Role), "Không thể tự đổi vai trò của chính mình");
        // Luôn phải còn ít nhất một quản lý đang hoạt động.
        if (e.Role == Roles.Manager && f.Role != Roles.Manager &&
            !await db.Employees.AnyAsync(x => x.Id != id && x.IsActive && x.Role == Roles.Manager))
            ModelState.AddModelError(nameof(f.Role), "Phải còn ít nhất một quản lý đang hoạt động");

        if (!ModelState.IsValid) return View(f);

        var diff = Audit.Diff(
            ("Tên đăng nhập", e.Username, f.Username),
            ("Họ tên", e.FullName, f.FullName.Trim()),
            ("Vai trò", Labels.RoleName(e.Role), Labels.RoleName(f.Role)),
            ("Email", e.Email, string.IsNullOrWhiteSpace(f.Email) ? null : f.Email.Trim()));

        e.Username = f.Username;
        e.FullName = f.FullName.Trim();
        e.Role = f.Role;
        e.Email = string.IsNullOrWhiteSpace(f.Email) ? null : f.Email.Trim();
        Audit.Log(db, User.GetEmployeeId(), "Sửa nhân viên", "Employee", e.Id, diff ?? "Không đổi gì");
        await db.SaveChangesAsync();

        TempData["Ok"] = "Đã cập nhật hồ sơ nhân viên";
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
        if (e.Role == Roles.Manager && e.IsActive &&
            !await db.Employees.AnyAsync(x => x.Id != id && x.IsActive && x.Role == Roles.Manager))
        {
            TempData["Err"] = "Phải còn ít nhất một quản lý đang hoạt động";
            return RedirectToAction(nameof(Index));
        }
        e.IsActive = !e.IsActive;
        Audit.Log(db, User.GetEmployeeId(), e.IsActive ? "Mở khóa tài khoản" : "Khóa tài khoản", "Employee", e.Id, e.Username);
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
        Audit.Log(db, User.GetEmployeeId(), "Đặt lại mật khẩu", "Employee", e.Id, e.Username);
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã đặt lại mật khẩu cho " + e.FullName + ". Nhân viên sẽ phải đổi mật khẩu khi đăng nhập.";
        return RedirectToAction(nameof(Index));
    }
}
