using QuanNhaLa.Helpers;
using QuanNhaLa.Models;

namespace QuanNhaLa.Data;

public static class DbSeeder
{
    const string CatFood = "Chất lượng món ăn";
    const string CatSlow = "Phục vụ chậm";
    const string CatAmbience = "Không gian, âm thanh";
    const string CatOther = "Khác";
    const string ResApology = "Xin lỗi khách";
    const string ResFreeDish = "Tặng món / tặng phần ăn";
    const string ResReplace = "Đổi món khác";
    const string ResVoucher = "Giảm giá / tặng voucher";
    const string ResRefund = "Hoàn tiền";
    const string ResCoaching = "Nhắc nhở / đào tạo nhân viên";
    const string ResExplained = "Giải thích, khách đã thông cảm";
    const string ResNoted = "Ghi nhận, không cần xử lý thêm";

    public static void Seed(AppDbContext db, bool includeSample)
    {
        if (!db.Employees.Any())
        {
            // Mật khẩu mẫu 123456 chỉ dùng để thử. Đổi ngay khi đưa vào dùng thật.
            db.Employees.AddRange(
                new Employee { Username = "quanly", FullName = "Nguyễn Minh Quân", Role = Roles.Manager, Email = "quanly@quannhala.local", PasswordHash = PasswordHelper.Hash("123456") },
                new Employee { Username = "nhanvien1", FullName = "Trần Thu Hà", Role = Roles.Staff, Email = "nhanvien1@quannhala.local", PasswordHash = PasswordHelper.Hash("123456") },
                new Employee { Username = "nhanvien2", FullName = "Lê Hoàng Nam", Role = Roles.Staff, Email = "nhanvien2@quannhala.local", PasswordHash = PasswordHelper.Hash("123456") });
            db.SaveChanges();
        }
        else if (includeSample)
        {
            // Bổ sung email mẫu cho CSDL tạo trước khi có tính năng thông báo.
            foreach (var e in db.Employees.Where(x => x.Email == null).ToList())
                e.Email = e.Username + "@quannhala.local";
            db.SaveChanges();
        }

        // Danh mục mặc định (quản lý có thể thêm/sửa/ẩn trong mục Danh mục).
        if (!db.Dishes.Any())
        {
            foreach (var name in new[]
            {
                "Cá kho tộ", "Canh chua cá lóc", "Thịt kho trứng", "Gà nướng muối ớt", "Lẩu mắm", "Bò lúc lắc",
                "Rau muống xào tỏi", "Gỏi ngó sen tôm thịt", "Cơm chiên hải sản", "Đậu hũ sốt cà", "Chả giò",
                "Tôm rang me", "Sườn nướng", "Nước chanh dây", "Chè khúc bạch",
            })
                db.Dishes.Add(new Dish { Name = name });
            db.SaveChanges();
        }
        if (!db.IssueCategories.Any())
        {
            foreach (var name in new[] { CatFood, CatSlow, "Thái độ nhân viên", "Vệ sinh", "Giá cả / hóa đơn", CatAmbience, CatOther })
                db.IssueCategories.Add(new IssueCategory { Name = name });
            db.SaveChanges();
        }
        if (!db.ResolutionOptions.Any())
        {
            foreach (var name in new[]
            {
                ResApology, ResFreeDish, ResReplace, ResVoucher, ResRefund, ResCoaching, ResExplained, ResNoted,
            })
                db.ResolutionOptions.Add(new ResolutionOption { Name = name });
            db.SaveChanges();
        }

        // CSDL cũ có lượt ghé nhưng chưa có điểm: tích bù một lần.
        BackfillLoyalty(db);
        SeedDemoVouchers(db, includeSample);
        SeedDemoCustomerAccount(db, includeSample);

        if (!includeSample || db.Customers.Any()) return;

        var staff = db.Employees.Where(e => e.Role == Roles.Staff).OrderBy(e => e.Id).ToList();
        var manager = db.Employees.First(e => e.Role == Roles.Manager);
        var today = DateTime.Today;
        var rng = new Random(7);

        DateOnly Birth(int year, int month, int day) => new(year, month, day);
        DateOnly BirthIn(int days, int age) => DateOnly.FromDateTime(today.AddDays(days)).AddYears(-age);

        var data = new (string Name, string Phone, string Gender, DateOnly? Birth, string Source,
            string? Pref, string? Allergy, int Visits, int LastAgo)[]
        {
            ("Nguyễn Văn An", "0901234567", "Nam", Birth(1988, 5, 12), "Facebook", "Thích bàn gần cửa sổ", null, 5, 6),
            ("Trần Thị Bích", "0912345678", "Nữ", BirthIn(3, 32), "Zalo", "Hay đặt món chay", "Dị ứng hải sản", 3, 14),
            ("Lê Quốc Cường", "0923456789", "Nam", Birth(1975, 11, 2), "GoogleMaps", "Thường đi nhóm 8-10 người, thích phòng riêng", null, 14, 4),
            ("Phạm Thu Dung", "0934567890", "Nữ", Birth(1992, 8, 21), "Referral", null, "Không ăn được đậu phộng", 6, 9),
            ("Hoàng Minh Đức", "0945678901", "Nam", Birth(1985, 3, 30), "WalkIn", "Thích món cá kho", null, 2, 20),
            ("Vũ Ngọc Hà", "0956789012", "Nữ", BirthIn(10, 27), "Facebook", "Ít cay", null, 4, 11),
            ("Đặng Gia Hân", "0967890123", "Nữ", Birth(2000, 1, 15), "Zalo", null, null, 1, 3),
            ("Bùi Anh Khoa", "0978901234", "Nam", Birth(1990, 9, 9), "WalkIn", "Hay đi cùng gia đình có trẻ nhỏ", null, 4, 62),
            ("Ngô Thanh Lan", "0989012345", "Nữ", Birth(1983, 6, 18), "Referral", "Thích canh chua", null, 3, 75),
            ("Phan Quốc Minh", "0990123456", "Nam", Birth(1979, 12, 25), "GoogleMaps", null, null, 9, 8),
            ("Đỗ Mai Phương", "0902345678", "Nữ", Birth(1995, 4, 4), "Facebook", "Đặt bàn qua điện thoại trước 1 ngày", null, 2, 30),
            ("Lý Hoàng Sơn", "0913456789", "Nam", null, "WalkIn", null, null, 0, 0),
        };

        for (var i = 0; i < data.Length; i++)
        {
            var d = data[i];
            var c = new Customer
            {
                FullName = d.Name, Phone = d.Phone, Gender = d.Gender, BirthDate = d.Birth, Source = d.Source,
                Preferences = d.Pref, Allergies = d.Allergy,
                CreatedAt = today.AddDays(-(d.LastAgo + d.Visits * 15 + 5)),
                AssignedToId = staff[i % staff.Count].Id,
            };

            var date = today.AddDays(-d.LastAgo).AddHours(19);
            for (var v = 0; v < d.Visits; v++)
            {
                var factor = d.Visits >= 8 ? 3 : 1; // khách đi nhóm lớn chi nhiều hơn
                c.Visits.Add(new Visit
                {
                    VisitDate = date,
                    Amount = rng.Next(12, 60) * 10_000m * factor,
                    PartySize = rng.Next(2, 7),
                });
                date = date.AddDays(-rng.Next(10, 26));
            }
            db.Customers.Add(c);
        }
        db.SaveChanges();

        var an = db.Customers.First(c => c.Phone == "0901234567");
        var cuong = db.Customers.First(c => c.Phone == "0923456789");
        var bich = db.Customers.First(c => c.Phone == "0912345678");
        var dung = db.Customers.First(c => c.Phone == "0934567890");

        db.CareTasks.AddRange(
            new CareTask { CustomerId = cuong.Id, Type = CareTypes.ThankYou, Content = "Gọi cảm ơn anh Cường sau buổi tiệc công ty hôm trước, hỏi cảm nhận về phòng riêng", DueDate = today, AssignedToId = staff[0].Id },
            new CareTask { CustomerId = an.Id, Type = CareTypes.Promo, Content = "Nhắn Zalo mời anh An thử thực đơn món mới mùa này", DueDate = today.AddDays(-1), AssignedToId = staff[1].Id },
            new CareTask { CustomerId = dung.Id, Type = CareTypes.Other, Content = "Xác nhận lại lưu ý dị ứng đậu phộng trong hồ sơ", DueDate = today.AddDays(4), AssignedToId = staff[0].Id },
            new CareTask { CustomerId = bich.Id, Type = CareTypes.ThankYou, Content = "Hỏi thăm chị Bích sau lần ăn tuần trước", DueDate = today.AddDays(-6), Status = CareStatus.Done,
                Result = "Chị hài lòng, hẹn đặt bàn cuối tuần", AssignedToId = staff[0].Id, CompletedAt = today.AddDays(-6) });

        int DishIdOf(string name) => db.Dishes.First(d => d.Name == name).Id;
        int CatIdOf(string name) => db.IssueCategories.First(c => c.Name == name).Id;
        int ResIdOf(string name) => db.ResolutionOptions.First(r => r.Name == name).Id;

        var f1 = new Feedback
        {
            CustomerId = an.Id, Type = FeedbackTypes.Complaint, Channel = "Direct", Rating = 2,
            Content = "Món cá kho lên chậm hơn 40 phút, nhân viên chưa báo trước.",
            DishId = DishIdOf("Cá kho tộ"), CategoryId = CatIdOf(CatSlow),
            Status = FeedbackStatus.Processing, AssignedToId = staff[1].Id,
            CreatedAt = DateTime.Now.AddHours(-30), DueDate = DateTime.Now.AddHours(-6),
        };
        f1.Logs.Add(new FeedbackLog { EmployeeId = staff[0].Id, Action = "Tiếp nhận", Note = "Ghi nhận tại quầy", CreatedAt = DateTime.Now.AddHours(-30) });
        f1.Logs.Add(new FeedbackLog { EmployeeId = manager.Id, Action = "Phân công", Note = "Giao cho " + staff[1].FullName, CreatedAt = DateTime.Now.AddHours(-29) });

        var f2 = new Feedback
        {
            CustomerId = cuong.Id, Type = FeedbackTypes.Praise, Channel = "Zalo", Rating = 5,
            Content = "Phòng riêng sạch sẽ, nhân viên phục vụ nhiệt tình. Sẽ quay lại cùng đối tác.",
            CategoryId = CatIdOf(CatAmbience), ResolutionOptionId = ResIdOf(ResNoted), CustomerSatisfied = true,
            Status = FeedbackStatus.Resolved, AssignedToId = staff[0].Id, Resolution = "Đã cảm ơn khách và chuyển lời khen cho tổ phục vụ",
            CreatedAt = DateTime.Now.AddDays(-5), DueDate = DateTime.Now.AddDays(-2), ResolvedAt = DateTime.Now.AddDays(-4),
        };
        f2.Logs.Add(new FeedbackLog { EmployeeId = staff[0].Id, Action = "Tiếp nhận", CreatedAt = DateTime.Now.AddDays(-5) });
        f2.Logs.Add(new FeedbackLog { EmployeeId = staff[0].Id, Action = "Đã giải quyết", Note = "Đã cảm ơn và gửi voucher", CreatedAt = DateTime.Now.AddDays(-4) });

        var f3 = new Feedback
        {
            Type = FeedbackTypes.Suggestion, Channel = "Facebook",
            Content = "Quán nên có thêm ghế cho trẻ em và menu nhỏ cho bé.",
            CategoryId = CatIdOf(CatOther),
            Status = FeedbackStatus.New, CreatedAt = DateTime.Now.AddHours(-3), DueDate = DateTime.Now.AddDays(3).AddHours(-3),
        };
        f3.Logs.Add(new FeedbackLog { EmployeeId = staff[1].Id, Action = "Tiếp nhận", CreatedAt = DateTime.Now.AddHours(-3) });

        var lan = db.Customers.First(c => c.Phone == "0989012345");

        var f4 = new Feedback
        {
            CustomerId = dung.Id, Type = FeedbackTypes.Complaint, Channel = "Direct", Rating = 2,
            DishId = DishIdOf("Canh chua cá lóc"), CategoryId = CatIdOf(CatFood),
            Content = "Canh chua quá mặn, cá hơi tanh.",
            Status = FeedbackStatus.Closed, AssignedToId = staff[0].Id,
            ResolutionOptionId = ResIdOf(ResReplace), Compensation = 85_000m, CustomerSatisfied = true,
            Resolution = "Đổi nồi canh mới, bếp đã điều chỉnh lại khẩu vị và kiểm tra độ tươi của cá.",
            CreatedAt = DateTime.Now.AddDays(-12), DueDate = DateTime.Now.AddDays(-11), ResolvedAt = DateTime.Now.AddDays(-12).AddHours(2),
        };
        f4.Logs.Add(new FeedbackLog { EmployeeId = staff[0].Id, Action = "Tiếp nhận", CreatedAt = DateTime.Now.AddDays(-12) });
        f4.Logs.Add(new FeedbackLog { EmployeeId = staff[0].Id, Action = "Đã giải quyết", Note = "Đổi món khác · đền bù 85.000 ₫", CreatedAt = DateTime.Now.AddDays(-12).AddHours(2) });
        f4.Logs.Add(new FeedbackLog { EmployeeId = manager.Id, Action = "Đã đóng", CreatedAt = DateTime.Now.AddDays(-11) });

        var f5 = new Feedback
        {
            CustomerId = lan.Id, Type = FeedbackTypes.Complaint, Channel = "Phone", Rating = 2,
            DishId = DishIdOf("Cá kho tộ"), CategoryId = CatIdOf(CatFood),
            Content = "Cá kho tộ lần này nhạt, thịt cá bị khô.",
            Status = FeedbackStatus.Resolved, AssignedToId = staff[1].Id,
            ResolutionOptionId = ResIdOf(ResVoucher), Compensation = 100_000m,
            Resolution = "Xin lỗi qua điện thoại, tặng voucher 100.000 ₫ cho lần ghé sau. Đã báo bếp trưởng.",
            CreatedAt = DateTime.Now.AddDays(-3), DueDate = DateTime.Now.AddDays(-2), ResolvedAt = DateTime.Now.AddDays(-3).AddHours(5),
        };
        f5.Logs.Add(new FeedbackLog { EmployeeId = staff[1].Id, Action = "Tiếp nhận", CreatedAt = DateTime.Now.AddDays(-3) });
        f5.Logs.Add(new FeedbackLog { EmployeeId = staff[1].Id, Action = "Đã giải quyết", Note = "Giảm giá / tặng voucher · đền bù 100.000 ₫", CreatedAt = DateTime.Now.AddDays(-3).AddHours(5) });

        db.Feedbacks.AddRange(f1, f2, f3, f4, f5);
        db.SaveChanges();

        BackfillLoyalty(db);
        SeedDemoVouchers(db, includeSample);
    }

