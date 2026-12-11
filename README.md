# Quán Nhà Lá - Quản lý chăm sóc khách hàng

Web ASP.NET Core MVC (.NET 10) + SQL Server (EF Core) cho một quán ăn.

## Tính năng

- **Khách hàng**: thêm/sửa/tìm kiếm, sở thích, dị ứng, nhân viên phụ trách, ngừng/kích hoạt (không xóa cứng).
- **Lịch sử ghé quán**: ghi số tiền, số khách; tự tính số lần ghé, tổng chi tiêu và hạng
  (Mới / Thân thiết từ 4 lần / VIP từ 10 lần hoặc 5.000.000 ₫).
- **Công việc chăm sóc**: tab Cần làm / Sắp tới / Của tôi / Đã xử lý; hoàn thành (bắt buộc ghi kết quả) hoặc hủy (bắt buộc ghi lý do).
  Tự sinh việc **chúc mừng sinh nhật** (trước 7 ngày) và **hỏi thăm khách quá 45 ngày chưa quay lại**
  (chạy lúc khởi động, mỗi 6 giờ, hoặc quản lý bấm "Sinh việc tự động"; không sinh trùng).
- **Phản hồi/khiếu nại**: ghi nhận kèm **món liên quan** và **nhóm vấn đề** (chất lượng món, phục vụ chậm, thái độ, vệ sinh...).
  Có tab **Đánh giá** riêng cho các phản hồi khen ngợi, hiển thị **số sao 1–5** (chấm bằng nút sao khi ghi nhận).
  Luồng: tiếp nhận → phân công → đang xử lý → đã giải quyết → đóng, có lịch sử từng bước.
  Khi giải quyết bắt buộc chọn **hướng giải quyết** (danh sách do quản lý tự thêm/sửa, mặc định có xin lỗi, tặng món, đổi món, voucher, hoàn tiền, nhắc nhở nhân viên...),
  ghi giá trị đền bù và khách có hài lòng không. Khiếu nại hạn 24 giờ, loại khác 3 ngày; cảnh báo quá hạn.
- **Danh mục (Quản lý)**: thêm, đổi tên, ẩn/hiện **món ăn**, **nhóm vấn đề** và **hướng giải quyết khiếu nại**. Mục đã ẩn không còn để chọn nhưng phản hồi cũ giữ nguyên.
- **Thống kê phản hồi** (`/Feedbacks/Stats`): khiếu nại theo nhóm vấn đề, món bị phản ánh nhiều nhất, hướng giải quyết,
  thời gian xử lý trung bình, tỷ lệ khách hài lòng, tổng tiền đền bù.
- **Tổng quan**: số liệu chính, doanh thu 6 tháng, top khách, sinh nhật sắp tới, việc của tôi, phản hồi cần xử lý.
- **Phân quyền**: Quản lý (thêm nhân viên, khóa/mở khóa, đặt lại mật khẩu, phân công phản hồi) và Nhân viên.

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
   Lần đầu ứng dụng **tự tạo CSDL `QuanNhaLaDB`** và nạp dữ liệu mẫu, rồi mở http://localhost:5100.

## Tài khoản mẫu (mật khẩu `123456`)

| Tên đăng nhập | Vai trò |
|---|---|
| `quanly` | Quản lý |
| `nhanvien1`, `nhanvien2` | Nhân viên |

**Đổi mật khẩu ngay khi dùng thật**, và đặt `"SeedSampleData": false` trong `appsettings.json`
để không nạp khách hàng mẫu (3 tài khoản trên vẫn được tạo khi CSDL chưa có nhân viên nào).

## Ghi chú kỹ thuật

- Nếu đã chạy bản trước: cấu trúc bảng Feedback đã đổi và có thêm bảng Dishes, IssueCategories, ResolutionOptions, nên **xóa CSDL `QuanNhaLaDB`** (SSMS: chuột phải → Delete) rồi chạy lại. Ứng dụng sẽ kiểm tra và báo rõ bảng nào còn thiếu nếu bạn quên bước này.

- CSDL tạo bằng `EnsureCreated()` cho gọn. Khi cần sửa cấu trúc bảng sau này, chuyển sang EF Migrations:
  `dotnet ef migrations add Init` rồi thay `EnsureCreated()` bằng `Migrate()` trong `Program.cs`.
- Mật khẩu băm PBKDF2-SHA256 có muối; cookie đăng nhập; mọi form POST có anti-forgery; mọi trang yêu cầu đăng nhập.
- Nhân viên bị khóa sẽ bị đăng xuất ở request kế tiếp.
- Giao diện dùng Bootstrap và Bootstrap Icons qua CDN nên cần Internet khi mở trang.

## Cấu trúc

```
Controllers/  Account, Home, Customers, CareTasks, Feedbacks, Employees, Catalog
Models/       Entities, ViewModels, Constants (mã trạng thái + nhãn tiếng Việt)
Data/         AppDbContext, DbSeeder, SchemaCheck (báo lỗi rõ khi CSDL cũ)
Services/     CareTaskGenerator (sinh việc), CareJobService (job nền)
Helpers/      PasswordHelper, hạng khách, định dạng tiền/ngày
Views/        Razor
```
