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

        // Quản lý bật 2 lớp: chưa cấp cookie đăng nhập chính, chỉ cấp cookie tạm 10 phút.
        if (user.TwoFactorEnabled)
        {
            var temp = new ClaimsPrincipal(new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(AccountClaims.PendingRemember, vm.RememberMe ? "1" : "0"),
                new Claim(AccountClaims.PendingReturnUrl, vm.ReturnUrl ?? ""),
            }, AccountClaims.TwoFactorScheme));

            await HttpContext.SignInAsync(AccountClaims.TwoFactorScheme, temp,
                new AuthenticationProperties { ExpiresUtc = DateTimeOffset.Now.AddMinutes(10) });
            return RedirectToAction(nameof(TwoFactor), new { returnUrl = vm.ReturnUrl });
        }

        await SignInAsync(user, vm.RememberMe);
        return RedirectAfterLogin(user, vm.ReturnUrl);
    }

    // ---- Xác thực hai lớp ----

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> TwoFactor(string? returnUrl = null)
    {
        var temp = await HttpContext.AuthenticateAsync(AccountClaims.TwoFactorScheme);
        if (!temp.Succeeded) return RedirectToAction(nameof(Login));

        var pendingReturn = temp.Principal?.FindFirstValue(AccountClaims.PendingReturnUrl);
        return View(new TwoFactorLoginVm
        {
            ReturnUrl = string.IsNullOrEmpty(returnUrl) ? pendingReturn : returnUrl,
        });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> TwoFactor(TwoFactorLoginVm vm)
    {
        var temp = await HttpContext.AuthenticateAsync(AccountClaims.TwoFactorScheme);
        if (!temp.Succeeded)
        {
            TempData["Err"] = "Phiên xác thực đã hết hạn, vui lòng đăng nhập lại.";
            return RedirectToAction(nameof(Login));
        }

        var idText = temp.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var user = int.TryParse(idText, out var id) ? await db.Employees.FindAsync(id) : null;
        if (user is null || !user.IsActive || !user.TwoFactorEnabled)
        {
            TempData["Err"] = "Tài khoản không hợp lệ, vui lòng đăng nhập lại.";
            return RedirectToAction(nameof(Login));
        }

        if (!ModelState.IsValid) return View(vm);

        var usedRecovery = false;
        if (TwoFactorAuth.VerifyCode(user.TwoFactorSecret, vm.Code))
        {
            // Mã ứng dụng hợp lệ.
        }
        else if (TwoFactorAuth.TryUseRecoveryCode(user.TwoFactorRecoveryCodes, vm.Code, out var remaining))
        {
            user.TwoFactorRecoveryCodes = remaining;
            usedRecovery = true;
        }
        else
        {
            ModelState.AddModelError(nameof(vm.Code), "Mã xác thực không đúng hoặc đã hết hiệu lực");
            return View(vm);
        }

        var remember = temp.Principal?.FindFirstValue(AccountClaims.PendingRemember) == "1";
        var pendingReturn = temp.Principal?.FindFirstValue(AccountClaims.PendingReturnUrl);
        var returnUrl = string.IsNullOrEmpty(vm.ReturnUrl) ? pendingReturn : vm.ReturnUrl;

        await HttpContext.SignOutAsync(AccountClaims.TwoFactorScheme);
        await SignInAsync(user, remember);

        if (usedRecovery)
        {
            Audit.Log(db, user.Id, "Dùng mã dự phòng 2 lớp", "Employee", user.Id,
                $"Còn {user.TwoFactorRecoveryCodes?.Split(';', StringSplitOptions.RemoveEmptyEntries).Length ?? 0} mã");
            await db.SaveChangesAsync();
            TempData["Ok"] = "Đã đăng nhập bằng mã dự phòng. Hãy tạo lại mã dự phòng mới khi có thể.";
        }

        return RedirectAfterLogin(user, returnUrl);
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpGet]
    public async Task<IActionResult> TwoFactorSetup()
    {
        var me = await db.Employees.FindAsync(User.GetEmployeeId());
        if (me is null) return RedirectToAction(nameof(Logout));

        if (!me.TwoFactorEnabled && string.IsNullOrEmpty(me.TwoFactorSecret))
        {
            me.TwoFactorSecret = TwoFactorAuth.NewSecret();
            await db.SaveChangesAsync();
        }

        if (!me.TwoFactorEnabled)
            ViewBag.Qr = TwoFactorAuth.QrDataUri(me.Username, me.TwoFactorSecret!);
        ViewBag.Secret = me.TwoFactorSecret is null ? null : TwoFactorAuth.FormatSecret(me.TwoFactorSecret);
        ViewBag.Enabled = me.TwoFactorEnabled;
        ViewBag.RemainingCodes = me.TwoFactorRecoveryCodes?
            .Split(';', StringSplitOptions.RemoveEmptyEntries).Length ?? 0;
        return View(new TwoFactorSetupVm());
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> EnableTwoFactor(TwoFactorSetupVm vm)
    {
        var me = await db.Employees.FindAsync(User.GetEmployeeId());
        if (me is null) return RedirectToAction(nameof(Logout));
        if (string.IsNullOrEmpty(me.TwoFactorSecret)) return RedirectToAction(nameof(TwoFactorSetup));

        if (!ModelState.IsValid || !TwoFactorAuth.VerifyCode(me.TwoFactorSecret, vm.Code))
        {
            ModelState.AddModelError(nameof(vm.Code), "Mã chưa đúng. Kiểm tra lại đồng hồ điện thoại và thử lại.");
            ViewBag.Qr = TwoFactorAuth.QrDataUri(me.Username, me.TwoFactorSecret);
            ViewBag.Secret = TwoFactorAuth.FormatSecret(me.TwoFactorSecret);
            ViewBag.Enabled = false;
            return View("TwoFactorSetup", vm);
        }

        var codes = TwoFactorAuth.NewRecoveryCodes();
        me.TwoFactorRecoveryCodes = TwoFactorAuth.HashRecoveryCodes(codes);
        me.TwoFactorEnabled = true;
        Audit.Log(db, me.Id, "Bật xác thực 2 lớp", "Employee", me.Id, me.Username);
        await db.SaveChangesAsync();

        TempData["RecoveryCodes"] = string.Join("\n", codes);
        TempData["Ok"] = "Đã bật xác thực hai lớp. Hãy lưu mã dự phòng ở nơi an toàn.";
        return RedirectToAction(nameof(TwoFactorSetup));
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> DisableTwoFactor(string? code)
    {
        var me = await db.Employees.FindAsync(User.GetEmployeeId());
        if (me is null) return RedirectToAction(nameof(Logout));

        var ok = TwoFactorAuth.VerifyCode(me.TwoFactorSecret, code);
        string? remaining = me.TwoFactorRecoveryCodes;
        if (!ok && TwoFactorAuth.TryUseRecoveryCode(me.TwoFactorRecoveryCodes, code ?? "", out var left))
        {
            ok = true;
            remaining = left;
        }

        if (!ok)
        {
            TempData["Err"] = "Mã xác thực không đúng, chưa tắt được xác thực hai lớp.";
            return RedirectToAction(nameof(TwoFactorSetup));
        }

        me.TwoFactorEnabled = false;
        me.TwoFactorSecret = null;
        me.TwoFactorRecoveryCodes = null;
        Audit.Log(db, me.Id, "Tắt xác thực 2 lớp", "Employee", me.Id, me.Username);
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã tắt xác thực hai lớp.";
        return RedirectToAction(nameof(TwoFactorSetup));
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> RegenerateRecoveryCodes(string? code)
    {
        var me = await db.Employees.FindAsync(User.GetEmployeeId());
        if (me is null) return RedirectToAction(nameof(Logout));
        if (!me.TwoFactorEnabled)
        {
            TempData["Err"] = "Cần bật xác thực hai lớp trước khi tạo mã dự phòng.";
            return RedirectToAction(nameof(TwoFactorSetup));
        }
        if (!TwoFactorAuth.VerifyCode(me.TwoFactorSecret, code))
        {
            TempData["Err"] = "Mã xác thực không đúng.";
            return RedirectToAction(nameof(TwoFactorSetup));
        }

        var codes = TwoFactorAuth.NewRecoveryCodes();
        me.TwoFactorRecoveryCodes = TwoFactorAuth.HashRecoveryCodes(codes);
        Audit.Log(db, me.Id, "Tạo lại mã dự phòng", "Employee", me.Id, me.Username);
        await db.SaveChangesAsync();
        TempData["RecoveryCodes"] = string.Join("\n", codes);
        TempData["Ok"] = "Đã tạo bộ mã dự phòng mới. Mã cũ không còn hiệu lực.";
        return RedirectToAction(nameof(TwoFactorSetup));
    }

    // ---- Phiên đăng nhập ----

    [HttpGet]
    public async Task<IActionResult> Sessions()
    {
        var me = User.GetEmployeeId();
        var isManager = User.IsManager();
        var currentKey = User.FindFirstValue(AccountClaims.SessionKey);

        IQueryable<LoginSession> query = db.LoginSessions.Include(s => s.Employee);
        if (!isManager) query = query.Where(s => s.EmployeeId == me);

        var items = await query
            .OrderBy(s => s.RevokedAt != null)
            .ThenByDescending(s => s.LastSeenAt)
            .Take(200)
            .ToListAsync();

        ViewBag.CurrentKey = currentKey;
        ViewBag.IsManager = isManager;
        ViewBag.MeId = me;
        return View(items);
    }

    [HttpPost]
    public async Task<IActionResult> RevokeSession(int id)
    {
        var session = await db.LoginSessions.Include(s => s.Employee).FirstOrDefaultAsync(s => s.Id == id);
        if (session is null) return NotFound();

        var me = User.GetEmployeeId();
        if (session.EmployeeId != me && !User.IsManager()) return Forbid();

        var currentKey = User.FindFirstValue(AccountClaims.SessionKey);
        if (session.Key == currentKey)
        {
            TempData["Err"] = "Đây là phiên đang dùng. Hãy dùng nút Đăng xuất nếu muốn kết thúc.";
            return RedirectToAction(nameof(Sessions));
        }

        if (session.RevokedAt is null)
        {
            session.RevokedAt = DateTime.Now;
            Audit.Log(db, me, "Thu hồi phiên đăng nhập", "Employee", session.EmployeeId,
                $"{session.Employee?.FullName} · {session.Ip ?? "?"} · {session.UserAgent}");
            await db.SaveChangesAsync();
            TempData["Ok"] = "Đã thu hồi phiên đăng nhập.";
        }
        return RedirectToAction(nameof(Sessions));
    }

    [HttpPost]
    public async Task<IActionResult> RevokeOtherSessions()
    {
        var me = User.GetEmployeeId();
        var currentKey = User.FindFirstValue(AccountClaims.SessionKey);
        var now = DateTime.Now;
        var count = await db.LoginSessions
            .Where(s => s.EmployeeId == me && s.RevokedAt == null && s.Key != currentKey)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now));

        if (count > 0)
        {
            Audit.Log(db, me, "Thu hồi phiên khác", "Employee", me, $"{count} phiên");
            await db.SaveChangesAsync();
        }
        TempData["Ok"] = count == 0 ? "Không có phiên nào khác đang mở." : $"Đã thu hồi {count} phiên khác.";
        return RedirectToAction(nameof(Sessions));
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        var key = User.FindFirstValue(AccountClaims.SessionKey);
        if (!string.IsNullOrEmpty(key))
        {
            var session = await db.LoginSessions.FirstOrDefaultAsync(s => s.Key == key);
            if (session is not null && session.RevokedAt is null)
            {
                session.RevokedAt = DateTime.Now;
                await db.SaveChangesAsync();
            }
        }

        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignOutAsync(AccountClaims.TwoFactorScheme);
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

        // Cấp lại cookie để bỏ cờ bắt đổi mật khẩu, giữ nguyên phiên hiện tại.
        await SignInAsync(me, false);

        TempData["Ok"] = "Đã đổi mật khẩu";
        return RedirectToAction("Index", "Home");
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    // ---- hỗ trợ ----

    IActionResult RedirectAfterLogin(Employee user, string? returnUrl)
    {
        if (user.MustChangePassword)
        {
            TempData["Ok"] = "Tài khoản này cần đổi mật khẩu trước khi sử dụng.";
            return RedirectToAction(nameof(ChangePassword), new { forced = 1 });
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "Home");
    }

    async Task SignInAsync(Employee user, bool persistent)
    {
        // Đổi mật khẩu / cấp lại cookie thì giữ phiên hiện tại; đăng nhập mới thì tạo phiên mới.
        var sessionKey = User.FindFirstValue(AccountClaims.SessionKey);
        LoginSession? session = null;
        if (!string.IsNullOrEmpty(sessionKey))
            session = await db.LoginSessions.FirstOrDefaultAsync(
                s => s.Key == sessionKey && s.EmployeeId == user.Id && s.RevokedAt == null);

        if (session is null)
        {
            sessionKey = Guid.NewGuid().ToString("N");
            session = new LoginSession
            {
                EmployeeId = user.Id,
                Key = sessionKey,
                Ip = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = Trim(HttpContext.Request.Headers.UserAgent.ToString(), 300),
            };
            db.LoginSessions.Add(session);
        }
        else
        {
            session.LastSeenAt = DateTime.Now;
        }
        await db.SaveChangesAsync();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
            new(AccountClaims.SessionKey, sessionKey!),
        };
        if (user.MustChangePassword)
            claims.Add(new Claim(AccountClaims.MustChangePassword, "1"));

        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties { IsPersistent = persistent });
    }

    static string? Trim(string? value, int max) =>
        string.IsNullOrWhiteSpace(value) ? null
        : value.Length <= max ? value : value[..max];
}
