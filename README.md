# Quán Nhà Lá - Quản lý chăm sóc khách hàng

Web ASP.NET Core MVC (.NET 10) + SQL Server (EF Core) cho một quán ăn.

## Tính năng

- **Khách hàng**: thêm/sửa/tìm kiếm, sở thích, dị ứng, nhân viên phụ trách, ngừng/kích hoạt (không xóa cứng).
  Danh sách lọc được theo **trạng thái, hạng khách, tháng sinh** và sắp xếp theo **tên, chi tiêu, số lần ghé,
  lần ghé gần nhất, mới thêm**.
- **Lịch sử ghé quán**: ghi số tiền, số khách; tự tính số lần ghé, tổng chi tiêu và hạng
  (Mới / Thân thiết từ 4 lần / VIP từ 10 lần hoặc 5.000.000 ₫).
- **Nhập / xuất CSV**:
  - Xuất danh sách khách hàng **theo đúng bộ lọc đang xem** (UTF-8 có BOM, mở trực tiếp bằng Excel).
  - Xuất số liệu **thống kê phản hồi** ra CSV.
  - Nhập khách hàng từ CSV (tối đa 500 dòng, 2 MB mỗi lần), có **tệp mẫu** để tải về. Dòng lỗi bị bỏ qua
    và được liệt kê kèm số dòng; các dòng hợp lệ vẫn được thêm.
- **Công việc chăm sóc**: tab Cần làm / Sắp tới / Của tôi / Đã xử lý; hoàn thành (bắt buộc ghi kết quả) hoặc hủy (bắt buộc ghi lý do).
  Tự sinh việc **chúc mừng sinh nhật** (trước 7 ngày) và **hỏi thăm khách quá 45 ngày chưa quay lại**
  (chạy lúc khởi động, mỗi 6 giờ, hoặc quản lý bấm "Sinh việc tự động"; không sinh trùng).
- **Phản hồi/khiếu nại**: ghi nhận kèm **món liên quan** và **nhóm vấn đề** (chất lượng món, phục vụ chậm, thái độ, vệ sinh...).
  Có tab **Đánh giá** riêng cho các phản hồi khen ngợi, hiển thị **số sao 1–5** (chấm bằng nút sao khi ghi nhận).
  Danh sách có **phân trang** và xem chi tiết từng phản hồi.
  Luồng: tiếp nhận → phân công → đang xử lý → đã giải quyết → đóng, có lịch sử từng bước.
  Khi giải quyết bắt buộc chọn **hướng giải quyết** (danh sách do quản lý tự thêm/sửa, mặc định có xin lỗi, tặng món, đổi món, voucher, hoàn tiền, nhắc nhở nhân viên...),
  ghi giá trị đền bù và khách có hài lòng không. Khiếu nại hạn 24 giờ, loại khác 3 ngày; cảnh báo quá hạn.
- **Danh mục (Quản lý)**: thêm, đổi tên, ẩn/hiện **món ăn**, **nhóm vấn đề** và **hướng giải quyết khiếu nại**. Mục đã ẩn không còn để chọn nhưng phản hồi cũ giữ nguyên.
- **Thống kê phản hồi** (`/Feedbacks/Stats`): khiếu nại theo nhóm vấn đề, món bị phản ánh nhiều nhất, hướng giải quyết,
  thời gian xử lý trung bình, tỷ lệ khách hài lòng, tổng tiền đền bù.
- **Nhật ký thay đổi** (`/Audit`, chỉ quản lý): ai đã thêm/sửa/khóa khách hàng, nhân viên, phản hồi, danh mục...,
  lọc theo loại dữ liệu và từ khóa. Mỗi khách hàng cũng có tab **Nhật ký** riêng trong trang chi tiết.
- **Tổng quan**: số liệu chính, doanh thu 6 tháng, top khách, sinh nhật sắp tới, việc của tôi, phản hồi cần xử lý.
- **Phân quyền**: Quản lý (thêm/sửa nhân viên, khóa/mở khóa, đặt lại mật khẩu, phân công phản hồi, xem nhật ký)
  và Nhân viên. Không thể tự khóa tài khoản hoặc tự hạ quyền của chính mình; luôn phải còn ít nhất một quản lý đang hoạt động.
- **Trang lỗi thân thiện** cho 404, 403, 400 và 500 thay vì trang trắng.

## Bảo mật

