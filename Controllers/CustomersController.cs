using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using QuanNhaLa.Data;
using QuanNhaLa.Helpers;
using QuanNhaLa.Models;
using QuanNhaLa.Services;

namespace QuanNhaLa.Controllers;

public class CustomersController(AppDbContext db, NotificationService notify) : Controller
{
    const int PageSize = 15;
    static readonly Regex PhoneNoise = new(@"[\s.\-()]", RegexOptions.Compiled);
    static readonly Regex PhoneFormat = new(@"^0\d{9,10}$", RegexOptions.Compiled);

    public async Task<IActionResult> Index(string? q, string status = "active", string tier = "all",
        string sort = "name", int? birthMonth = null, int page = 1)
    {
        var query = Filter(q, status, tier, birthMonth);

        var total = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var items = await SortBy(query, sort)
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
            Items = items, Q = q, Status = status, Tier = tier, Sort = sort, BirthMonth = birthMonth,
            Page = page, TotalPages = totalPages, Total = total,
        });
    }

    /// <summary>Xuất danh sách khách hàng theo đúng bộ lọc đang xem ra CSV (UTF-8, mở được bằng Excel).</summary>
    public async Task<IActionResult> Export(string? q, string status = "active", string tier = "all",
        string sort = "name", int? birthMonth = null)
    {
        var rows = new List<string[]>
        {
            new[] { "Họ tên", "Số điện thoại", "Email", "Giới tính", "Ngày sinh", "Địa chỉ", "Nguồn",
                    "Hạng", "Số lần ghé", "Tổng chi tiêu", "Ghé gần nhất", "Phụ trách", "Trạng thái" },
        };

        var items = await SortBy(Filter(q, status, tier, birthMonth), sort)
            .Select(c => new
            {
                c.FullName, c.Phone, c.Email, c.Gender, c.BirthDate, c.Address, c.Source, c.IsActive,
                Assigned = c.AssignedTo != null ? c.AssignedTo.FullName : null,
                Visits = c.Visits.Count,
                Spent = c.Visits.Sum(v => (decimal?)v.Amount) ?? 0,
                Last = c.Visits.Max(v => (DateTime?)v.VisitDate),
            })
            .ToListAsync();

        foreach (var c in items)
        {
            rows.Add(new[]
            {
                c.FullName, c.Phone, c.Email ?? "", c.Gender ?? "",
                c.BirthDate?.ToString("dd/MM/yyyy") ?? "",
                c.Address ?? "", Labels.SourceName(c.Source),
                CustomerTier.Of(c.Visits, c.Spent),
                c.Visits.ToString(), c.Spent.ToString("0.##"),
                c.Last?.ToString("dd/MM/yyyy") ?? "", c.Assigned ?? "",
                c.IsActive ? "Đang chăm sóc" : "Đã ngừng",
            });
        }

        return File(Csv.ToFileBytes(rows), "text/csv; charset=utf-8",
            $"khach-hang-{DateTime.Now:yyyyMMdd-HHmm}.csv");
    }

    [HttpGet]
    public IActionResult Import() => View(new CustomerImportVm());

    [HttpPost]
    public async Task<IActionResult> Import(IFormFile? file)
    {
        if (file is null || file.Length == 0)
        {
            ModelState.AddModelError("", "Vui lòng chọn tệp CSV");
            return View(new CustomerImportVm());
        }
        if (!Path.GetExtension(file.FileName).Equals(".csv", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError("", "Chỉ nhận tệp .csv");
            return View(new CustomerImportVm());
        }
        if (file.Length > 2 * 1024 * 1024)
        {
            ModelState.AddModelError("", "Tệp tối đa 2 MB");
            return View(new CustomerImportVm());
        }

        List<string[]> rows;
        using (var reader = new StreamReader(file.OpenReadStream(), System.Text.Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            rows = Csv.Parse(reader);

        // Bỏ dòng tiêu đề nếu có.
        var start = 0;
        if (rows.Count > 0 && rows[0].Length > 0 &&
            rows[0][0].Trim().Trim('"').ToLowerInvariant() is "họ tên" or "ho ten" or "tên" or "ten" or "name")
            start = 1;

        var result = new CustomerImportVm();
        var toAdd = new List<Customer>();
        var seenPhones = new HashSet<string>();
        var maxRows = 500;

        for (var i = start; i < rows.Count; i++)
        {
            var line = i + 1;
            var cells = rows[i].Select(x => x.Trim()).ToArray();
            if (cells.All(string.IsNullOrEmpty)) continue;
            if (toAdd.Count >= maxRows)
            {
                result.Errors.Add($"Dòng {line}: vượt quá {maxRows} dòng mỗi lần nhập, phần còn lại bị bỏ qua");
                break;
            }

            string Cell(int index) => index < cells.Length ? cells[index] : "";

            var name = Cell(0);
            var phone = PhoneNoise.Replace(Cell(1), "");
            string? error = null;

            if (string.IsNullOrEmpty(name)) error = "thiếu họ tên";
            else if (name.Length > 100) error = "họ tên quá 100 ký tự";
            else if (!PhoneFormat.IsMatch(phone)) error = "số điện thoại không hợp lệ (bắt đầu bằng 0, 10-11 số)";
            else if (seenPhones.Contains(phone) || await db.Customers.AnyAsync(c => c.Phone == phone))
                error = "số điện thoại đã có trong danh sách";
            else if (Cell(2).Length > 0 && !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(Cell(2)))
                error = "email không hợp lệ";

            DateOnly? birth = null;
            if (error is null && Cell(4).Length > 0)
            {
                if (!DateTime.TryParseExact(Cell(4), new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" },
                        null, System.Globalization.DateTimeStyles.None, out var birthDate))
                    error = "ngày sinh phải dạng dd/MM/yyyy";
                else if (birthDate.Date > DateTime.Today)
                    error = "ngày sinh không được ở tương lai";
                else birth = DateOnly.FromDateTime(birthDate);
            }

            var gender = Cell(3) switch
            {
                "" => null,
                "Nam" or "nam" => "Nam",
                "Nữ" or "nữ" or "Nu" or "nu" => "Nữ",
                "Khác" or "khac" => "Khác",
                _ => null,
            };
            if (error is null && Cell(3).Length > 0 && gender is null)
                error = "giới tính chỉ nhận Nam, Nữ hoặc Khác";

            var source = Labels.Source.FirstOrDefault(x =>
                x.Value.Equals(Cell(6), StringComparison.OrdinalIgnoreCase) ||
                x.Key.Equals(Cell(6), StringComparison.OrdinalIgnoreCase)).Key ?? "Other";
            if (error is null && Cell(6).Length > 0 && !(Labels.Source.ContainsKey(Cell(6)) ||
                Labels.Source.Values.Any(v => v.Equals(Cell(6), StringComparison.OrdinalIgnoreCase))))
                error = "nguồn khách không hợp lệ";

            if (error is not null)
            {
                result.Skipped++;
                if (result.Errors.Count < 50) result.Errors.Add($"Dòng {line}: {error}");
                continue;
            }

            seenPhones.Add(phone);
            toAdd.Add(new Customer
            {
                FullName = name,
                Phone = phone,
                Email = Cell(2).Length > 0 ? Cell(2) : null,
                Gender = gender,
                BirthDate = birth,
                Address = Cell(5).Length > 0 ? Cell(5) : null,
                Source = source,
                Preferences = Cell(7).Length > 0 ? Cell(7) : null,
                Allergies = Cell(8).Length > 0 ? Cell(8) : null,
                Notes = Cell(9).Length > 0 ? Cell(9) : null,
                CreatedAt = DateTime.Now,
            });
        }

        if (toAdd.Count > 0)
        {
            db.Customers.AddRange(toAdd);
            Audit.Log(db, User.GetEmployeeId(), "Nhập CSV", "Customer", 0,
                $"Thêm {toAdd.Count} khách từ tệp {file.FileName}, bỏ qua {result.Skipped} dòng lỗi");
            await db.SaveChangesAsync();
        }

        result.Imported = toAdd.Count;
        if (result.Imported > 0) TempData["Ok"] = $"Đã nhập {result.Imported} khách hàng";
        return View(result);
    }

    /// <summary>Tệp CSV mẫu để người dùng điền rồi nhập lại.</summary>
    [HttpGet]
    public IActionResult Template()
    {
        var rows = new List<string[]>
        {
            new[] { "Họ tên", "Số điện thoại", "Email", "Giới tính", "Ngày sinh", "Địa chỉ", "Nguồn",
                    "Sở thích", "Dị ứng", "Ghi chú" },
            new[] { "Nguyễn Văn Mẫu", "0901234567", "mau@example.com", "Nam", "15/08/1990",
                    "12 Lê Lợi, Q.1", "Facebook", "Bàn gần cửa sổ", "", "Khách quen buổi tối" },
        };
        return File(Csv.ToFileBytes(rows), "text/csv; charset=utf-8", "mau-nhap-khach-hang.csv");
    }

    // ---- truy vấn dùng chung cho danh sách và xuất CSV ----

    IQueryable<Customer> Filter(string? q, string status, string tier, int? birthMonth)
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

        query = tier switch
        {
            "vip" => query.Where(c => c.Visits.Count >= CustomerTier.VipVisits ||
                                      c.Visits.Sum(v => (decimal?)v.Amount) >= CustomerTier.VipSpent),
            "loyal" => query.Where(c => c.Visits.Count >= CustomerTier.LoyalVisits &&
                                        c.Visits.Count < CustomerTier.VipVisits &&
                                        c.Visits.Sum(v => (decimal?)v.Amount) < CustomerTier.VipSpent),
            "new" => query.Where(c => c.Visits.Count < CustomerTier.LoyalVisits &&
                                      c.Visits.Sum(v => (decimal?)v.Amount) < CustomerTier.VipSpent),
            _ => query,
        };

        if (birthMonth is >= 1 and <= 12)
            query = query.Where(c => c.BirthDate != null && c.BirthDate.Value.Month == birthMonth);

        return query;
    }

    static IQueryable<Customer> SortBy(IQueryable<Customer> query, string sort) => sort switch
    {
        "spent" => query.OrderByDescending(c => c.Visits.Sum(v => (decimal?)v.Amount) ?? 0).ThenBy(c => c.FullName),
        "visits" => query.OrderByDescending(c => c.Visits.Count).ThenBy(c => c.FullName),
        "lastvisit" => query.OrderByDescending(c => c.Visits.Max(v => (DateTime?)v.VisitDate)).ThenBy(c => c.FullName),
        "newest" => query.OrderByDescending(c => c.CreatedAt),
        _ => query.OrderBy(c => c.FullName),
    };

    public async Task<IActionResult> Details(int id)
    {
        var customer = await db.Customers.Include(c => c.AssignedTo).FirstOrDefaultAsync(c => c.Id == id);
        if (customer is null) return NotFound();

        var visits = await db.Visits.Where(v => v.CustomerId == id)
            .OrderByDescending(v => v.VisitDate).ToListAsync();

        var transactions = await db.LoyaltyTransactions.Where(t => t.CustomerId == id)
            .OrderByDescending(t => t.CreatedAt).Take(30).ToListAsync();

        return View(new CustomerDetailVm
        {
            Customer = customer,
            Visits = visits,
            VisitCount = visits.Count,
            TotalSpent = visits.Sum(v => v.Amount),
            Points = transactions.Sum(t => t.Points),
            LoyaltyTransactions = transactions,
            Vouchers = await db.Vouchers.Include(v => v.UsedByEmployee).Where(v => v.CustomerId == id)
                .OrderByDescending(v => v.IssuedAt).Take(30).ToListAsync(),
            Tasks = await db.CareTasks.Include(t => t.AssignedTo).Where(t => t.CustomerId == id)
                .OrderByDescending(t => t.DueDate).Take(30).ToListAsync(),
            Feedbacks = await db.Feedbacks.Where(f => f.CustomerId == id)
                .OrderByDescending(f => f.CreatedAt).Take(30).ToListAsync(),
            Audits = await db.AuditLogs.Include(a => a.Employee)
                .Where(a => a.Entity == "Customer" && a.EntityId == id)
                .OrderByDescending(a => a.CreatedAt).Take(30).ToListAsync(),
        });
    }

    // ---- Quản lý tài khoản khách hàng ----

    /// <summary>Danh sách tài khoản khách để khóa/mở và đặt lại mật khẩu.</summary>
    [Authorize(Roles = Roles.Manager)]
    [HttpGet]
    public async Task<IActionResult> Accounts(string? q, string status = "all", int page = 1)
    {
        const int pageSize = 20;
        q = q?.Trim();
        var all = db.Customers.Where(c => c.PasswordHash != null);

        var vm = new CustomerAccountListVm
        {
            Q = q,
            Status = status,
            AllCount = await all.CountAsync(),
            LockedCount = await all.CountAsync(c => c.AccountLocked),
            UnverifiedCount = await all.CountAsync(c => c.EmailVerifiedAt == null),
        };

        var query = all;
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(c => c.FullName.Contains(q) || c.Phone.Contains(q) ||
                                     (c.Email != null && c.Email.Contains(q)));
        query = status switch
        {
            "locked" => query.Where(c => c.AccountLocked),
            "unverified" => query.Where(c => c.EmailVerifiedAt == null),
            "active" => query.Where(c => !c.AccountLocked),
            _ => query,
        };
        if (status is not ("all" or "active" or "locked" or "unverified")) status = "all";

        vm.Total = await query.CountAsync();
        vm.TotalPages = Math.Max(1, (int)Math.Ceiling(vm.Total / (double)pageSize));
        page = Math.Clamp(page, 1, vm.TotalPages);
        vm.Page = page;
        vm.Items = await query.OrderBy(c => c.FullName)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new CustomerAccountItem
            {
                Id = c.Id,
                FullName = c.FullName,
                Phone = c.Phone,
                Email = c.Email,
                Username = c.Username,
                AccountLocked = c.AccountLocked,
                IsActive = c.IsActive,
                IsEmailVerified = c.EmailVerifiedAt != null,
                AccountCreatedAt = c.AccountCreatedAt,
            })
            .ToListAsync();
        return View(vm);
    }

    /// <summary>Nhân viên tạo tài khoản hộ khách (khách chưa tự đăng ký).</summary>
    [HttpPost]
    public async Task<IActionResult> CreateAccount(int id, string? password)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        if (c.HasAccount)
            return AccountBack(id, err: "Khách này đã có tài khoản");
        if (!c.IsActive)
            return AccountBack(id, err: "Khách đã ngừng chăm sóc, không thể tạo tài khoản");

        if (string.IsNullOrWhiteSpace(password) || password.Length < 6 || password.Length > 100)
            return AccountBack(id, err: "Mật khẩu phải từ 6 đến 100 ký tự");
        if (await db.Customers.AnyAsync(x => x.Id != id && x.Username == c.Phone))
            return AccountBack(id, err: "Số điện thoại này đã được dùng làm tên đăng nhập");

        c.Username = c.Phone;
        c.PasswordHash = PasswordHelper.Hash(password);
        c.AccountCreatedAt = DateTime.Now;
        c.AccountLocked = false;
        Audit.Log(db, User.GetEmployeeId(), "Tạo tài khoản khách", "Customer", c.Id, c.Username);
        await db.SaveChangesAsync();

        await notify.NotifyCustomerAsync(
            c.Id,
            "Tài khoản của bạn đã sẵn sàng",
            "Quán đã tạo tài khoản cho bạn. Dùng số điện thoại và mật khẩu quán cung cấp để đăng nhập, " +
            "sau đó nên đổi mật khẩu trong mục Hồ sơ.",
            "/CustomerPortal",
            NotificationKinds.System);

        return AccountBack(id, ok: $"Đã tạo tài khoản cho {c.FullName}");
    }

    /// <summary>Quản lý đặt lại mật khẩu cho tài khoản khách.</summary>
    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> ResetAccountPassword(int id, string? newPassword)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        if (!c.HasAccount)
            return AccountBack(id, err: "Khách này chưa có tài khoản");

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6 || newPassword.Length > 100)
            return AccountBack(id, err: "Mật khẩu mới phải từ 6 đến 100 ký tự");

        c.PasswordHash = PasswordHelper.Hash(newPassword);
        c.PasswordResetTokenHash = null;
        c.PasswordResetExpiresAt = null;
        Audit.Log(db, User.GetEmployeeId(), "Đặt lại mật khẩu khách", "Customer", c.Id, c.Username);
        await db.SaveChangesAsync();

        await notify.NotifyCustomerAsync(
            c.Id,
            "Mật khẩu đã được đặt lại",
            "Quán đã đặt lại mật khẩu tài khoản của bạn. Hãy liên hệ quán để nhận mật khẩu mới.",
            "/CustomerPortal",
            NotificationKinds.System);

        return AccountBack(id, ok: $"Đã đặt lại mật khẩu cho {c.FullName}. Hãy thông báo mật khẩu mới cho khách.");
    }

    /// <summary>Khóa/mở đăng nhập của tài khoản khách, không ảnh hưởng hồ sơ chăm sóc.</summary>
    [Authorize(Roles = Roles.Manager)]
    [HttpPost]
    public async Task<IActionResult> ToggleAccountLock(int id)
    {
        var c = await db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        if (!c.HasAccount)
            return AccountBack(id, err: "Khách này chưa có tài khoản");

        c.AccountLocked = !c.AccountLocked;
        Audit.Log(db, User.GetEmployeeId(), c.AccountLocked ? "Khóa tài khoản khách" : "Mở khóa tài khoản khách",
            "Customer", c.Id, c.Username);
        await db.SaveChangesAsync();
        return AccountBack(id, ok: c.AccountLocked
            ? "Đã khóa đăng nhập của tài khoản khách"
            : "Đã mở khóa đăng nhập của tài khoản khách");
    }

    IActionResult AccountBack(int id, string? ok = null, string? err = null)
    {
        if (ok is not null) TempData["Ok"] = ok;
        if (err is not null) TempData["Err"] = err;
        return RedirectToAction(nameof(Details), new { id });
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

        Audit.Log(db, User.GetEmployeeId(), "Thêm khách", "Customer", c.Id, $"{c.FullName} · {c.Phone}");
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

        var beforeStaff = c.AssignedToId is int oldStaff
            ? await db.Employees.Where(e => e.Id == oldStaff).Select(e => e.FullName).FirstOrDefaultAsync()
            : null;
        var afterStaff = f.AssignedToId is int newStaff
            ? await db.Employees.Where(e => e.Id == newStaff).Select(e => e.FullName).FirstOrDefaultAsync()
            : null;
        var diff = Audit.Diff(
            ("Họ tên", c.FullName, f.FullName.Trim()),
            ("Số điện thoại", c.Phone, f.Phone),
            ("Email", c.Email, f.Email?.Trim()),
            ("Giới tính", Labels.GenderName(c.Gender), Labels.GenderName(f.Gender)),
            ("Ngày sinh", c.BirthDate, f.BirthDate),
            ("Địa chỉ", c.Address, f.Address?.Trim()),
            ("Nguồn khách", Labels.SourceName(c.Source), Labels.SourceName(f.Source)),
            ("Sở thích", c.Preferences, f.Preferences?.Trim()),
            ("Dị ứng", c.Allergies, f.Allergies?.Trim()),
            ("Ghi chú", c.Notes, f.Notes?.Trim()),
            ("Nhân viên phụ trách", beforeStaff ?? "Chưa phân công", afterStaff ?? "Chưa phân công"));
        Apply(c, f);
        Audit.Log(db, User.GetEmployeeId(), "Sửa khách", "Customer", id, diff ?? "Không đổi gì");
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
        Audit.Log(db, User.GetEmployeeId(), c.IsActive ? "Kích hoạt khách" : "Ngừng chăm sóc", "Customer", id, c.FullName);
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

        var visit = new Visit
        {
            CustomerId = customerId, VisitDate = when, Amount = amount, PartySize = partySize,
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
        };
        db.Visits.Add(visit);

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

        // Tích điểm theo hóa đơn: 10.000 ₫ = 1 điểm.
        var points = Loyalty.PointsFor(amount);
        if (points > 0)
        {
            db.LoyaltyTransactions.Add(new LoyaltyTransaction
            {
                CustomerId = customerId,
                Points = points,
                Kind = PointKinds.Earn,
                Note = $"Tích điểm lượt ghé {when:dd/MM/yyyy HH:mm}",
                VisitId = visit.Id,
                CreatedAt = when,
            });
            await db.SaveChangesAsync();
        }

        Audit.Log(db, User.GetEmployeeId(), "Ghi lượt ghé", "Customer", customerId,
            $"{Fmt.Money(amount)} · {partySize} khách · {when:dd/MM/yyyy HH:mm}" +
            (points > 0 ? $" · +{points} điểm" : ""));
        await db.SaveChangesAsync();
        TempData["Ok"] = points > 0
            ? $"Đã ghi nhận lượt ghé, cộng {points} điểm tích lũy"
            : "Đã ghi nhận lượt ghé quán";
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