    /// <summary>Tạo tài khoản khách mẫu để thử khu vực khách hàng (mật khẩu 123456).</summary>
    static void SeedDemoCustomerAccount(AppDbContext db, bool includeSample)
    {
        if (!includeSample) return;
        var an = db.Customers.FirstOrDefault(c => c.Phone == "0901234567");
        if (an is null || an.PasswordHash is not null) return;

        an.Username = an.Phone;
        an.PasswordHash = PasswordHelper.Hash("123456");
        an.AccountCreatedAt = DateTime.Now;
        db.SaveChanges();
    }

    /// <summary>Tích điểm cho các lượt ghé có trước khi bật tính năng (chỉ chạy một lần).</summary>
    static void BackfillLoyalty(AppDbContext db)
    {
        if (db.LoyaltyTransactions.Any()) return;

        var visits = db.Visits
            .OrderBy(v => v.VisitDate)
            .Select(v => new { v.Id, v.CustomerId, v.VisitDate, v.Amount })
            .ToList();
        foreach (var v in visits)
        {
            var points = Loyalty.PointsFor(v.Amount);
            if (points <= 0) continue;
            db.LoyaltyTransactions.Add(new LoyaltyTransaction
            {
                CustomerId = v.CustomerId,
                Points = points,
                Kind = PointKinds.Earn,
                Note = $"Tích bù lượt ghé {v.VisitDate:dd/MM/yyyy}",
                VisitId = v.Id,
                CreatedAt = v.VisitDate,
            });
        }
        db.SaveChanges();
    }

