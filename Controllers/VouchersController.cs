using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

namespace QuanNhaLa.Controllers;

public class VouchersController(AppDbContext db, NotificationService notify) : Controller
{
    const int PageSize = 20;

    public async Task<IActionResult> Index(string status = "active", string? q = null, int page = 1)
    {
        await ExpireOverdueAsync();
        var today = DateTime.Today;

        var all = db.Vouchers.AsQueryable();
        var vm = new VoucherListVm
        {
            ActiveCount = await all.CountAsync(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= today),
            UsedCount = await all.CountAsync(v => v.Status == VoucherStatus.Used),
            ExpiredCount = await all.CountAsync(v => v.Status == VoucherStatus.Expired),
        };

        IQueryable<Voucher> query = all.Include(v => v.Customer).Include(v => v.UsedByEmployee);
        query = status switch
        {
            "used" => query.Where(v => v.Status == VoucherStatus.Used),
            "expired" => query.Where(v => v.Status == VoucherStatus.Expired),
            "void" => query.Where(v => v.Status == VoucherStatus.Void),
            "all" => query,
            _ => query.Where(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= today),
        };
        if (status is not ("active" or "used" or "expired" or "void" or "all")) status = "active";

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(v => v.Code.Contains(q) || v.Title.Contains(q) ||
                                     (v.Customer != null && (v.Customer.FullName.Contains(q) || v.Customer.Phone.Contains(q))));
        }

        vm.Total = await query.CountAsync();
        vm.TotalPages = Math.Max(1, (int)Math.Ceiling(vm.Total / (double)PageSize));
        page = Math.Clamp(page, 1, vm.TotalPages);
        vm.Page = page;
        vm.Status = status;
        vm.Q = q;
        vm.Items = await query.OrderBy(v => v.ExpiresAt).ThenBy(v => v.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        return View(vm);
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Create(int? customerId)
    {
        await LoadCustomers(customerId);
        return View(new VoucherCreateForm { CustomerId = customerId ?? 0, ExpiresAt = DateTime.Today.AddDays(30) });
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> Create(VoucherCreateForm f)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == f.CustomerId))
            ModelState.AddModelError(nameof(f.CustomerId), "Khách hàng không tồn tại");
        if (f.DiscountType is not (DiscountTypes.Amount or DiscountTypes.Percent))
            ModelState.AddModelError(nameof(f.DiscountType), "Kiểu giảm giá không hợp lệ");
        if (f.DiscountType == DiscountTypes.Percent && f.Value > 100)
            ModelState.AddModelError(nameof(f.Value), "Phần trăm giảm tối đa 100%");
        if (f.ExpiresAt is DateTime exp && exp.Date < DateTime.Today)
            ModelState.AddModelError(nameof(f.ExpiresAt), "Hạn dùng không được ở quá khứ");

        if (!ModelState.IsValid)
        {
            await LoadCustomers(f.CustomerId);
            return View(f);
        }

        var v = new Voucher
        {
            CustomerId = f.CustomerId,
            Code = await NewCodeAsync(),
            Title = f.Title.Trim(),
            DiscountType = f.DiscountType,
            Value = f.Value,
            MinSpend = f.MinSpend,
            Source = VoucherSources.Manual,
            ExpiresAt = f.ExpiresAt!.Value.Date,
            Note = string.IsNullOrWhiteSpace(f.Note) ? null : f.Note.Trim(),
        };
        db.Vouchers.Add(v);
        await db.SaveChangesAsync();
        Audit.Log(db, User.GetEmployeeId(), "Phát voucher", "Voucher", v.Id,
            $"{v.Code} · {v.Title} · khách #{v.CustomerId}");
        await db.SaveChangesAsync();

        await NotifyNewVoucherAsync(v);

