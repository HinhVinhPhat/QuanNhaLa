using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

namespace QuanNhaLa.Controllers;

/// <summary>Khu vực dành cho khách hàng: tự đăng ký, đăng nhập, xem hồ sơ/ưu đãi và gửi phản hồi.</summary>
public class CustomerPortalController(AppDbContext db, LoginThrottle throttle, NotificationService notify) : Controller
{
    static readonly Regex PhoneNoise = new(@"[\s.\-()]", RegexOptions.Compiled);
    static readonly Regex PhoneFormat = new(@"^0\d{9,10}$", RegexOptions.Compiled);

    // ---- Đăng nhập ----

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.IsCustomer()) return RedirectToAction(nameof(Index));
        return View(new LoginVm { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var key = "khach:" + LoginThrottle.Key(vm.Username, HttpContext.Connection.RemoteIpAddress?.ToString());
        if (throttle.IsLocked(key, out var remaining))
        {
            ModelState.AddModelError("", $"Sai quá {LoginThrottle.MaxFailures} lần. Vui lòng thử lại sau {Math.Ceiling(remaining.TotalMinutes)} phút.");
            vm.Password = "";
            return View(vm);
        }

        var username = NormalizePhone(vm.Username);
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Username == username);
        if (customer is null || !customer.IsActive || string.IsNullOrEmpty(customer.PasswordHash) ||
            !PasswordHelper.Verify(vm.Password, customer.PasswordHash))
        {
            var left = throttle.Fail(key);
            ModelState.AddModelError("", left == 0
                ? $"Sai số điện thoại hoặc mật khẩu. Tài khoản tạm khóa {LoginThrottle.LockTime.TotalMinutes:0} phút."
                : $"Sai số điện thoại hoặc mật khẩu. Còn {left} lần thử.");
            vm.Password = "";
            return View(vm);
        }

        throttle.Reset(key);
        await SignInAsync(customer, vm.RememberMe);
        TempData["Ok"] = $"Chào mừng {customer.FullName} quay lại!";

        if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl))
            return LocalRedirect(vm.ReturnUrl);
        return RedirectToAction(nameof(Index));
    }

    // ---- Đăng ký ----

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register()
    {
        if (User.IsCustomer()) return RedirectToAction(nameof(Index));
        return View(new CustomerRegisterVm());
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> Register(CustomerRegisterVm vm)
    {
        if (User.IsCustomer()) return RedirectToAction(nameof(Index));

        var phone = NormalizePhone(vm.Phone);
        var email = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim();
        if (!PhoneFormat.IsMatch(phone))
            ModelState.AddModelError(nameof(vm.Phone), "Số điện thoại phải bắt đầu bằng 0 và có 10-11 chữ số");
        if (!ModelState.IsValid) return View(vm);

        var now = DateTime.Now;
        var existing = await db.Customers.FirstOrDefaultAsync(c => c.Phone == phone);
        Customer customer;
        if (existing is not null)
        {
            if (!existing.IsActive)
            {
                ModelState.AddModelError("", "Hồ sơ này đang tạm ngừng. Vui lòng liên hệ quán để được hỗ trợ.");
                return View(vm);
            }
            if (existing.HasAccount)
            {
                ModelState.AddModelError(nameof(vm.Phone), "Số điện thoại này đã có tài khoản. Hãy đăng nhập.");
                return View(vm);
            }
            // Hồ sơ đã có do quán tạo: chỉ liên kết khi email trùng với email đã lưu để tránh chiếm hồ sơ.
            if (string.IsNullOrWhiteSpace(existing.Email))
            {
                ModelState.AddModelError(nameof(vm.Phone),
                    "Số điện thoại này đã có hồ sơ tại quán nhưng chưa có email xác minh. Vui lòng liên hệ quán để được hỗ trợ.");
                return View(vm);
            }
            if (!string.Equals(existing.Email.Trim(), email, StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(vm.Email),
                    "Số điện thoại này đã có hồ sơ tại quán với email khác. Nhập đúng email đã đăng ký hoặc liên hệ quán.");
                return View(vm);
            }

            customer = existing;
            customer.Username = phone;
            customer.PasswordHash = PasswordHelper.Hash(vm.Password);
            customer.AccountCreatedAt = now;
            if (string.IsNullOrWhiteSpace(customer.Email) && email is not null)
                customer.Email = email;
        }
        else
        {
            customer = new Customer
            {
                FullName = vm.FullName.Trim(),
                Phone = phone,
                Email = email,
                Source = "Online",
                Username = phone,
                PasswordHash = PasswordHelper.Hash(vm.Password),
                AccountCreatedAt = now,
                CreatedAt = now,
            };
            db.Customers.Add(customer);
        }

        await db.SaveChangesAsync();
        Audit.Log(db, null, existing is null ? "Khách đăng ký tài khoản" : "Khách liên kết tài khoản",
            "Customer", customer.Id, phone);
        await db.SaveChangesAsync();

        await SignInAsync(customer, false);
        TempData["Ok"] = $"Tạo tài khoản thành công. Chào mừng {customer.FullName}!";
        return RedirectToAction(nameof(Index));
    }

    // ---- Hồ sơ khách hàng ----

    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == User.GetCustomerId());
        if (customer is null) return await SignOutAndGoLogin();

        var visits = await db.Visits.AsNoTracking()
            .Where(v => v.CustomerId == customer.Id)
            .OrderByDescending(v => v.VisitDate)
            .ToListAsync();

        var points = await db.LoyaltyTransactions
            .Where(t => t.CustomerId == customer.Id)
            .SumAsync(t => (int?)t.Points) ?? 0;

        var vouchers = await db.Vouchers.AsNoTracking()
            .Where(v => v.CustomerId == customer.Id)
            .OrderBy(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= DateTime.Today ? 0 : 1)
            .ThenBy(v => v.ExpiresAt)
            .Take(20)
            .ToListAsync();

        var feedbacks = await db.Feedbacks.AsNoTracking()
            .Where(f => f.CustomerId == customer.Id)
            .OrderByDescending(f => f.CreatedAt)
            .Take(10)
            .ToListAsync();

        return View(new CustomerPortalVm
        {
            Customer = customer,
            Points = points,
            VisitCount = visits.Count,
            TotalSpent = visits.Sum(v => v.Amount),
            Visits = visits.Take(10).ToList(),
            Vouchers = vouchers,
            Feedbacks = feedbacks,
        });
    }

    // ---- Gửi phản hồi ----

    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public async Task<IActionResult> Feedback()
    {
        await LoadCatalog();
        return View(new CustomerFeedbackVm());
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> Feedback(CustomerFeedbackVm vm)
    {
        if (!Labels.FeedbackType.ContainsKey(vm.Type))
            ModelState.AddModelError(nameof(vm.Type), "Loại phản hồi không hợp lệ");
        if (vm.DishId is int dishId && !await db.Dishes.AnyAsync(d => d.Id == dishId && d.IsActive))
            ModelState.AddModelError(nameof(vm.DishId), "Món không hợp lệ");
        if (vm.CategoryId is int catId && !await db.IssueCategories.AnyAsync(c => c.Id == catId && c.IsActive))
            ModelState.AddModelError(nameof(vm.CategoryId), "Nhóm vấn đề không hợp lệ");

        if (!ModelState.IsValid)
        {
            await LoadCatalog();
            return View(vm);
        }

        var now = DateTime.Now;
        var customerId = User.GetCustomerId();
        var fb = new Feedback
        {
            CustomerId = customerId,
            Type = vm.Type,
            Channel = "Portal",
            Content = vm.Content.Trim(),
            Rating = vm.Rating,
            DishId = vm.DishId,
            CategoryId = vm.CategoryId,
            Status = FeedbackStatus.New,
            CreatedAt = now,
            DueDate = vm.Type == FeedbackTypes.Complaint ? now.AddHours(24) : now.AddDays(3),
        };
        fb.Logs.Add(new FeedbackLog { Action = "Khách gửi từ ứng dụng", CreatedAt = now });
        db.Feedbacks.Add(fb);
        await db.SaveChangesAsync();

        Audit.Log(db, null, "Khách gửi phản hồi", "Feedback", fb.Id, Labels.FeedbackTypeName(fb.Type));
        await db.SaveChangesAsync();

        await notify.NotifyManagersAsync(
            "Phản hồi mới từ khách",
            $"{Labels.FeedbackTypeName(fb.Type)} · hạn xử lý {fb.DueDate:dd/MM HH:mm}. {(fb.Content.Length > 120 ? fb.Content[..120] + "." : fb.Content)}",
            $"/Feedbacks/Details/{fb.Id}",
            NotificationKinds.Feedback,
            $"fb-new-{fb.Id}");

        TempData["Ok"] = "Đã gửi phản hồi tới quán. Cảm ơn bạn!";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignOutAsync(AccountClaims.TwoFactorScheme);
        return RedirectToAction(nameof(Login));
    }

    // ---- hỗ trợ ----

    async Task LoadCatalog()
    {
        ViewBag.Dishes = await db.Dishes.AsNoTracking()
            .Where(d => d.IsActive).OrderBy(d => d.Name)
            .Select(d => new SelectListItem(d.Name, d.Id.ToString()))
            .ToListAsync();
        ViewBag.Categories = await db.IssueCategories.AsNoTracking()
            .Where(c => c.IsActive).OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString()))
            .ToListAsync();
    }

    async Task SignInAsync(Customer customer, bool persistent)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, customer.Id.ToString()),
            new(ClaimTypes.Name, customer.FullName),
            new(ClaimTypes.Role, Roles.Customer),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties { IsPersistent = persistent });
    }

    async Task<IActionResult> SignOutAndGoLogin()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    static string NormalizePhone(string? value) =>
        PhoneNoise.Replace((value ?? "").Trim(), "");
}
