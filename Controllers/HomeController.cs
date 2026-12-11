using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

public class HomeController(AppDbContext db) : Controller
{
    public async Task<IActionResult> Index()
    {
        var today = DateTime.Today;
        var now = DateTime.Now;
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var me = User.GetEmployeeId();

        var vm = new DashboardVm
        {
            ActiveCustomers = await db.Customers.CountAsync(c => c.IsActive),
            NewCustomersThisMonth = await db.Customers.CountAsync(c => c.CreatedAt >= monthStart),
            RevenueThisMonth = await db.Visits.Where(v => v.VisitDate >= monthStart)
                .SumAsync(v => (decimal?)v.Amount) ?? 0,
            TasksDue = await db.CareTasks.CountAsync(t => t.Status == CareStatus.Pending && t.DueDate <= today),
            TasksOverdue = await db.CareTasks.CountAsync(t => t.Status == CareStatus.Pending && t.DueDate < today),
            OpenFeedbacks = await db.Feedbacks.CountAsync(f =>
                f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing),
            OverdueFeedbacks = await db.Feedbacks.CountAsync(f =>
                (f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing) && f.DueDate < now),
            AvgRating = await db.Feedbacks.Where(f => f.Rating != null).AverageAsync(f => (double?)f.Rating),
        };

        vm.TopCustomers = await db.Customers
            .Select(c => new TopCustomer
            {
                Id = c.Id,
                Name = c.FullName,
                Visits = c.Visits.Count,
                Spent = c.Visits.Sum(v => (decimal?)v.Amount) ?? 0,
            })
            .OrderByDescending(x => x.Spent)
            .Take(5)
            .ToListAsync();

        var start = monthStart.AddMonths(-5);
        var raw = await db.Visits
            .Where(v => v.VisitDate >= start)
            .GroupBy(v => new { v.VisitDate.Year, v.VisitDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(v => v.Amount) })
            .ToListAsync();
        vm.Months = Enumerable.Range(0, 6)
            .Select(i => start.AddMonths(i))
            .Select(m => new MonthRevenue
            {
                Label = $"{m.Month:00}/{m.Year}",
                Total = raw.FirstOrDefault(r => r.Year == m.Year && r.Month == m.Month)?.Total ?? 0,
            })
            .ToList();

        var withBirthday = await db.Customers
            .Where(c => c.IsActive && c.BirthDate != null)
            .Select(c => new { c.Id, c.FullName, c.Phone, c.BirthDate })
            .ToListAsync();
        vm.Birthdays = withBirthday
            .Select(c => new BirthdayItem
            {
                CustomerId = c.Id, Name = c.FullName, Phone = c.Phone,
                Date = BirthdayHelper.Next(c.BirthDate!.Value, today),
            })
            .Where(b => (b.Date - today).Days <= 7)
            .OrderBy(b => b.Date)
            .ToList();

        vm.MyTasks = await db.CareTasks
            .Include(t => t.Customer)
            .Where(t => t.Status == CareStatus.Pending && t.DueDate <= today && t.AssignedToId == me)
            .OrderBy(t => t.DueDate)
            .Take(5)
            .ToListAsync();

        vm.RecentFeedbacks = await db.Feedbacks
            .Include(f => f.Customer)
            .Where(f => f.Status == FeedbackStatus.New || f.Status == FeedbackStatus.Processing)
            .OrderBy(f => f.DueDate)
            .Take(5)
            .ToListAsync();

        return View(vm);
    }

    [AllowAnonymous]
    public IActionResult Error() => View();

    /// <summary>Trang lỗi thân thiện cho 404, 403, 400, 500...</summary>
    [AllowAnonymous]
    public IActionResult StatusCode(int code)
    {
        ViewData["Code"] = code;
        ViewData["Title"] = code switch
        {
            403 => "Không có quyền",
            404 => "Không tìm thấy trang",
            _ => "Có lỗi xảy ra",
        };
        return View();
    }
}
