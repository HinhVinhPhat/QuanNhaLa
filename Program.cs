using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Mặc định mọi trang đều phải đăng nhập, mọi POST đều kiểm tra anti-forgery.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AuthorizeFilter());
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
});

builder.Services
    .AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.AccessDeniedPath = "/Account/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        // Mặc định production bắt cookie chỉ đi qua HTTPS; khi chạy sau proxy HTTP
        // (ví dụ Docker Compose trên máy nội bộ) đặt Security:SecureCookie=false.
        var secureCookie = builder.Configuration.GetValue<bool?>("Security:SecureCookie")
            ?? !builder.Environment.IsDevelopment();
        options.Cookie.SecurePolicy = secureCookie
            ? CookieSecurePolicy.Always
            : CookieSecurePolicy.SameAsRequest;

        // Nhân viên bị khóa tài khoản hoặc phiên bị thu hồi thì bị đăng xuất ngay ở request kế tiếp.
        options.Events.OnValidatePrincipal = async context =>
        {
            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var idText = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out var accountId))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
                return;
            }

            // Khách hàng dùng chung cookie nhưng chỉ được vào khu vực /CustomerPortal.
            if (context.Principal?.IsInRole(Roles.Customer) == true)
            {
                if (!await db.Customers.AnyAsync(c =>
                        c.Id == accountId && c.IsActive && !c.AccountLocked && c.PasswordHash != null))
                {
                    context.RejectPrincipal();
                    await context.HttpContext.SignOutAsync();
                }
                return;
            }

            var employeeId = accountId;
            if (!await db.Employees.AnyAsync(e => e.Id == employeeId && e.IsActive))
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
                return;
            }

            var sessionKey = context.Principal?.FindFirstValue(AccountClaims.SessionKey);
            if (string.IsNullOrEmpty(sessionKey))
            {
                // Cookie cũ không có mã phiên: bắt đăng nhập lại để kiểm soát phiên.
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
                return;
            }

            var session = await db.LoginSessions.FirstOrDefaultAsync(s => s.Key == sessionKey);
            if (session is null || session.EmployeeId != employeeId || session.RevokedAt is not null)
            {
                context.RejectPrincipal();
                await context.HttpContext.SignOutAsync();
                return;
            }

            // Cập nhật lần hoạt động gần nhất, tránh ghi CSDL quá thường xuyên.
            if (DateTime.Now - session.LastSeenAt > TimeSpan.FromMinutes(2))
            {
                session.LastSeenAt = DateTime.Now;
                await db.SaveChangesAsync();
            }
        };

        // Khách chưa đăng nhập mà vào khu vực khách hàng thì về trang đăng nhập của khách.
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.Request.Path.StartsWithSegments("/CustomerPortal"))
            {
                context.Response.Redirect("/CustomerPortal/Login");
            }
            else
            {
                context.Response.Redirect(context.RedirectUri);
            }
            return Task.CompletedTask;
        };
    })
    .AddCookie(AccountClaims.TwoFactorScheme, options =>
    {
        options.Cookie.Name = "QNL.TwoFactor";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
        options.SlidingExpiration = false;
        options.LoginPath = "/Account/Login";
    });

builder.Services.AddScoped<CareTaskGenerator>();
builder.Services.AddHostedService<CareJobService>();
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<NotificationGenerator>();
builder.Services.AddHostedService<NotificationJobService>();
builder.Services.AddSingleton<LoginThrottle>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// 404, 403, 500... đều hiện trang lỗi thân thiện thay vì trang trắng.
app.UseStatusCodePagesWithReExecute("/Home/StatusCode", "?code={0}");

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();

// Tài khoản khách hàng chỉ được dùng khu vực /CustomerPortal, không vào được màn hình nội bộ.
app.Use(async (context, next) =>
{
    if (context.User.IsInRole(Roles.Customer))
    {
        var path = context.Request.Path;
        var allowed = path.StartsWithSegments("/CustomerPortal")
            || path.StartsWithSegments("/Account/Logout")
            || path.StartsWithSegments("/Home/StatusCode")
            || path.StartsWithSegments("/Home/Error");
        if (!allowed)
        {
            context.Response.Redirect("/CustomerPortal");
            return;
        }
    }
    await next();
});

// Tài khoản mới / vừa được đặt lại mật khẩu phải đổi mật khẩu trước khi dùng tiếp.
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true &&
        context.User.HasClaim(AccountClaims.MustChangePassword, "1"))
    {
        var path = context.Request.Path;
        if (!path.StartsWithSegments("/Account/ChangePassword") &&
            !path.StartsWithSegments("/Account/Logout") &&
            !path.StartsWithSegments("/Account/AccessDenied"))
        {
            context.Response.Redirect("/Account/ChangePassword?forced=1");
            return;
        }
    }
    await next();
});

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// Áp dụng migration còn thiếu rồi nạp dữ liệu mẫu (trước khi job nền chạy).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        db.Database.Migrate();
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException(
            $"Không nâng cấp được CSDL \"{db.Database.GetDbConnection().Database}\". " +
            "Nếu CSDL này được tạo bởi bản cũ (EnsureCreated) thì hãy xóa nó (SSMS: chuột phải → Delete) rồi chạy lại ứng dụng.",
            ex);
    }

    DbSeeder.Seed(db, app.Configuration.GetValue<bool>("SeedSampleData"));
}

app.Run();
