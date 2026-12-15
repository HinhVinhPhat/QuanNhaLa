# Quán Nhà Lá - Quản lý chăm sóc khách hàng

Web ASP.NET Core MVC (.NET 10) + SQL Server (EF Core) cho một quán ăn.

## Tính năng

- **Khách hàng**: thêm/sửa/tìm kiếm, sở thích, dị ứng, nhân viên phụ trách, ngừng/kích hoạt (không xóa cứng).
  Danh sách lọc được theo **trạng thái, hạng khách, tháng sinh** và sắp xếp theo **tên, chi tiêu, số lần ghé,
  lần ghé gần nhất, mới thêm**.
- **Lịch sử ghé quán**: ghi số tiền, số khách; tự tính số lần ghé, tổng chi tiêu và hạng
  (Mới / Thân thiết từ 4 lần / VIP từ 10 lần hoặc 5.000.000 ₫).
- **Tích điểm & ưu đãi**: cứ 10.000 ₫ chi tiêu được 1 điểm; đổi 100 điểm lấy voucher 50.000 ₫.
  Quản lý phát voucher tay (số tiền hoặc %), hủy voucher, nhân viên đánh dấu đã dùng.
  Voucher sinh nhật 10% tự phát mỗi khách mỗi năm; danh sách voucher lọc theo trạng thái và tìm theo mã/khách.
  Trang chi tiết khách có tab **Điểm & ưu đãi** với lịch sử cộng/trừ điểm.
- **Chiến dịch ưu đãi** (`/Campaigns`, chỉ quản lý): lọc tệp khách theo **hạng, số ngày chưa ghé, có tài khoản,
  đang có voucher dùng được**, xem trước danh sách người nhận rồi phát voucher cho cả tệp trong một lần (tối đa 1.000 khách).
  Chi tiết chiến dịch theo dõi số đã phát, số đã dùng, tỷ lệ dùng và giá trị đã dùng; khách có tài khoản nhận thông báo ưu đãi mới.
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
  Khi phản hồi được giải quyết, khách có tài khoản nhận thông báo kèm liên kết để **tự chấm điểm xử lý 1–5 sao (CSAT)**
  và góp ý thêm; điểm thấp được báo cho quản lý và hiển thị trong chi tiết phản hồi.
- **Danh mục (Quản lý)**: thêm, đổi tên, ẩn/hiện **món ăn**, **nhóm vấn đề** và **hướng giải quyết khiếu nại**. Mục đã ẩn không còn để chọn nhưng phản hồi cũ giữ nguyên.
- **Thống kê phản hồi** (`/Feedbacks/Stats`): khiếu nại theo nhóm vấn đề, món bị phản ánh nhiều nhất, hướng giải quyết,
  thời gian xử lý trung bình, tỷ lệ khách hài lòng, tổng tiền đền bù, **điểm CSAT trung bình và phân bố 1–5 sao** khách tự chấm.
- **Báo cáo doanh thu** (`/Reports`, chỉ quản lý): chọn khoảng ngày, nhóm theo ngày/tháng; so sánh doanh thu,
  lượt ghé, khách duy nhất, hóa đơn trung bình với kỳ trước cùng độ dài; top khách hàng, doanh thu theo nguồn khách,
  hạng khách và nhân viên phụ trách; biểu đồ **Chart.js** và **xuất CSV**.
- **Thông báo tự động**: chuông thông báo trên thanh menu kèm số chưa đọc. Tự nhắc phản hồi quá hạn, việc chăm sóc
  đến hạn, sinh nhật trong 3 ngày tới, voucher sắp hết hạn; báo khi có phản hồi mới hoặc được phân công.
  Chống trùng theo từng việc/ngày; gửi thêm **email SMTP** nếu cấu hình `Email:*` (chưa cấu hình thì chỉ ghi log,
  thông báo trong ứng dụng vẫn hoạt động). Nhân viên có trường email nhận thông báo.
