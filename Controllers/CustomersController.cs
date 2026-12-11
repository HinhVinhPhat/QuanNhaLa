using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Models;

namespace QuanNhaLa.Controllers;

public class CustomersController(AppDbContext db) : Controller
{
    const int PageSize = 15;
    static readonly Regex PhoneNoise = new(@"[\s.\-()]", RegexOptions.Compiled);
    static readonly Regex PhoneFormat = new(@"^0\d{9,10}$", RegexOptions.Compiled);

    public async Task<IActionResult> Index(string? q, string status = "active", int page = 1)
    {
        var query = db.Customers.AsQueryable();
        if (status == "active") query = query.Where(c => c.IsActive);
        else if (status == "inactive") query = query.Where(c => !c.IsActive);

        if (!string.IsNullOrWhiteSpace(q))
        {
            q = q.Trim();
            query = query.Where(c => c.FullName.Contains(q) || c.Phone.Contains(q) ||
                                     (c.Email != null && c.Email.Contains(q)));
        }

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await query
            .OrderBy(c => c.FullName)
            .Skip((page - 1) * PageSize).Take(PageSize)
            .Select(c => new CustomerListItem
            {
                Id = c.Id,
                FullName = c.FullName,
                Phone = c.Phone,
                IsActive = c.IsActive,
                BirthDate = c.BirthDate,
                AssignedName = c.AssignedTo != null ? c.AssignedTo.FullName : null,
                VisitCount = c.Visits.Count,
                TotalSpent = c.Visits.Sum(v => (decimal?)v.Amount) ?? 0,
                LastVisit = c.Visits.Max(v => (DateTime?)v.VisitDate),
            })
            .ToListAsync();

        return View(new CustomerListVm
        {
            Items = items, Q = q, Status = status, Page = page, TotalPages = totalPages, Total = total,
        });
    }

