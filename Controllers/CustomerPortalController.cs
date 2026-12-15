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
public class CustomerPortalController(
    AppDbContext db,
    LoginThrottle throttle,
    NotificationService notify,
    IEmailSender email,
    IWebHostEnvironment env) : Controller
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
        var passwordOk = customer is not null && !string.IsNullOrEmpty(customer.PasswordHash) &&
                         PasswordHelper.Verify(vm.Password, customer.PasswordHash);
        if (customer is null || !customer.IsActive || !passwordOk)
        {
            var left = throttle.Fail(key);
            ModelState.AddModelError("", left == 0
                ? $"Sai số điện thoại hoặc mật khẩu. Tài khoản tạm khóa {LoginThrottle.LockTime.TotalMinutes:0} phút."
                : $"Sai số điện thoại hoặc mật khẩu. Còn {left} lần thử.");
            vm.Password = "";
            return View(vm);
        }

        if (customer.AccountLocked)
        {
            ModelState.AddModelError("", "Tài khoản của bạn đang tạm khóa. Vui lòng liên hệ quán để được mở lại.");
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
        if (email is not null)
        {
            var emailTaken = await db.Customers.AnyAsync(c =>
                c.Id != (existing == null ? 0 : existing.Id) &&
                c.Email != null && c.Email.ToLower() == email.ToLower());
            if (emailTaken)
            {
                ModelState.AddModelError(nameof(vm.Email), "Email này đã được dùng cho một tài khoản khác.");
                return View(vm);
            }
        }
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
        await SendEmailVerificationAsync(customer);
        TempData["Ok"] = $"Tạo tài khoản thành công. Chào mừng {customer.FullName}!";
        return RedirectToAction(nameof(Index));
    }

    // ---- Quên / đặt lại mật khẩu ----

    [AllowAnonymous]
    [HttpGet]
    public IActionResult ForgotPassword() => View(new CustomerForgotPasswordVm());

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ForgotPassword(CustomerForgotPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var key = "quen:" + (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "-");
        if (throttle.IsLocked(key, out var remaining))
        {
            ModelState.AddModelError("", $"Bạn đã thử quá nhiều lần. Vui lòng thử lại sau {Math.Ceiling(remaining.TotalMinutes)} phút.");
            return View(vm);
        }

        // Luôn trả lời chung một thông điệp để người lạ không dò được số điện thoại/email nào có tài khoản.
        var contact = vm.PhoneOrEmail.Trim();
        var phone = NormalizePhone(contact);
        Customer? customer = null;
        if (PhoneFormat.IsMatch(phone))
            customer = await db.Customers.FirstOrDefaultAsync(c => c.Phone == phone);
        if (customer is null && contact.Contains('@'))
            customer = await db.Customers.FirstOrDefaultAsync(c =>
                c.Email != null && c.Email.ToLower() == contact.ToLower());

        if (customer is not null && customer.IsActive && customer.HasAccount && !customer.AccountLocked &&
            !string.IsNullOrWhiteSpace(customer.Email))
        {
            throttle.Fail(key);
            var token = SecureTokens.New();
            customer.PasswordResetTokenHash = SecureTokens.Hash(token);
            customer.PasswordResetExpiresAt = DateTime.Now.AddMinutes(30);
            await db.SaveChangesAsync();

            var link = AbsoluteUrl(nameof(ResetPassword), new { token });
            var sent = await email.SendAsync(customer.Email,
                "[Quán Nhà Lá] Đặt lại mật khẩu",
                $"Chào {customer.FullName},\n\n" +
                "Quán nhận được yêu cầu đặt lại mật khẩu cho tài khoản của bạn.\n" +
                $"Mở liên kết sau để đặt mật khẩu mới (hết hạn sau 30 phút):\n{link}\n\n" +
                "Nếu bạn không yêu cầu, hãy bỏ qua email này. Mật khẩu cũ vẫn giữ nguyên.");

            if (!sent && env.IsDevelopment())
                TempData["DevLink"] = link;

            Audit.Log(db, null, "Khách yêu cầu đặt lại mật khẩu", "Customer", customer.Id, "Gửi email đặt lại mật khẩu");
            await db.SaveChangesAsync();
        }
        else
        {
            // Vẫn ghi nhận lượt thử để chặn dò thông tin.
            throttle.Fail(key);
        }

        TempData["Ok"] = "Nếu thông tin khớp với tài khoản, quán đã gửi hướng dẫn đặt lại mật khẩu. Vui lòng kiểm tra email.";
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ResetPassword(string? token)
    {
        var customer = await FindByResetTokenAsync(token);
        if (customer is null)
        {
            TempData["Err"] = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.";
            return RedirectToAction(nameof(Login));
        }
        return View(new CustomerResetPasswordVm { Token = token! });
    }

    [AllowAnonymous]
    [HttpPost]
    public async Task<IActionResult> ResetPassword(CustomerResetPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var customer = await FindByResetTokenAsync(vm.Token);
        if (customer is null)
        {
            TempData["Err"] = "Liên kết đặt lại mật khẩu không hợp lệ hoặc đã hết hạn.";
            return RedirectToAction(nameof(Login));
        }

        customer.PasswordHash = PasswordHelper.Hash(vm.Password);
        customer.PasswordResetTokenHash = null;
        customer.PasswordResetExpiresAt = null;
        Audit.Log(db, null, "Khách đặt lại mật khẩu", "Customer", customer.Id, "Tự đặt lại qua email");
        await db.SaveChangesAsync();

        TempData["Ok"] = "Đã đặt mật khẩu mới. Bạn có thể đăng nhập ngay.";
        return RedirectToAction(nameof(Login));
    }

    // ---- Đổi mật khẩu khi đã đăng nhập ----

    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordVm());

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        var customer = await db.Customers.FindAsync(User.GetCustomerId());
        if (customer is null) return await SignOutAndGoLogin();
        if (!ModelState.IsValid) return View(vm);

        if (string.IsNullOrEmpty(customer.PasswordHash) || !PasswordHelper.Verify(vm.Current, customer.PasswordHash))
        {
            ModelState.AddModelError(nameof(vm.Current), "Mật khẩu hiện tại không đúng");
            return View(vm);
        }
        if (PasswordHelper.Verify(vm.New, customer.PasswordHash))
        {
            ModelState.AddModelError(nameof(vm.New), "Mật khẩu mới phải khác mật khẩu hiện tại");
            return View(vm);
        }

        customer.PasswordHash = PasswordHelper.Hash(vm.New);
        Audit.Log(db, null, "Khách đổi mật khẩu", "Customer", customer.Id, "Tự đổi mật khẩu");
        await db.SaveChangesAsync();

        TempData["Ok"] = "Đã đổi mật khẩu.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Xác minh email ----

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> VerifyEmail(string? token)
    {
        var hash = string.IsNullOrWhiteSpace(token) ? null : SecureTokens.Hash(token);
        var customer = hash is null ? null : await db.Customers.FirstOrDefaultAsync(c =>
            c.EmailVerifyTokenHash == hash && c.EmailVerifyExpiresAt > DateTime.Now);
        if (customer is null)
        {
            TempData["Err"] = "Liên kết xác minh không hợp lệ hoặc đã hết hạn.";
            return User.IsCustomer() ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Login));
        }

        customer.EmailVerifiedAt = DateTime.Now;
        customer.EmailVerifyTokenHash = null;
        customer.EmailVerifyExpiresAt = null;
        Audit.Log(db, null, "Khách xác minh email", "Customer", customer.Id, customer.Email);
        await db.SaveChangesAsync();

        TempData["Ok"] = "Đã xác minh email. Cảm ơn bạn!";
        return User.IsCustomer() && User.GetCustomerId() == customer.Id
            ? RedirectToAction(nameof(Index))
            : RedirectToAction(nameof(Login));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> ResendVerification()
    {
        var customer = await db.Customers.FindAsync(User.GetCustomerId());
        if (customer is null) return await SignOutAndGoLogin();
        if (string.IsNullOrWhiteSpace(customer.Email))
        {
            TempData["Err"] = "Tài khoản chưa có email. Hãy cập nhật email trong hồ sơ trước.";
            return RedirectToAction(nameof(Profile));
        }
        if (customer.IsEmailVerified)
        {
            TempData["Ok"] = "Email của bạn đã được xác minh.";
            return RedirectToAction(nameof(Index));
        }

        var key = "gui-lai:" + customer.Id;
        if (throttle.IsLocked(key, out var remaining))
        {
            TempData["Err"] = $"Bạn đã yêu cầu gửi lại quá nhiều lần. Vui lòng thử lại sau {Math.Ceiling(remaining.TotalMinutes)} phút.";
            return RedirectToAction(nameof(Index));
        }
        throttle.Fail(key);

        await SendEmailVerificationAsync(customer);
        TempData["Ok"] = "Đã gửi lại email xác minh. Vui lòng kiểm tra hộp thư.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Hồ sơ ----

    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public async Task<IActionResult> Profile()
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == User.GetCustomerId());
        if (customer is null) return await SignOutAndGoLogin();

        return View(new CustomerProfileVm
        {
            FullName = customer.FullName,
            Email = customer.Email,
            Gender = customer.Gender,
            BirthDate = customer.BirthDate,
            Address = customer.Address,
            Preferences = customer.Preferences,
            Allergies = customer.Allergies,
        });
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> Profile(CustomerProfileVm vm)
    {
        var customer = await db.Customers.FindAsync(User.GetCustomerId());
        if (customer is null) return await SignOutAndGoLogin();

        if (!string.IsNullOrWhiteSpace(vm.Gender) && !Labels.Gender.ContainsKey(vm.Gender))
            ModelState.AddModelError(nameof(vm.Gender), "Giới tính không hợp lệ");
        if (vm.BirthDate is DateOnly birth && birth > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(vm.BirthDate), "Ngày sinh không được ở tương lai");

        var newEmail = string.IsNullOrWhiteSpace(vm.Email) ? null : vm.Email.Trim();
        var emailChanged = !string.Equals(customer.Email?.Trim(), newEmail, StringComparison.OrdinalIgnoreCase);
        if (newEmail is not null && emailChanged &&
            await db.Customers.AnyAsync(c => c.Id != customer.Id && c.Email != null && c.Email.ToLower() == newEmail.ToLower()))
            ModelState.AddModelError(nameof(vm.Email), "Email này đã được dùng cho một tài khoản khác");

        if (!ModelState.IsValid) return View(vm);

        var diff = Audit.Diff(
            ("Họ tên", customer.FullName, vm.FullName.Trim()),
            ("Email", customer.Email, newEmail),
            ("Giới tính", customer.Gender, vm.Gender),
            ("Ngày sinh", customer.BirthDate, vm.BirthDate),
            ("Địa chỉ", customer.Address, vm.Address),
            ("Sở thích", customer.Preferences, vm.Preferences),
            ("Dị ứng", customer.Allergies, vm.Allergies));

        customer.FullName = vm.FullName.Trim();
        customer.Email = newEmail;
        customer.Gender = string.IsNullOrWhiteSpace(vm.Gender) ? null : vm.Gender;
        customer.BirthDate = vm.BirthDate;
        customer.Address = string.IsNullOrWhiteSpace(vm.Address) ? null : vm.Address.Trim();
        customer.Preferences = string.IsNullOrWhiteSpace(vm.Preferences) ? null : vm.Preferences.Trim();
        customer.Allergies = string.IsNullOrWhiteSpace(vm.Allergies) ? null : vm.Allergies.Trim();

        if (emailChanged)
        {
            customer.EmailVerifiedAt = null;
            customer.EmailVerifyTokenHash = null;
            customer.EmailVerifyExpiresAt = null;
        }

        Audit.Log(db, null, "Khách cập nhật hồ sơ", "Customer", customer.Id, diff);
        await db.SaveChangesAsync();

        if (emailChanged && newEmail is not null)
            await SendEmailVerificationAsync(customer);

        TempData["Ok"] = "Đã lưu hồ sơ.";
        return RedirectToAction(nameof(Index));
    }

    // ---- Đổi điểm lấy voucher ----

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> RedeemPoints()
    {
        var customer = await db.Customers.FindAsync(User.GetCustomerId());
        if (customer is null) return await SignOutAndGoLogin();

        var points = await db.LoyaltyTransactions.Where(t => t.CustomerId == customer.Id)
            .SumAsync(t => (int?)t.Points) ?? 0;
        if (points < Loyalty.RedeemPoints)
        {
            TempData["Err"] = $"Bạn còn {points} điểm, cần {Loyalty.RedeemPoints} điểm để đổi voucher.";
            return RedirectToAction(nameof(Index));
        }

        var voucher = Loyalty.RedeemVoucher(customer.Id);
        for (var i = 0; i < 10 && await db.Vouchers.AnyAsync(v => v.Code == voucher.Code); i++)
            voucher.Code = Loyalty.NewCode();
        db.Vouchers.Add(voucher);
        db.LoyaltyTransactions.Add(new LoyaltyTransaction
        {
            CustomerId = customer.Id,
            Points = -Loyalty.RedeemPoints,
            Kind = PointKinds.Redeem,
            Note = $"Đổi {Loyalty.RedeemPoints} điểm lấy voucher {voucher.Code}",
        });
        await db.SaveChangesAsync();

        Audit.Log(db, null, "Khách đổi điểm", "Customer", customer.Id,
            $"{Loyalty.RedeemPoints} điểm → voucher {voucher.Code} ({voucher.Title})");
        await db.SaveChangesAsync();

        await notify.NotifyCustomerAsync(
            customer.Id,
            "Đổi điểm thành công",
            $"Bạn đã dùng {Loyalty.RedeemPoints} điểm để nhận voucher {voucher.Code}: " +
            $"{voucher.Title}, hạn dùng {voucher.ExpiresAt:dd/MM/yyyy}.",
            "/CustomerPortal",
            NotificationKinds.Voucher,
            $"voucher-new-{voucher.Id}");

        TempData["Ok"] = $"Đã đổi {Loyalty.RedeemPoints} điểm, bạn nhận voucher {voucher.Code}.";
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
            .OrderBy(f => (f.Status == FeedbackStatus.Resolved || f.Status == FeedbackStatus.Closed) &&
                          f.CustomerRatedAt == null ? 0 : 1)
            .ThenByDescending(f => f.CreatedAt)
            .Take(20)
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
            UnreadNotifications = await db.Notifications
                .CountAsync(n => n.CustomerId == customer.Id && n.ReadAt == null),
            PendingRatings = await db.Feedbacks.CountAsync(f => f.CustomerId == customer.Id &&
                (f.Status == FeedbackStatus.Resolved || f.Status == FeedbackStatus.Closed) &&
                f.CustomerRatedAt == null),
        });
    }

    // ---- Thông báo ----

    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public async Task<IActionResult> Notifications(bool unread = false)
    {
        var customerId = User.GetCustomerId();
        var query = db.Notifications.AsNoTracking().Where(n => n.CustomerId == customerId);
        if (unread) query = query.Where(n => n.ReadAt == null);

        ViewData["UnreadOnly"] = unread;
        ViewData["UnreadCount"] = await db.Notifications
            .CountAsync(n => n.CustomerId == customerId && n.ReadAt == null);
        return View(await query.OrderByDescending(n => n.CreatedAt).Take(200).ToListAsync());
    }

    /// <summary>Mở thông báo: đánh dấu đã đọc rồi chuyển tới trang liên quan trong khu vực khách.</summary>
    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public async Task<IActionResult> OpenNotification(int id)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x =>
            x.Id == id && x.CustomerId == User.GetCustomerId());
        if (n is null) return NotFound();

        if (n.ReadAt is null)
        {
            n.ReadAt = DateTime.Now;
            await db.SaveChangesAsync();
        }

        if (!string.IsNullOrWhiteSpace(n.Url) && Url.IsLocalUrl(n.Url) &&
            n.Url.StartsWith("/CustomerPortal", StringComparison.OrdinalIgnoreCase))
            return LocalRedirect(n.Url);
        return RedirectToAction(nameof(Notifications));
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        var customerId = User.GetCustomerId();
        var now = DateTime.Now;
        await db.Notifications.Where(n => n.CustomerId == customerId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now));
        TempData["Ok"] = "Đã đánh dấu tất cả thông báo là đã đọc";
        return RedirectToAction(nameof(Notifications));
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

    // ---- Đánh giá kết quả xử lý phản hồi ----

    [Authorize(Roles = Roles.Customer)]
    [HttpGet]
    public async Task<IActionResult> RateFeedback(int id)
    {
        var f = await db.Feedbacks.AsNoTracking()
            .Include(x => x.ResolutionOption)
            .FirstOrDefaultAsync(x => x.Id == id && x.CustomerId == User.GetCustomerId());
        if (f is null) return NotFound();

        if (f.Status is not (FeedbackStatus.Resolved or FeedbackStatus.Closed) || f.ResolvedAt is null)
        {
            TempData["Err"] = "Phản hồi này chưa được quán giải quyết xong.";
            return RedirectToAction(nameof(Index));
        }
        if (f.CustomerRatedAt is not null)
        {
            TempData["Ok"] = "Bạn đã đánh giá phản hồi này rồi. Cảm ơn bạn!";
            return RedirectToAction(nameof(Index));
        }

        return View(new CustomerRatingVm { FeedbackId = f.Id, Feedback = f, Rating = 5 });
    }

    [Authorize(Roles = Roles.Customer)]
    [HttpPost]
    public async Task<IActionResult> RateFeedback(CustomerRatingVm vm)
    {
        var f = await db.Feedbacks
            .FirstOrDefaultAsync(x => x.Id == vm.FeedbackId && x.CustomerId == User.GetCustomerId());
        if (f is null) return NotFound();

        if (f.Status is not (FeedbackStatus.Resolved or FeedbackStatus.Closed) || f.ResolvedAt is null)
        {
            TempData["Err"] = "Phản hồi này chưa được quán giải quyết xong.";
            return RedirectToAction(nameof(Index));
        }
        if (f.CustomerRatedAt is not null)
        {
            TempData["Ok"] = "Bạn đã đánh giá phản hồi này rồi. Cảm ơn bạn!";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            vm.Feedback = await db.Feedbacks.AsNoTracking().Include(x => x.ResolutionOption)
                .FirstAsync(x => x.Id == f.Id);
            return View(vm);
        }

        var now = DateTime.Now;
        var comment = string.IsNullOrWhiteSpace(vm.Comment) ? null : vm.Comment.Trim();
        f.CustomerRating = vm.Rating;
        f.CustomerComment = comment;
        f.CustomerRatedAt = now;
        db.FeedbackLogs.Add(new FeedbackLog
        {
            FeedbackId = f.Id,
            Action = "Khách đánh giá",
            Note = $"{vm.Rating}/5" + (comment is null ? "" : " · " + comment),
            CreatedAt = now,
        });
        Audit.Log(db, null, "Khách đánh giá xử lý", "Feedback", f.Id, $"{vm.Rating}/5");
        await db.SaveChangesAsync();

        if (vm.Rating <= 2)
        {
            await notify.NotifyManagersAsync(
                "Khách chưa hài lòng với kết quả xử lý",
                $"Phản hồi #{f.Id} được khách chấm {vm.Rating}/5 sao." +
                (comment is null ? "" : " Nhận xét: " + (comment.Length > 150 ? comment[..150] + "…" : comment)),
                $"/Feedbacks/Details/{f.Id}",
                NotificationKinds.Feedback,
                $"fb-rating-low-{f.Id}");
        }

        TempData["Ok"] = "Cảm ơn bạn đã đánh giá! Quán sẽ ghi nhận để phục vụ tốt hơn.";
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

    async Task<Customer?> FindByResetTokenAsync(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return null;
        var hash = SecureTokens.Hash(token);
        return await db.Customers.FirstOrDefaultAsync(c =>
            c.PasswordResetTokenHash == hash && c.PasswordResetExpiresAt > DateTime.Now &&
            c.IsActive && !c.AccountLocked);
    }

    async Task SendEmailVerificationAsync(Customer customer)
    {
        if (string.IsNullOrWhiteSpace(customer.Email)) return;

        var token = SecureTokens.New();
        customer.EmailVerifyTokenHash = SecureTokens.Hash(token);
        customer.EmailVerifyExpiresAt = DateTime.Now.AddDays(2);
        await db.SaveChangesAsync();

        var link = AbsoluteUrl(nameof(VerifyEmail), new { token });
        var sent = await email.SendAsync(customer.Email,
            "[Quán Nhà Lá] Xác minh email tài khoản",
            $"Chào {customer.FullName},\n\n" +
            "Cảm ơn bạn đã tạo tài khoản tại Quán Nhà Lá.\n" +
            $"Mở liên kết sau để xác minh email (hết hạn sau 2 ngày):\n{link}\n\n" +
            "Nếu bạn không thực hiện việc này, hãy bỏ qua email.");

        if (!sent && env.IsDevelopment())
            TempData["DevLink"] = link;
    }

    string AbsoluteUrl(string action, object values) =>
        Url.Action(action, "CustomerPortal", values, Request.Scheme)
        ?? $"{Request.Scheme}://{Request.Host}/CustomerPortal/{action}";

    static string NormalizePhone(string? value) =>
        PhoneNoise.Replace((value ?? "").Trim(), "");
}