        TempData["Ok"] = $"Đã phát voucher {v.Code}";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> MarkUsed(int id)
    {
        var v = await db.Vouchers.Include(x => x.Customer).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        if (v.Status != VoucherStatus.Active)
            return ToIndex(id, err: "Voucher không còn ở trạng thái dùng được");
        if (v.ExpiresAt.Date < DateTime.Today)
        {
            v.Status = VoucherStatus.Expired;
            await db.SaveChangesAsync();
            return ToIndex(id, err: "Voucher đã hết hạn");
        }

        v.Status = VoucherStatus.Used;
        v.UsedAt = DateTime.Now;
        v.UsedByEmployeeId = User.GetEmployeeId();
        Audit.Log(db, User.GetEmployeeId(), "Dùng voucher", "Voucher", v.Id,
            $"{v.Code} · {v.Customer?.FullName}");
        await db.SaveChangesAsync();
        return ToIndex(id, ok: $"Đã đánh dấu dùng voucher {v.Code}");
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> Void(int id)
    {
        var v = await db.Vouchers.FindAsync(id);
        if (v is null) return NotFound();
        if (v.Status == VoucherStatus.Used)
            return ToIndex(id, err: "Voucher đã dùng, không thể hủy");

        v.Status = VoucherStatus.Void;
        Audit.Log(db, User.GetEmployeeId(), "Hủy voucher", "Voucher", v.Id, v.Code);
        await db.SaveChangesAsync();
        return ToIndex(id, ok: $"Đã hủy voucher {v.Code}");
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> RedeemPoints(int customerId)
    {
        var customer = await db.Customers.FindAsync(customerId);
        if (customer is null) return NotFound();

        var points = await db.LoyaltyTransactions.Where(t => t.CustomerId == customerId)
            .SumAsync(t => (int?)t.Points) ?? 0;
        if (points < Loyalty.RedeemPoints)
        {
            TempData["Err"] = $"Khách chỉ có {points} điểm, cần {Loyalty.RedeemPoints} điểm để đổi voucher";
            return RedirectToAction("Details", "Customers", new { id = customerId });
        }

        var v = Loyalty.RedeemVoucher(customerId);
        v.Code = await NewCodeAsync();
        db.Vouchers.Add(v);
        db.LoyaltyTransactions.Add(new LoyaltyTransaction
        {
            CustomerId = customerId,
            Points = -Loyalty.RedeemPoints,
            Kind = PointKinds.Redeem,
            Note = $"Đổi {Loyalty.RedeemPoints} điểm lấy voucher {v.Code}",
        });
        await db.SaveChangesAsync();
        Audit.Log(db, User.GetEmployeeId(), "Đổi điểm", "Customer", customerId,
            $"{Loyalty.RedeemPoints} điểm → voucher {v.Code} ({v.Title})");
        await db.SaveChangesAsync();

        await NotifyNewVoucherAsync(v);

        TempData["Ok"] = $"Đã đổi {Loyalty.RedeemPoints} điểm, phát voucher {v.Code}";
        return RedirectToAction("Details", "Customers", new { id = customerId });
    }

    async Task NotifyNewVoucherAsync(Voucher v) =>
        await notify.NotifyCustomerAsync(
            v.CustomerId,
            "Bạn nhận được ưu đãi mới",
            $"{v.Title} · giảm {Labels.DiscountText(v.DiscountType, v.Value)}" +
            (v.MinSpend > 0 ? $" cho đơn từ {Fmt.Money(v.MinSpend)}" : "") +
            $". Mã {v.Code}, hạn dùng {v.ExpiresAt:dd/MM/yyyy}.",
            "/CustomerPortal",
            NotificationKinds.Voucher,
            $"voucher-new-{v.Id}");

    async Task ExpireOverdueAsync()
    {
        var today = DateTime.Today;
        await db.Vouchers
            .Where(v => v.Status == VoucherStatus.Active && v.ExpiresAt < today)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Status, VoucherStatus.Expired));
    }

    async Task<string> NewCodeAsync()
    {
        for (var i = 0; i < 10; i++)
        {
            var code = Loyalty.NewCode();
            if (!await db.Vouchers.AnyAsync(v => v.Code == code)) return code;
        }
        return Loyalty.NewCode();
    }

    async Task LoadCustomers(int? selected)
    {
        var customers = await db.Customers.Where(c => c.IsActive)
            .OrderBy(c => c.FullName)
            .Select(c => new { c.Id, Text = c.FullName + " · " + c.Phone })
            .ToListAsync();
        ViewBag.Customers = new SelectList(customers, "Id", "Text", selected);
    }

    IActionResult ToIndex(int id, string? ok = null, string? err = null)
    {
        if (ok is not null) TempData["Ok"] = ok;
        if (err is not null) TempData["Err"] = err;
        return RedirectToAction(nameof(Index));
    }
}