- **Thông báo cho khách hàng**: khách có tài khoản nhận thông báo trong khu vực `/CustomerPortal` khi phản hồi được
  giải quyết, khi được phát voucher mới, khi voucher sắp hết hạn và khi tài khoản được tạo/đặt lại mật khẩu.
  Khách xem danh sách, đánh dấu đã đọc từng thông báo hoặc tất cả; số chưa đọc hiện trên chuông ở thanh menu.
- **Nhật ký thay đổi** (`/Audit`, chỉ quản lý): ai đã thêm/sửa/khóa khách hàng, nhân viên, phản hồi, danh mục...,
  lọc theo loại dữ liệu và từ khóa. Khi sửa khách/nhân viên, nhật ký ghi rõ **giá trị trước → sau** của từng trường thay đổi.
  Mỗi khách hàng cũng có tab **Nhật ký** riêng trong trang chi tiết.
- **Khôi phục dữ liệu** (`/Recycle`, chỉ quản lý): xem và khôi phục khách đã ngừng chăm sóc, mở khóa lại tài khoản nhân viên
  đã bị khóa; thao tác khôi phục được ghi nhật ký (dữ liệu không bị xóa cứng).
- **Tài khoản khách hàng** (`/CustomerPortal`): khách tự đăng ký bằng số điện thoại + mật khẩu, đăng nhập để xem
  điểm tích lũy, hạng khách, lịch sử ghé, voucher còn dùng được và **gửi phản hồi** trực tiếp vào hàng đợi của quán
  (tự tạo thông báo cho quản lý, khiếu nại hạn 24 giờ). Khách tự cập nhật hồ sơ, đổi mật khẩu, **quên mật khẩu**
  qua email, **xác minh email**, tự **đổi 100 điểm lấy voucher** và gửi lại email xác minh. Hồ sơ đã có do quán tạo
  chỉ được liên kết khi email trùng; tài khoản khách chỉ truy cập được khu vực khách hàng.
- **Quản lý tài khoản khách** (`/Customers/Accounts`, chỉ quản lý): danh sách tài khoản khách, lọc theo đang hoạt động /
  đang khóa / email chưa xác minh. Nhân viên có thể tạo tài khoản hộ (mật khẩu ban đầu do quán đặt); quản lý có thể
  đặt lại mật khẩu hoặc khóa/mở đăng nhập mà không ảnh hưởng hồ sơ chăm sóc. Mọi thao tác đều ghi nhật ký.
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
- **Xác thực hai lớp (2FA)** cho quản lý: TOTP 6 số (Google/Microsoft Authenticator) kèm mã QR, 8 mã dự phòng
  dùng một lần (lưu dạng băm). Sau khi đúng mật khẩu, quản lý phải nhập mã ở bước thứ hai mới được cấp cookie đăng nhập.
- **Quản lý phiên đăng nhập** (`/Account/Sessions`): mỗi lần đăng nhập tạo một phiên (thiết bị, IP, thời điểm).
  Người dùng thu hồi phiên của mình hoặc tất cả thiết bị khác; quản lý xem được phiên của mọi nhân viên và thu hồi.
  Phiên bị thu hồi mất hiệu lực ngay ở request kế tiếp.
- Nhân viên bị khóa hoặc phiên bị thu hồi sẽ bị đăng xuất ở request kế tiếp.
- Tài khoản khách hàng dùng chung cơ chế cookie nhưng bị **giới hạn trong `/CustomerPortal`**; mọi trang quản trị
  đều chặn và chuyển khách về trang chủ khu vực khách hàng. Đăng nhập khách cũng bị chặn dò mật khẩu như nhân viên.
- **Khóa tài khoản khách** tách riêng khỏi trạng thái chăm sóc: khóa đăng nhập không làm mất lịch sử, điểm hay voucher.
  Phiên đang mở bị đăng xuất ngay ở request kế tiếp; tài khoản đang khóa không xin được liên kết đặt lại mật khẩu.
