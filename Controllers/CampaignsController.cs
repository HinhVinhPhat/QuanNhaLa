using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

namespace QuanNhaLa.Controllers;

/// <summary>Chiến dịch phát voucher hàng loạt cho một tệp khách đã lọc.</summary>
[Authorize(Roles = Roles.Manager)]
public class CampaignsController(AppDbContext db, NotificationService notify) : Controller
{
    const int PageSize = 20;
    const int MaxRecipients = 1000;

    public async Task<IActionResult> Index(int page = 1)
    {
        var today = DateTime.Today;
        var query = db.VoucherCampaigns.AsNoTracking();
        var vm = new CampaignListVm
        {
            Total = await query.CountAsync(),
            TotalIssued = await db.Vouchers.CountAsync(v => v.CampaignId != null),
            TotalUsed = await db.Vouchers.CountAsync(v => v.CampaignId != null && v.Status == VoucherStatus.Used),
            Running = await query.CountAsync(c => c.ExpiresAt >= today),
        };

        vm.TotalPages = Math.Max(1, (int)Math.Ceiling(vm.Total / (double)PageSize));
        page = Math.Clamp(page, 1, vm.TotalPages);
        vm.Page = page;

        vm.Items = await query.OrderByDescending(c => c.CreatedAt)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new CampaignListItem
            {
                Id = c.Id,
                Name = c.Name,
                Title = c.Title,
                DiscountType = c.DiscountType,
                Value = c.Value,
                MinSpend = c.MinSpend,
                ExpiresAt = c.ExpiresAt,
                CreatedAt = c.CreatedAt,
                CreatedByName = c.CreatedBy != null ? c.CreatedBy.FullName : null,
                AudienceNote = c.AudienceNote,
                Issued = c.Vouchers.Count,
                Used = c.Vouchers.Count(v => v.Status == VoucherStatus.Used),
                Usable = c.Vouchers.Count(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= today),
            })
            .ToListAsync();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new CampaignCreateVm
        {
            Form = new CampaignForm { ExpiresAt = DateTime.Today.AddDays(30) },
        };
        return View(vm);
    }

    /// <summary>Xem trước tệp khách theo bộ lọc (không ghi dữ liệu).</summary>
    [HttpGet]
    public async Task<IActionResult> Preview(CampaignCreateVm vm)
    {
        await FillPreviewAsync(vm);
        return View("Create", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(CampaignCreateVm vm)
    {
        var f = vm.Form;
        ValidateForm(f);

        var today = DateTime.Today;
        var candidates = await LoadCandidatesAsync(today);
        var audience = CampaignAudience.Filter(candidates, f, today);
        if (audience.Count == 0)
            ModelState.AddModelError("", "Không có khách nào khớp bộ lọc. Hãy nới điều kiện tệp khách.");
        else if (audience.Count > MaxRecipients)
            ModelState.AddModelError("", $"Tệp khách có {audience.Count} người, vượt giới hạn {MaxRecipients} mỗi chiến dịch. Hãy thu hẹp bộ lọc.");

        if (!ModelState.IsValid)
        {
            vm.Previewed = true;
            vm.Preview = audience.Take(30).Select(ToPreview).ToList();
            vm.MatchCount = audience.Count;
            vm.AudienceNote = CampaignAudience.Describe(f);
            await FillPreviewAsync(vm, reloadCandidates: false);
            return View(vm);
        }

        var campaign = new VoucherCampaign
        {
            Name = f.Name.Trim(),
            Title = f.Title.Trim(),
            DiscountType = f.DiscountType,
            Value = f.Value,
            MinSpend = f.MinSpend,
            ExpiresAt = f.ExpiresAt!.Value.Date,
            Note = Clean(f.Note),
            AudienceNote = CampaignAudience.Describe(f),
            CreatedAt = DateTime.Now,
            CreatedById = User.GetEmployeeId(),
        };
        db.VoucherCampaigns.Add(campaign);
        await db.SaveChangesAsync();

        // Sinh mã một lần rồi kiểm tra trùng trong bộ nhớ để không truy vấn từng voucher.
        var usedCodes = (await db.Vouchers.AsNoTracking().Select(v => v.Code).ToListAsync()).ToHashSet();
        var vouchers = new List<Voucher>(audience.Count);
        foreach (var c in audience)
        {
            var code = NewCode(usedCodes);
            usedCodes.Add(code);
            vouchers.Add(new Voucher
            {
                Code = code,
                CustomerId = c.Id,
                CampaignId = campaign.Id,
                Title = campaign.Title,
                DiscountType = campaign.DiscountType,
                Value = campaign.Value,
                MinSpend = campaign.MinSpend,
                Source = VoucherSources.Campaign,
                ExpiresAt = campaign.ExpiresAt,
                Note = campaign.Note,
                IssuedAt = DateTime.Now,
            });
        }
        db.Vouchers.AddRange(vouchers);
        Audit.Log(db, User.GetEmployeeId(), "Phát voucher chiến dịch", "VoucherCampaign", campaign.Id,
            $"{campaign.Name} · {vouchers.Count} khách · {campaign.Title}");
        await db.SaveChangesAsync();

        foreach (var v in vouchers)
            await NotifyNewVoucherAsync(v, campaign);

        TempData["Ok"] = $"Đã phát {vouchers.Count} voucher trong chiến dịch “{campaign.Name}”.";
        return RedirectToAction(nameof(Details), new { id = campaign.Id });
    }

    public async Task<IActionResult> Details(int id, string? q = null, int page = 1)
    {
        var today = DateTime.Today;
        var campaign = await db.VoucherCampaigns.AsNoTracking()
            .Include(c => c.CreatedBy)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (campaign is null) return NotFound();

        var all = db.Vouchers.AsNoTracking().Where(v => v.CampaignId == id);
        var vm = new CampaignDetailsVm
        {
            Campaign = campaign,
            Issued = await all.CountAsync(),
            Used = await all.CountAsync(v => v.Status == VoucherStatus.Used),
            Usable = await all.CountAsync(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= today),
            ExpiredOrVoid = await all.CountAsync(v => v.Status == VoucherStatus.Expired || v.Status == VoucherStatus.Void),
            UsedValue = await all.Where(v => v.Status == VoucherStatus.Used && v.DiscountType == DiscountTypes.Amount)
                .SumAsync(v => (decimal?)v.Value) ?? 0,
            Q = q?.Trim(),
        };

        IQueryable<Voucher> query = all.Include(v => v.Customer).Include(v => v.UsedByEmployee);
        if (!string.IsNullOrWhiteSpace(vm.Q))
        {
            var key = vm.Q;
            query = query.Where(v => v.Code.Contains(key) ||
                (v.Customer != null && (v.Customer.FullName.Contains(key) || v.Customer.Phone.Contains(key))));
        }

        vm.Total = await query.CountAsync();
        vm.TotalPages = Math.Max(1, (int)Math.Ceiling(vm.Total / (double)PageSize));
        page = Math.Clamp(page, 1, vm.TotalPages);
        vm.Page = page;
        vm.Vouchers = await query.OrderBy(v => v.Customer!.FullName)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        return View(vm);
    }

    // ---- hỗ trợ ----

    void ValidateForm(CampaignForm f)
    {
        if (f.DiscountType is not (DiscountTypes.Amount or DiscountTypes.Percent))
            ModelState.AddModelError("Form.DiscountType", "Kiểu giảm giá không hợp lệ");
        if (f.DiscountType == DiscountTypes.Percent && f.Value > 100)
            ModelState.AddModelError("Form.Value", "Phần trăm giảm tối đa 100%");
        if (f.ExpiresAt is DateTime exp && exp.Date < DateTime.Today)
            ModelState.AddModelError("Form.ExpiresAt", "Hạn dùng không được ở quá khứ");
        if (!CampaignAudience.IsValidTier(f.Tier))
            ModelState.AddModelError("Form.Tier", "Hạng khách không hợp lệ");
        if (!CampaignAudience.IsValidLastVisit(f.LastVisit))
            ModelState.AddModelError("Form.LastVisit", "Điều kiện lần ghé không hợp lệ");
    }

    async Task FillPreviewAsync(CampaignCreateVm vm, bool reloadCandidates = true)
    {
        var today = DateTime.Today;
        if (reloadCandidates || vm.Preview.Count == 0)
        {
            var candidates = await LoadCandidatesAsync(today);
            var audience = CampaignAudience.Filter(candidates, vm.Form, today);
            vm.MatchCount = audience.Count;
            vm.Preview = audience.Take(30).Select(ToPreview).ToList();
        }
        vm.Previewed = true;
        vm.AudienceNote = CampaignAudience.Describe(vm.Form);
    }

    async Task<List<CampaignCandidate>> LoadCandidatesAsync(DateTime today)
    {
        var rows = await db.Customers.AsNoTracking()
            .Where(c => c.IsActive)
            .Select(c => new
            {
                c.Id,
                c.FullName,
                c.Phone,
                VisitCount = c.Visits.Count,
                TotalSpent = c.Visits.Sum(v => (decimal?)v.Amount) ?? 0,
                LastVisit = c.Visits.Max(v => (DateTime?)v.VisitDate),
                HasAccount = c.PasswordHash != null,
                HasUsableVoucher = c.Vouchers.Any(v => v.Status == VoucherStatus.Active && v.ExpiresAt >= today),
            })
            .ToListAsync();

        return rows.Select(r => new CampaignCandidate(
            r.Id, r.FullName, r.Phone, r.VisitCount, r.TotalSpent,
            r.LastVisit, r.HasAccount, r.HasUsableVoucher)).ToList();
    }

    static CampaignPreviewItem ToPreview(CampaignCandidate c) => new()
    {
        Id = c.Id,
        FullName = c.FullName,
        Phone = c.Phone,
        Tier = CustomerTier.Of(c.VisitCount, c.TotalSpent),
        VisitCount = c.VisitCount,
        LastVisit = c.LastVisit,
        HasAccount = c.HasAccount,
        HasUsableVoucher = c.HasUsableVoucher,
    };

    static string NewCode(HashSet<string> used)
    {
        for (var i = 0; i < 20; i++)
        {
            var code = Loyalty.NewCode();
            if (!used.Contains(code)) return code;
        }
        return Loyalty.NewCode();
    }

    Task NotifyNewVoucherAsync(Voucher v, VoucherCampaign campaign) =>
        notify.NotifyCustomerAsync(
            v.CustomerId,
            "Ưu đãi mới từ quán",
            $"{v.Title} · giảm {Labels.DiscountText(v.DiscountType, v.Value)}" +
            (v.MinSpend > 0 ? $" cho đơn từ {Fmt.Money(v.MinSpend)}" : "") +
            $". Mã {v.Code}, hạn dùng {v.ExpiresAt:dd/MM/yyyy}.",
            "/CustomerPortal",
            NotificationKinds.Voucher,
            $"voucher-new-{v.Id}");

    static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
