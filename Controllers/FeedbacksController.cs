using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

namespace QuanNhaLa.Controllers;

public class FeedbacksController(AppDbContext db, NotificationService notify) : Controller
{
    // Luồng trạng thái cho phép
    static readonly Dictionary<string, string[]> Transitions = new()
    {
        [FeedbackStatus.New] = [FeedbackStatus.Processing],
        [FeedbackStatus.Processing] = [FeedbackStatus.Resolved],
        [FeedbackStatus.Resolved] = [FeedbackStatus.Closed, FeedbackStatus.Processing],
        [FeedbackStatus.Closed] = [],
    };

    public async Task<IActionResult> Index(string filter = "open", string? q = null, int page = 1)
    {
        const int pageSize = 15;
        var now = DateTime.Now;
        var me = User.GetEmployeeId();
        IQueryable<Feedback> query = db.Feedbacks.Include(f => f.Customer).Include(f => f.AssignedTo).Include(f => f.Dish).Include(f => f.Category);

        query = filter switch
        {
            "overdue" => query.Where(f => (f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing) && f.DueDate < now),
            "mine" => query.Where(f => f.AssignedToId == me &&
                                       (f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing)),
            "review" => query.Where(f => f.Type == FeedbackTypes.Praise),
            "done" => query.Where(f => f.Status == FeedbackStatus.Resolved || f.Status == FeedbackStatus.Closed),
            "all" => query,
            _ => query.Where(f => f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing),
        };
        if (filter is not ("overdue" or "mine" or "done" or "all" or "review")) filter = "open";

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(f => f.Content.Contains(q) || (f.Customer != null && f.Customer.FullName.Contains(q)));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query.OrderByDescending(f => f.CreatedAt)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .ToListAsync();
        return View(new FeedbackListVm
        {
            Filter = filter, Q = q, Items = items, Page = page, TotalPages = totalPages, Total = total,
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var f = await db.Feedbacks
            .Include(x => x.Customer).Include(x => x.AssignedTo).Include(x => x.Dish).Include(x => x.Category).Include(x => x.ResolutionOption)
            .Include(x => x.Logs).ThenInclude(l => l.Employee)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (f is null) return NotFound();

        return View(new FeedbackDetailVm
        {
            Feedback = f,
            CanHandle = CanHandle(f),
            Staff = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.FullName).ToListAsync(),
            Options = await db.ResolutionOptions.Where(r => r.IsActive).OrderBy(r => r.Name).ToListAsync(),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? customerId)
    {
        await LoadCustomers();
        return View(new FeedbackForm { CustomerId = customerId });
    }

    [HttpPost]
    public async Task<IActionResult> Create(FeedbackForm f)
    {
        if (!Labels.FeedbackType.ContainsKey(f.Type))
            ModelState.AddModelError(nameof(f.Type), "Loại phản hồi không hợp lệ");
        if (f.DishId is int dishId && !await db.Dishes.AnyAsync(d => d.Id == dishId && d.IsActive))
            ModelState.AddModelError(nameof(f.DishId), "Món không hợp lệ");
        if (f.CategoryId is int catId && !await db.IssueCategories.AnyAsync(c => c.Id == catId && c.IsActive))
            ModelState.AddModelError(nameof(f.CategoryId), "Nhóm vấn đề không hợp lệ");
        if (!Labels.Channel.ContainsKey(f.Channel))
            ModelState.AddModelError(nameof(f.Channel), "Kênh tiếp nhận không hợp lệ");
        if (f.CustomerId is int cid && !await db.Customers.AnyAsync(c => c.Id == cid))
            ModelState.AddModelError(nameof(f.CustomerId), "Khách hàng không tồn tại");

        if (!ModelState.IsValid)
        {
            await LoadCustomers();
            return View(f);
        }

        // Khiếu nại phải xử lý trong 24 giờ, loại khác trong 3 ngày.
        var now = DateTime.Now;
        var fb = new Feedback
        {
            CustomerId = f.CustomerId, Type = f.Type, Channel = f.Channel, Content = f.Content.Trim(),
            Rating = f.Rating, CreatedAt = now,
            DishId = f.DishId,
            CategoryId = f.CategoryId,
            DueDate = f.Type == FeedbackTypes.Complaint ? now.AddHours(24) : now.AddDays(3),
        };
        fb.Logs.Add(new FeedbackLog { EmployeeId = User.GetEmployeeId(), Action = "Tiếp nhận", CreatedAt = now });
        db.Feedbacks.Add(fb);
        await db.SaveChangesAsync();

        Audit.Log(db, User.GetEmployeeId(), "Tiếp nhận phản hồi", "Feedback", fb.Id,
            $"{Labels.FeedbackTypeName(fb.Type)} · hạn {fb.DueDate:dd/MM/yyyy HH:mm}");
        await db.SaveChangesAsync();

        // Báo quản lý có phản hồi mới cần phân công/xử lý.
        await notify.NotifyManagersAsync(
            "Phản hồi mới cần xử lý",
            $"{Labels.FeedbackTypeName(fb.Type)} · hạn xử lý {fb.DueDate:dd/MM HH:mm}. {(fb.Content.Length > 120 ? fb.Content[..120] + "…" : fb.Content)}",
            $"/Feedbacks/Details/{fb.Id}",
            NotificationKinds.Feedback,
            $"fb-new-{fb.Id}");

        TempData["Ok"] = "Đã tiếp nhận phản hồi";
        return RedirectToAction(nameof(Details), new { id = fb.Id });
    }

    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> Assign(int id, int employeeId)
    {
        var f = await db.Feedbacks.FindAsync(id);
        if (f is null) return NotFound();
        if (f.Status == FeedbackStatus.Closed || f.Status == FeedbackStatus.Resolved)
            return Back(id, err: "Phản hồi đã giải quyết, không thể phân công");

        var emp = await db.Employees.FirstOrDefaultAsync(e => e.Id == employeeId && e.IsActive);
        if (emp is null) return Back(id, err: "Nhân viên không hợp lệ");

        f.AssignedToId = emp.Id;
        if (f.Status == FeedbackStatus.New) f.Status = FeedbackStatus.Processing;
        AddLog(f, "Phân công", "Giao cho " + emp.FullName);
        await db.SaveChangesAsync();

        await notify.NotifyAsync(emp.Id,
            "Bạn được phân công phản hồi",
            $"Phản hồi #{f.Id} · hạn xử lý {f.DueDate:dd/MM HH:mm}. {f.Content}",
            $"/Feedbacks/Details/{f.Id}",
            NotificationKinds.Feedback);
        return Back(id, ok: "Đã phân công cho " + emp.FullName);
    }

    [HttpPost]
    public async Task<IActionResult> AddNote(int id, string? note)
    {
        var f = await db.Feedbacks.FindAsync(id);
        if (f is null) return NotFound();
        if (!CanHandle(f)) return Forbid();
        if (f.Status == FeedbackStatus.Closed) return Back(id, err: "Phản hồi đã đóng");

        note = note?.Trim();
        if (string.IsNullOrEmpty(note)) return Back(id, err: "Vui lòng nhập ghi chú");
        if (note.Length > 1000) return Back(id, err: "Ghi chú tối đa 1000 ký tự");

        AddLog(f, "Ghi chú", note);
        await db.SaveChangesAsync();
        return Back(id, ok: "Đã thêm ghi chú");
    }

    [HttpPost]
    public async Task<IActionResult> SetStatus(int id, string status, string? note,
        int? resolutionOptionId, decimal? compensation, string? satisfied)
    {
        var f = await db.Feedbacks.FindAsync(id);
        if (f is null) return NotFound();

        if (!Transitions.TryGetValue(f.Status, out var allowed) || !allowed.Contains(status))
            return Back(id, err: "Không thể chuyển sang trạng thái này");

        // Nhận xử lý một phản hồi mới: nhân viên tự nhận nếu chưa ai phụ trách.
        var selfClaim = f.Status == FeedbackStatus.New && f.AssignedToId is null;
        if (!selfClaim && !CanHandle(f)) return Forbid();

        note = note?.Trim();
        var resolving = status == FeedbackStatus.Resolved;
        var reopening = f.Status == FeedbackStatus.Resolved && status == FeedbackStatus.Processing;

        ResolutionOption? option = null;
        if (resolving)
        {
            option = await db.ResolutionOptions
                .FirstOrDefaultAsync(r => r.Id == resolutionOptionId && r.IsActive);
            if (option is null)
                return Back(id, err: "Vui lòng chọn hướng giải quyết");
            if (string.IsNullOrEmpty(note))
                return Back(id, err: "Vui lòng mô tả cách đã giải quyết");
            if (compensation is < 0 or > 100_000_000)
                return Back(id, err: "Giá trị đền bù không hợp lệ");
        }
        if (reopening && string.IsNullOrEmpty(note))
            return Back(id, err: "Vui lòng ghi lý do mở lại");
        if (note is { Length: > 1000 }) return Back(id, err: "Ghi chú tối đa 1000 ký tự");

        if (selfClaim) f.AssignedToId = User.GetEmployeeId();
        f.Status = status;

        string? logNote = note;
        if (resolving)
        {
            f.ResolvedAt = DateTime.Now;
            f.Resolution = note;
            f.ResolutionOptionId = option!.Id;
            f.Compensation = compensation is > 0 ? compensation : null;
            f.CustomerSatisfied = satisfied switch { "yes" => true, "no" => false, _ => null };

            var parts = new List<string> { option!.Name };
            if (f.Compensation is { } money) parts.Add("đền bù " + Fmt.Money(money));
            parts.Add(f.CustomerSatisfied switch
            {
                true => "khách hài lòng",
                false => "khách chưa hài lòng",
                _ => "chưa xác nhận với khách",
            });
            logNote = string.Join(" · ", parts) + "\n" + note;
        }
        else if (reopening)
        {
            f.ResolvedAt = null;
            f.Resolution = null;
            f.ResolutionOptionId = null;
            f.Compensation = null;
            f.CustomerSatisfied = null;
        }

        AddLog(f, Labels.StatusName(status), logNote);
        await db.SaveChangesAsync();

        if (resolving && f.CustomerId is int customerId)
        {
            var text = f.Resolution ?? "Quán đã xử lý phản hồi của bạn.";
            await notify.NotifyCustomerAsync(
                customerId,
                "Phản hồi của bạn đã được giải quyết",
                (text.Length > 300 ? text[..300] + "…" : text) +
                " Hãy dành vài giây đánh giá kết quả xử lý của quán nhé.",
                $"/CustomerPortal/RateFeedback/{f.Id}",
                NotificationKinds.Feedback,
                $"fb-resolved-{f.Id}");
        }

        return Back(id, ok: "Đã chuyển sang: " + Labels.StatusName(status));
    }

    /// <summary>Thống kê: nhóm vấn đề, món bị phản ánh nhiều, hướng giải quyết và mức độ hài lòng.</summary>
    public async Task<IActionResult> Stats(int days = 90)
    {
        return View(await BuildStatsAsync(days));
    }

    /// <summary>Xuất số liệu thống kê ra CSV để đưa vào báo cáo.</summary>
    public async Task<IActionResult> StatsExport(int days = 90)
    {
        var vm = await BuildStatsAsync(days);
        var rows = new List<string[]>
        {
            new[] { "Nhóm", "Chỉ số", "Số lượng", "Số lượng 2", "Giá trị (₫)", "Trung bình" },
            new[] { "Tổng quan", "Tổng phản hồi", vm.Total.ToString(), "", "", "" },
            new[] { "Tổng quan", "Khiếu nại", vm.Complaints.ToString(), "", "", "" },
            new[] { "Tổng quan", "Đang mở", vm.Open.ToString(), "", "", "" },
            new[] { "Tổng quan", "Quá hạn", vm.Overdue.ToString(), "", "", "" },
            new[] { "Tổng quan", "Đã giải quyết", vm.Resolved.ToString(), "", "", "" },
            new[] { "Tổng quan", "Giờ xử lý trung bình", "", "", "",
                vm.AvgResolveHours?.ToString("0.#") ?? "" },
            new[] { "Tổng quan", "Khách hài lòng", vm.SatisfiedYes.ToString(), "", "", "" },
            new[] { "Tổng quan", "Khách chưa hài lòng", vm.SatisfiedNo.ToString(), "", "", "" },
            new[] { "Tổng quan", "Khách tự đánh giá", vm.RatedCount.ToString(), vm.CsatPositive.ToString(), "", "" },
            new[] { "Tổng quan", "Điểm khách chấm trung bình", "", "", "", vm.AvgCustomerRating?.ToString("0.0") ?? "" },
            new[] { "Tổng quan", "Tổng đền bù", "", "", vm.TotalCompensation.ToString("0.##"), "" },
        };
        for (var i = 0; i < vm.RatingCounts.Length; i++)
            rows.Add(new[] { "Khách tự đánh giá", $"{i + 1} sao", vm.RatingCounts[i].ToString(), "", "", "" });
        rows.AddRange(vm.ByCategory.Select(r => new[] { "Nhóm vấn đề", r.Label, r.Count.ToString(), "", "", "" }));
        rows.AddRange(vm.Dishes.Select(r => new[] { "Món", r.Label, r.Count.ToString(), r.Count2.ToString(), "",
            r.Avg?.ToString("0.0") ?? "" }));
        rows.AddRange(vm.Resolutions.Select(r => new[] { "Hướng giải quyết", r.Label, r.Count.ToString(), r.Count2.ToString(),
            r.Amount.ToString("0.##"), "" }));

        return File(Csv.ToFileBytes(rows), "text/csv; charset=utf-8",
            $"thong-ke-phan-hoi-{vm.Days}ngay-{DateTime.Now:yyyyMMdd-HHmm}.csv");
    }

    async Task<FeedbackStatsVm> BuildStatsAsync(int days)
    {
        if (days is not (30 or 90 or 365 or 0)) days = 90;
        var from = days == 0 ? new DateTime(2000, 1, 1) : DateTime.Today.AddDays(-days);
        var now = DateTime.Now;

        var list = await db.Feedbacks
            .Where(f => f.CreatedAt >= from)
            .Select(f => new
            {
                f.Type, Category = f.Category != null ? f.Category.Name : "Chưa phân loại", DishName = f.Dish != null ? f.Dish.Name : null, f.Rating, f.Status,
                ResolutionName = f.ResolutionOption != null ? f.ResolutionOption.Name : null,
                f.Compensation, f.CustomerSatisfied, f.CreatedAt, f.ResolvedAt, f.DueDate,
                f.CustomerRating,
            })
            .ToListAsync();

        var resolved = list.Where(f => f.ResolvedAt != null).ToList();
        var rated = list.Where(f => f.CustomerRating is >= 1 and <= 5).ToList();
        var vm = new FeedbackStatsVm
        {
            Days = days,
            Total = list.Count,
            Complaints = list.Count(f => f.Type == FeedbackTypes.Complaint),
            Open = list.Count(f => f.Status is FeedbackStatus.New or FeedbackStatus.Processing),
            Overdue = list.Count(f => f.Status is FeedbackStatus.New or FeedbackStatus.Processing && f.DueDate < now),
            Resolved = resolved.Count,
            AvgResolveHours = resolved.Count == 0 ? null : resolved.Average(f => (f.ResolvedAt!.Value - f.CreatedAt).TotalHours),
            SatisfiedYes = list.Count(f => f.CustomerSatisfied == true),
            SatisfiedNo = list.Count(f => f.CustomerSatisfied == false),
            RatedCount = rated.Count,
            AvgCustomerRating = rated.Count == 0 ? null : rated.Average(f => (double)f.CustomerRating!.Value),
            CsatPositive = rated.Count(f => f.CustomerRating >= 4),
            TotalCompensation = list.Sum(f => f.Compensation ?? 0),
        };
        foreach (var f in rated) vm.RatingCounts[f.CustomerRating!.Value - 1]++;

        vm.ByCategory = list.Where(f => f.Type == FeedbackTypes.Complaint)
            .GroupBy(f => f.Category)
            .Select(g => new StatRow { Label = g.Key, Count = g.Count() })
            .OrderByDescending(r => r.Count).ToList();

        vm.Dishes = list.Where(f => !string.IsNullOrWhiteSpace(f.DishName))
            .GroupBy(f => f.DishName!.Trim().ToLowerInvariant())
            .Select(g => new StatRow
            {
                Label = g.First().DishName!.Trim(),
                Count = g.Count(f => f.Type == FeedbackTypes.Complaint),
                Count2 = g.Count(f => f.Type == FeedbackTypes.Praise),
                Avg = AvgOf(g.Select(f => f.Rating)),
            })
            .OrderByDescending(r => r.Count).ThenByDescending(r => r.Count2).Take(10).ToList();

        vm.Resolutions = list.Where(f => f.ResolutionName != null)
            .GroupBy(f => f.ResolutionName!)
            .Select(g => new StatRow
            {
                Label = g.Key,
                Count = g.Count(),
                Count2 = g.Count(f => f.CustomerSatisfied == true),
                Amount = g.Sum(f => f.Compensation ?? 0),
            })
            .OrderByDescending(r => r.Count).ToList();

        return vm;
    }

    // ---- hỗ trợ ----

    static double? AvgOf(IEnumerable<int?> ratings)
    {
        var v = ratings.Where(r => r != null).Select(r => (double)r!.Value).ToList();
        return v.Count == 0 ? null : v.Average();
    }

    bool CanHandle(Feedback f) => User.IsManager() || f.AssignedToId == User.GetEmployeeId();

    void AddLog(Feedback f, string action, string? note)
    {
        db.FeedbackLogs.Add(new FeedbackLog
        {
            FeedbackId = f.Id, EmployeeId = User.GetEmployeeId(), Action = action, Note = note, CreatedAt = DateTime.Now,
        });
        Audit.Log(db, User.GetEmployeeId(), action, "Feedback", f.Id, note);
    }

    IActionResult Back(int id, string? ok = null, string? err = null)
    {
        if (ok is not null) TempData["Ok"] = ok;
        if (err is not null) TempData["Err"] = err;
        return RedirectToAction(nameof(Details), new { id });
    }

    async Task LoadCustomers()
    {
        ViewBag.Customers = await db.Customers.OrderBy(c => c.FullName)
            .Select(c => new SelectListItem(c.FullName + " - " + c.Phone, c.Id.ToString())).ToListAsync();
        ViewBag.Categories = await db.IssueCategories.Where(c => c.IsActive).OrderBy(c => c.Name)
            .Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToListAsync();
        ViewBag.Dishes = await db.Dishes.Where(d => d.IsActive).OrderBy(d => d.Name)
            .Select(d => new SelectListItem(d.Name, d.Id.ToString())).ToListAsync();
    }
}
