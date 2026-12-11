using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

public class AccountController(AppDbContext db, LoginThrottle throttle) : Controller
{
    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var key = LoginThrottle.Key(vm.Username, HttpContext.Connection.RemoteIpAddress?.ToString());
        if (throttle.IsLocked(key, out var remaining))
        {
            ModelState.AddModelError("", $"Sai quá {LoginThrottle.MaxFailures} lần. Vui lòng thử lại sau {Math.Ceiling(remaining.TotalMinutes)} phút.");
            vm.Password = "";
            return View(vm);
        }

        var user = await db.Employees.FirstOrDefaultAsync(e => e.Username == vm.Username);
        if (user is null || !user.IsActive || !PasswordHelper.Verify(vm.Password, user.PasswordHash))
        {
            var left = throttle.Fail(key);
            ModelState.AddModelError("", left == 0
                ? $"Sai tên đăng nhập hoặc mật khẩu. Tài khoản tạm khóa {LoginThrottle.LockTime.TotalMinutes:0} phút."
                : $"Sai tên đăng nhập hoặc mật khẩu. Còn {left} lần thử.");
            vm.Password = "";
            return View(vm);
        }

        throttle.Reset(key);
        await SignInAsync(user, vm.RememberMe);

        if (user.MustChangePassword)
        {
            TempData["Ok"] = "Tài khoản này cần đổi mật khẩu trước khi sử dụng.";
            return RedirectToAction(nameof(ChangePassword), new { forced = 1 });
        }

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return LocalRedirect(vm.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public async Task<IActionResult> ChangePassword(bool forced = false)
    {
        ViewData["Forced"] = forced;
        var me = await db.Employees.FindAsync(User.GetEmployeeId());
        if (me is null) return RedirectToAction(nameof(Logout));
        if (!forced && me.MustChangePassword) ViewData["Forced"] = true;
        return View(new ChangePasswordVm());
    }

    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        var me = await db.Employees.FindAsync(User.GetEmployeeId());
        if (me is null) return RedirectToAction(nameof(Logout));

        if (!ModelState.IsValid)
        {
            ViewData["Forced"] = me.MustChangePassword;
            return View(vm);
        }

        if (!PasswordHelper.Verify(vm.Current, me.PasswordHash))
        {
            ModelState.AddModelError(nameof(vm.Current), "Mật khẩu hiện tại không đúng");
            ViewData["Forced"] = me.MustChangePassword;
            return View(vm);
        }

        if (PasswordHelper.Verify(vm.New, me.PasswordHash))
        {
            ModelState.AddModelError(nameof(vm.New), "Mật khẩu mới phải khác mật khẩu hiện tại");
            ViewData["Forced"] = me.MustChangePassword;
            return View(vm);
        }

        me.PasswordHash = PasswordHelper.Hash(vm.New);
        me.MustChangePassword = false;
        Audit.Log(db, me.Id, "Đổi mật khẩu", "Employee", me.Id, "Tự đổi mật khẩu");
        await db.SaveChangesAsync();

        // Cấp lại cookie để bỏ cờ bắt đổi mật khẩu.
        await SignInAsync(me, false);

        TempData["Ok"] = "Đã đổi mật khẩu";
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    async Task SignInAsync(Employee user, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
        };
        if (user.MustChangePassword)
            claims.Add(new Claim(AccountClaims.MustChangePassword, "1"));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties { IsPersistent = persistent });
    }
}
