using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

[Authorize(Roles = Roles.Manager)]
public class ReportsController(AppDbContext db) : Controller
{
    const int MaxDays = 366;

    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string groupBy = "day")
    {
        return View(await BuildAsync(from, to, groupBy));
    }

    public async Task<IActionResult> Export(DateTime? from, DateTime? to, string groupBy = "day")
    {
        var vm = await BuildAsync(from, to, groupBy);
        var rows = new List<string[]>
        {
            new[] { "Mục", "Chỉ số", "Giá trị", "Kỳ trước", "Thay đổi %" },
            new[] { "Tổng quan", "Doanh thu (₫)", vm.Revenue.ToString("0.##"), vm.PrevRevenue.ToString("0.##"), Pct(vm.RevenueChange) },
            new[] { "Tổng quan", "Số lượt ghé", vm.Visits.ToString(), vm.PrevVisits.ToString(), Pct(vm.VisitChange) },
            new[] { "Tổng quan", "Khách duy nhất", vm.UniqueCustomers.ToString(), vm.PrevUniqueCustomers.ToString(), Pct(vm.CustomerChange) },
            new[] { "Tổng quan", "Hóa đơn trung bình (₫)", vm.AvgBill.ToString("0.##"), vm.PrevAvgBill.ToString("0.##"), "" },
            new[] { "Tổng quan", "Khách mới", vm.NewCustomers.ToString(), "", "", "" },
            Array.Empty<string>(),
            new[] { "Theo thời gian", "Nhãn", "Doanh thu (₫)", "Kỳ trước (₫)", "Số lượt" },
        };
        rows.AddRange(vm.Series.Select(p => new[] { "Theo thời gian", p.Label,
            p.Revenue.ToString("0.##"), p.PrevRevenue.ToString("0.##"), p.Visits.ToString() }));
        rows.Add(Array.Empty<string>());
        rows.Add(new[] { "Top khách hàng", "Khách", "Chi tiêu (₫)", "Số lượt", "Tỷ trọng %" });
        rows.AddRange(vm.TopCustomers.Select(r => new[] { "Top khách hàng", r.Label,
            r.Amount.ToString("0.##"), r.Count.ToString(), r.Share.ToString("0.#") }));
        rows.Add(Array.Empty<string>());
        rows.Add(new[] { "Theo nguồn", "Nguồn", "Doanh thu (₫)", "Số lượt", "Tỷ trọng %" });
        rows.AddRange(vm.BySource.Select(r => new[] { "Theo nguồn", r.Label,
            r.Amount.ToString("0.##"), r.Count.ToString(), r.Share.ToString("0.#") }));
        rows.Add(Array.Empty<string>());
        rows.Add(new[] { "Theo hạng", "Hạng", "Doanh thu (₫)", "Số lượt", "Tỷ trọng %" });
        rows.AddRange(vm.ByTier.Select(r => new[] { "Theo hạng", r.Label,
            r.Amount.ToString("0.##"), r.Count.ToString(), r.Share.ToString("0.#") }));
        rows.Add(Array.Empty<string>());
        rows.Add(new[] { "Theo nhân viên", "Nhân viên phụ trách", "Doanh thu (₫)", "Số lượt", "Tỷ trọng %" });
        rows.AddRange(vm.ByStaff.Select(r => new[] { "Theo nhân viên", r.Label,
            r.Amount.ToString("0.##"), r.Count.ToString(), r.Share.ToString("0.#") }));

        return File(Csv.ToFileBytes(rows), "text/csv; charset=utf-8",
            $"bao-cao-doanh-thu-{vm.From:yyyyMMdd}-{vm.To:yyyyMMdd}.csv");
    }

    async Task<ReportVm> BuildAsync(DateTime? from, DateTime? to, string groupBy)
    {
        groupBy = groupBy == "month" ? "month" : "day";

        var today = DateTime.Today;
        var end = (to ?? today).Date;
        var start = (from ?? end.AddDays(-29)).Date;
        if (start > end) (start, end) = (end, start);
        if ((end - start).Days + 1 > MaxDays) start = end.AddDays(-(MaxDays - 1));

        var length = (end - start).Days + 1;
        DateTime prevStart, prevEndExcl;
        if (groupBy == "month")
        {
            var months = (end.Year - start.Year) * 12 + (end.Month - start.Month) + 1;
            prevStart = new DateTime(start.Year, start.Month, 1).AddMonths(-months);
            prevEndExcl = new DateTime(start.Year, start.Month, 1);
        }
        else
        {
            prevStart = start.AddDays(-length);
            prevEndExcl = start;
        }

        var raw = await db.Visits
            .Where(v => v.VisitDate >= prevStart && v.VisitDate < end.AddDays(1))
            .Select(v => new
            {
                v.CustomerId,
                v.VisitDate,
                v.Amount,
                CustomerName = v.Customer != null ? v.Customer.FullName : "Khách",
                CustomerPhone = v.Customer != null ? v.Customer.Phone : "",
                CustomerCreatedAt = v.Customer != null ? v.Customer.CreatedAt : DateTime.Now,
                Source = v.Customer != null ? v.Customer.Source : "WalkIn",
                Staff = v.Customer != null && v.Customer.AssignedTo != null ? v.Customer.AssignedTo.FullName : null,
            })
            .ToListAsync();

        var current = raw.Where(v => v.VisitDate >= start && v.VisitDate < end.AddDays(1)).ToList();
        var previous = raw.Where(v => v.VisitDate >= prevStart && v.VisitDate < prevEndExcl).ToList();

        var vm = new ReportVm
        {
            From = start,
            To = end,
            GroupBy = groupBy,
            Revenue = current.Sum(v => v.Amount),
            PrevRevenue = previous.Sum(v => v.Amount),
            Visits = current.Count,
            PrevVisits = previous.Count,
            UniqueCustomers = current.Select(v => v.CustomerId).Distinct().Count(),
            PrevUniqueCustomers = previous.Select(v => v.CustomerId).Distinct().Count(),
            NewCustomers = current.Where(v => v.CustomerCreatedAt >= start).Select(v => v.CustomerId).Distinct().Count(),
        };

        // Các mốc thời gian của kỳ hiện tại và kỳ trước (căn theo cùng chỉ số).
        var bucketStarts = new List<DateTime>();
        if (groupBy == "month")
        {
            for (var m = new DateTime(start.Year, start.Month, 1); m <= end; m = m.AddMonths(1))
                bucketStarts.Add(m);
        }
        else
        {
            for (var d = start; d <= end; d = d.AddDays(1)) bucketStarts.Add(d);
        }

        int Index(DateTime date, DateTime origin) => groupBy == "month"
            ? (date.Year - origin.Year) * 12 + (date.Month - origin.Month)
            : (int)(date.Date - origin.Date).TotalDays;

        var prevOrigin = groupBy == "month" ? new DateTime(prevStart.Year, prevStart.Month, 1) : prevStart;

        var points = bucketStarts.Select(b => new ReportPoint
        {
            Label = groupBy == "month" ? b.ToString("MM/yyyy") : b.ToString("dd/MM"),
        }).ToList();

        foreach (var v in current)
        {
            var i = Index(v.VisitDate, start);
            if (i >= 0 && i < points.Count)
            {
                points[i].Revenue += v.Amount;
                points[i].Visits++;
            }
        }
        foreach (var v in previous)
        {
            var i = Index(v.VisitDate, prevOrigin);
            if (i >= 0 && i < points.Count) points[i].PrevRevenue += v.Amount;
        }
        vm.Series = points;

        var byCustomer = current.GroupBy(v => v.CustomerId)
            .Select(g => new
            {
                g.Key,
                Name = g.First().CustomerName,
                Phone = g.First().CustomerPhone,
                Count = g.Count(),
                Amount = g.Sum(x => x.Amount),
                Source = g.First().Source,
                Staff = g.First().Staff,
            })
            .ToList();

        vm.TopCustomers = byCustomer.OrderByDescending(c => c.Amount).Take(10)
            .Select(c => new ReportRow
            {
                Label = c.Name,
                Sub = c.Phone,
                Count = c.Count,
                Amount = c.Amount,
                Share = vm.Revenue == 0 ? 0 : c.Amount / vm.Revenue * 100,
            }).ToList();

        vm.BySource = byCustomer.GroupBy(c => Labels.SourceName(c.Source))
            .Select(g => new ReportRow
            {
                Label = g.Key,
                Count = g.Sum(x => x.Count),
                Amount = g.Sum(x => x.Amount),
                Share = vm.Revenue == 0 ? 0 : g.Sum(x => x.Amount) / vm.Revenue * 100,
            }).OrderByDescending(r => r.Amount).ToList();

        vm.ByTier = byCustomer.GroupBy(c => CustomerTier.Of(c.Count, c.Amount))
            .Select(g => new ReportRow
            {
                Label = g.Key,
                Count = g.Sum(x => x.Count),
                Amount = g.Sum(x => x.Amount),
                Share = vm.Revenue == 0 ? 0 : g.Sum(x => x.Amount) / vm.Revenue * 100,
            }).OrderByDescending(r => r.Amount).ToList();

        vm.ByStaff = byCustomer.GroupBy(c => c.Staff ?? "Chưa phân công")
            .Select(g => new ReportRow
            {
                Label = g.Key,
                Count = g.Sum(x => x.Count),
                Amount = g.Sum(x => x.Amount),
                Share = vm.Revenue == 0 ? 0 : g.Sum(x => x.Amount) / vm.Revenue * 100,
            }).OrderByDescending(r => r.Amount).ToList();

        return vm;
    }

    static string Pct(decimal? v) => v is null ? "" : v.Value.ToString("0.#");
}