- Mật khẩu băm PBKDF2-SHA256 có muối; mọi form POST có anti-forgery; mọi trang yêu cầu đăng nhập.
- **Chặn dò mật khẩu**: sai 5 lần liên tiếp theo *tên đăng nhập + IP* thì khóa 15 phút (đếm trong bộ nhớ,
  khởi động lại ứng dụng sẽ reset).
- **Bắt đổi mật khẩu lần đầu**: tài khoản mới tạo hoặc vừa được quản lý đặt lại mật khẩu phải đổi mật khẩu
  trước khi dùng các trang khác.
- Cookie đăng nhập `HttpOnly`, `SameSite=Lax`; ở production mặc định chỉ gửi qua HTTPS
  (đặt `Security:SecureCookie=false` nếu chạy HTTP nội bộ, ví dụ Docker Compose).
- Nhân viên bị khóa sẽ bị đăng xuất ở request kế tiếp.

## Chạy thử

Cần: .NET SDK 10 và SQL Server (Express cũng được).

1. Sửa chuỗi kết nối trong `appsettings.json` (mặc định `localhost\SQLEXPRESS`, đăng nhập Windows).
   SQL Server đăng nhập bằng tài khoản/mật khẩu, ví dụ:
   `Server=localhost;Database=QuanNhaLaDB;User Id=app;Password=...;TrustServerCertificate=True`
   (nên lưu bằng `dotnet user-secrets set "ConnectionStrings:DefaultConnection" "..."` thay vì ghi vào file).
2. Chạy:
   ```
   dotnet run
   ```
   Lần đầu ứng dụng **tự tạo CSDL `QuanNhaLaDB` bằng EF Migrations** và nạp dữ liệu mẫu,
   rồi mở http://localhost:5100.

### Chạy bằng Docker Compose

Cần Docker Engine/Desktop đang chạy. Tạo `.env` từ `.env.example` rồi:

```
docker compose up --build
```

Mở http://localhost:5100. SQL Server chạy trong container riêng (cổng ngoài `14333`), dữ liệu lưu ở volume
`mssql-data`. Ứng dụng tự áp dụng migration và nạp dữ liệu mẫu khi khởi động. Muốn tắt dữ liệu mẫu,
đặt `SeedSampleData: "false"` trong `docker-compose.yml`.

## Tài khoản mẫu (mật khẩu `123456`)

| Tên đăng nhập | Vai trò |
|---|---|
| `quanly` | Quản lý |
| `nhanvien1`, `nhanvien2` | Nhân viên |

**Đổi mật khẩu ngay khi dùng thật**, và đặt `"SeedSampleData": false` trong `appsettings.json`
để không nạp khách hàng mẫu (3 tài khoản trên vẫn được tạo khi CSDL chưa có nhân viên nào).

## Kiểm thử

```
dotnet test
```

53 test xUnit cho phân hạng khách, sinh nhật (kể cả 29/2), hiển thị sao, tính quá hạn phản hồi,
nhãn tiếng Việt, bộ đọc/ghi CSV (dấu phẩy, ngoặc kép, xuống dòng, BOM) và bộ chặn dò mật khẩu.
Test không cần SQL Server.

## Ghi chú kỹ thuật

- CSDL được quản lý bằng **EF Migrations** (`Migrations/`), tự chạy `Migrate()` lúc khởi động.
  Khi sửa entity:
  ```
  dotnet ef migrations add TenMigration
  ```
  Nếu CSDL được tạo bởi bản rất cũ dùng `EnsureCreated()` (không có bảng `__EFMigrationsHistory`),
  hãy xóa CSDL `QuanNhaLaDB` một lần rồi chạy lại; ứng dụng sẽ báo rõ nếu không nâng cấp được.
- Giao diện dùng Bootstrap và Bootstrap Icons qua CDN nên cần Internet khi mở trang.

## Cấu trúc

```
Controllers/  Account, Home, Customers, CareTasks, Feedbacks, Employees, Catalog, Audit
Models/       Entities, ViewModels, Constants (mã trạng thái + nhãn tiếng Việt)
Data/         AppDbContext, AppDbContextFactory (cho dotnet ef), DbSeeder
Migrations/   Lịch sử thay đổi CSDL
Services/     CareTaskGenerator (sinh việc), CareJobService (job nền)
Helpers/      PasswordHelper, LoginThrottle, Audit, Csv, hạng khách, định dạng tiền/ngày
Views/        Razor
tests/        QuanNhaLa.Tests (xUnit)
Dockerfile, docker-compose.yml, .env.example
```