- **Khôi phục mật khẩu khách**: mã đặt lại ngẫu nhiên 256-bit, CSDL chỉ lưu bản băm, hết hạn sau 30 phút và bị xóa
  sau khi dùng. Yêu cầu quên mật khẩu luôn trả lời chung để không dò được số điện thoại/email; có chặn thử quá nhiều lần.
- **Xác minh email**: mã xác minh cũng lưu dạng băm, hết hạn sau 2 ngày; đổi email trong hồ sơ sẽ hủy trạng thái xác minh
  và gửi lại liên kết mới (liên kết cũ mất hiệu lực).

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

### Gửi email thông báo (tuỳ chọn)

Thông báo trong ứng dụng luôn hoạt động. Muốn gửi thêm email, đặt các khóa `Email:SmtpHost`, `Email:SmtpPort`,
`Email:UseSsl`, `Email:UserName`, `Email:Password`, `Email:From`, `Email:FromName` bằng user-secrets
hoặc biến môi trường (`Email__SmtpHost`, `Email__UserName`...). Chưa cấu hình SMTP thì ứng dụng chỉ ghi log,
không báo lỗi. Ở môi trường **Development**, nếu chưa có SMTP thì trang khách hàng hiện thêm liên kết xác minh /
đặt lại mật khẩu ngay trên màn hình để tiện thử; production không bao giờ hiện liên kết này.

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
| `0901234567` (khách mẫu Nguyễn Văn An) | Khách hàng |

**Đổi mật khẩu ngay khi dùng thật**, và đặt `"SeedSampleData": false` trong `appsettings.json`
để không nạp khách hàng mẫu (3 tài khoản trên vẫn được tạo khi CSDL chưa có nhân viên nào).

## Kiểm thử

```
dotnet test
```

73 test xUnit cho phân hạng khách, sinh nhật (kể cả 29/2), hiển thị sao, tính quá hạn phản hồi,
nhãn tiếng Việt, bộ đọc/ghi CSV (dấu phẩy, ngoặc kép, xuống dòng, BOM), bộ chặn dò mật khẩu,
quy tắc tích điểm/đổi điểm/voucher, **lọc tệp khách chiến dịch ưu đãi**, nhật ký trước → sau và mã dự phòng 2FA dùng một lần.
Test không cần SQL Server.

## Ghi chú kỹ thuật

- CSDL được quản lý bằng **EF Migrations** (`Migrations/`), tự chạy `Migrate()` lúc khởi động.
  Khi sửa entity:
  ```
  dotnet ef migrations add TenMigration
  ```
  Nếu CSDL được tạo bởi bản rất cũ dùng `EnsureCreated()` (không có bảng `__EFMigrationsHistory`),
  hãy xóa CSDL `QuanNhaLaDB` một lần rồi chạy lại; ứng dụng sẽ báo rõ nếu không nâng cấp được.
- Giao diện dùng **Tailwind CSS** (Play CDN, cấu hình trong `Views/Shared/_Layout.cshtml`), **Alpine.js** cho menu/tab
  và **Bootstrap Icons** qua CDN, nên cần Internet khi mở trang. Bảng dữ liệu dùng lớp `qnl-table` trong `wwwroot/css/site.css`.

## Cấu trúc

```
Controllers/  Account, Home, Customers, CareTasks, Feedbacks, Employees, Catalog, Audit, Vouchers, Campaigns, Reports, Notifications, Recycle
Models/       Entities, ViewModels, Constants (mã trạng thái + nhãn tiếng Việt)
Data/         AppDbContext, AppDbContextFactory (cho dotnet ef), DbSeeder
Migrations/   Lịch sử thay đổi CSDL
Services/     CareTaskGenerator, CareJobService, NotificationService/Generator, EmailSender (job nền)
Helpers/      PasswordHelper, LoginThrottle, Audit, Csv, Loyalty, TwoFactor (TOTP), hạng khách, định dạng tiền/ngày
Views/        Razor
tests/        QuanNhaLa.Tests (xUnit)
Dockerfile, docker-compose.yml, .env.example
```