    public async Task<IActionResult> Details(int id)
    {
        var customer = await db.Customers.Include(c => c.AssignedTo).FirstOrDefaultAsync(c => c.Id == id);
        if (customer is null) return NotFound();

        var visits = await db.Visits.Where(v => v.CustomerId == id)
            .OrderByDescending(v => v.VisitDate).ToListAsync();

        return View(new CustomerDetailVm
        {
            Customer = customer,
            Visits = visits,
            VisitCount = visits.Count,
            TotalSpent = visits.Sum(v => v.Amount),
            Tasks = await db.CareTasks.Include(t => t.AssignedTo).Where(t => t.CustomerId == id)
                .OrderByDescending(t => t.DueDate).Take(30).ToListAsync(),
            Feedbacks = await db.Feedbacks.Where(f => f.CustomerId == id)
                .OrderByDescending(f => f.CreatedAt).Take(30).ToListAsync(),
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        await LoadStaff();
        return View(new CustomerForm());
    }

    [HttpPost]
    public async Task<IActionResult> Create(CustomerForm f)
    {
        await ValidateAsync(f, 0);
        if (!ModelState.IsValid)
        {
            await LoadStaff();
            return View(f);
        }

        var c = new Customer { CreatedAt = DateTime.Now };
        Apply(c, f);
        db.Customers.Add(c);
        await db.SaveChangesAsync();

        TempData["Ok"] = "Đã thêm khách hàng";
        return RedirectToAction(nameof(Details), new { id = c.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        await LoadStaff();
        return View(new CustomerForm
        {
            Id = c.Id, FullName = c.FullName, Phone = c.Phone, Email = c.Email, Gender = c.Gender,
            BirthDate = c.BirthDate, Address = c.Address, Source = c.Source, Preferences = c.Preferences,
            Allergies = c.Allergies, Notes = c.Notes, AssignedToId = c.AssignedToId,
        });
    }

    [HttpPost]
    public async Task<IActionResult> Edit(int id, CustomerForm f)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();

        f.Id = id;
        await ValidateAsync(f, id);
        if (!ModelState.IsValid)
        {
            await LoadStaff();
            return View(f);
        }

        Apply(c, f);
        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã cập nhật thông tin khách hàng";
        return RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>Ngừng/kích hoạt chăm sóc. Không xóa khách để giữ lịch sử.</summary>
    [HttpPost]
    public async Task<IActionResult> ToggleActive(int id)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();

        c.IsActive = !c.IsActive;
        if (!c.IsActive)
        {
            // Ngừng chăm sóc thì hủy các việc đang chờ.
            var pending = await db.CareTasks
                .Where(t => t.CustomerId == id && t.Status == CareStatus.Pending).ToListAsync();
            foreach (var t in pending)
            {
                t.Status = CareStatus.Cancelled;
                t.Result = "Khách ngừng chăm sóc";
                t.CompletedAt = DateTime.Now;
            }
        }
        await db.SaveChangesAsync();
        TempData["Ok"] = c.IsActive ? "Đã kích hoạt lại khách hàng" : "Đã ngừng chăm sóc khách hàng";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> AddVisit(int customerId, DateTime? visitDate, decimal amount, int partySize, string? note)
    {
        var customer = await db.Customers.FindAsync(customerId);
        if (customer is null) return NotFound();

        var when = visitDate ?? DateTime.Now;
        string? error = null;
        if (when > DateTime.Now.AddHours(1)) error = "Ngày giờ ghé quán không được ở tương lai";
        else if (amount < 0 || amount > 1_000_000_000) error = "Số tiền không hợp lệ";
        else if (partySize < 1 || partySize > 200) error = "Số khách từ 1 đến 200";
        else if (note is { Length: > 500 }) error = "Ghi chú tối đa 500 ký tự";

        if (error is not null)
        {
            TempData["Err"] = error;
            return RedirectToAction(nameof(Details), new { id = customerId });
        }

        db.Visits.Add(new Visit
        {
            CustomerId = customerId, VisitDate = when, Amount = amount, PartySize = partySize,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        });

        // Khách đã quay lại thì việc "hỏi thăm khách lâu không quay lại" coi như xong.
        var followUps = await db.CareTasks
            .Where(t => t.CustomerId == customerId && t.Type == CareTypes.FollowUp && t.Status == CareStatus.Pending)
            .ToListAsync();
        foreach (var t in followUps)
        {
            t.Status = CareStatus.Done;
            t.Result = $"Khách đã quay lại quán ngày {when:dd/MM/yyyy}";
            t.CompletedAt = DateTime.Now;
        }

        await db.SaveChangesAsync();
        TempData["Ok"] = "Đã ghi nhận lượt ghé quán";
        return RedirectToAction(nameof(Details), new { id = customerId });
    }

    // ---- hỗ trợ ----

    async Task ValidateAsync(CustomerForm f, int id)
    {
        f.Phone = PhoneNoise.Replace(f.Phone ?? "", "");
        if (f.Phone.Length > 0)
        {
            if (!PhoneFormat.IsMatch(f.Phone))
                ModelState.AddModelError(nameof(f.Phone), "Số điện thoại không hợp lệ (bắt đầu bằng 0, gồm 10-11 số)");
            else if (await db.Customers.AnyAsync(c => c.Phone == f.Phone && c.Id != id))
                ModelState.AddModelError(nameof(f.Phone), "Số điện thoại này đã có trong danh sách khách hàng");
        }

        if (f.BirthDate > DateOnly.FromDateTime(DateTime.Today))
            ModelState.AddModelError(nameof(f.BirthDate), "Ngày sinh không được ở tương lai");
        if (!string.IsNullOrEmpty(f.Gender) && !Labels.Gender.ContainsKey(f.Gender))
            ModelState.AddModelError(nameof(f.Gender), "Giới tính không hợp lệ");
        if (!Labels.Source.ContainsKey(f.Source))
            ModelState.AddModelError(nameof(f.Source), "Nguồn khách không hợp lệ");
        if (f.AssignedToId is int staffId && !await db.Employees.AnyAsync(e => e.Id == staffId && e.IsActive))
            ModelState.AddModelError(nameof(f.AssignedToId), "Nhân viên phụ trách không hợp lệ");
    }

    static void Apply(Customer c, CustomerForm f)
    {
        c.FullName = f.FullName.Trim();
        c.Phone = f.Phone;
        c.Email = f.Email?.Trim();
        c.Gender = string.IsNullOrEmpty(f.Gender) ? null : f.Gender;
        c.BirthDate = f.BirthDate;
        c.Address = f.Address?.Trim();
        c.Source = f.Source;
        c.Preferences = f.Preferences?.Trim();
        c.Allergies = f.Allergies?.Trim();
        c.Notes = f.Notes?.Trim();
        c.AssignedToId = f.AssignedToId;
    }

    async Task LoadStaff() =>
        ViewBag.Staff = await db.Employees.Where(e => e.IsActive).OrderBy(e => e.FullName)
            .Select(e => new SelectListItem(e.FullName, e.Id.ToString())).ToListAsync();
}