    /// <summary>Voucher mẫu để thấy ngay màn hình ưu đãi khi chạy dữ liệu demo.</summary>
    static void SeedDemoVouchers(AppDbContext db, bool includeSample)
    {
        if (!includeSample || db.Vouchers.Any()) return;
        var an = db.Customers.FirstOrDefault(c => c.Phone == "0901234567");
        var cuong = db.Customers.FirstOrDefault(c => c.Phone == "0923456789");
        if (an is null || cuong is null) return;

        var staffId = db.Employees.Where(e => e.Role == Roles.Staff).Select(e => (int?)e.Id).FirstOrDefault();
        db.Vouchers.AddRange(
            new Voucher
            {
                CustomerId = an.Id, Code = Loyalty.NewCode(), Title = "Voucher khách quen 10%",
                DiscountType = DiscountTypes.Percent, Value = 10, MinSpend = 200_000m,
                Source = VoucherSources.Manual, ExpiresAt = DateTime.Today.AddDays(45),
                Note = "Quản lý phát cho khách thân thiết",
            },
            new Voucher
            {
                CustomerId = cuong.Id, Code = Loyalty.NewCode(), Title = "Giảm 100.000 ₫ cho tiệc nhóm",
                DiscountType = DiscountTypes.Amount, Value = 100_000m, MinSpend = 500_000m,
                Source = VoucherSources.Feedback, ExpiresAt = DateTime.Today.AddDays(20),
                Note = "Đền bù sau phản hồi phục vụ",
            },
            new Voucher
            {
                CustomerId = an.Id, Code = Loyalty.NewCode(), Title = "Voucher đã dùng 50.000 ₫",
                DiscountType = DiscountTypes.Amount, Value = 50_000m,
                Status = VoucherStatus.Used, Source = VoucherSources.Points,
                IssuedAt = DateTime.Today.AddDays(-30), ExpiresAt = DateTime.Today.AddDays(60),
                UsedAt = DateTime.Today.AddDays(-5), UsedByEmployeeId = staffId,
                Note = "Khách đã dùng khi ghé quán",
            });
        db.SaveChanges();
    }
}
