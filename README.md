# IT-TMS — Hệ thống Quản lý Yêu cầu Hỗ trợ IT Nội bộ

Ứng dụng web tiếp nhận, điều phối và xử lý yêu cầu hỗ trợ kỹ thuật nội bộ, xây dựng trên **ASP.NET Core MVC (.NET 9)**, **SQLite (EF Core 9)** và **SignalR**. Thiết kế bám sát quy trình vận hành thực tế của bộ phận IT Helpdesk L1/L2 trong doanh nghiệp.

## Chức năng chính

- **Phân loại yêu cầu và tính mức ưu tiên:** Tách riêng **Sự cố** và **Yêu cầu dịch vụ**, tự động tính mức ưu tiên theo phạm vi ảnh hưởng và mức độ gấp. Trưởng nhóm IT có thể điều chỉnh lại phân loại và hệ thống sẽ tự tính lại thời hạn SLA kèm nhật ký thay đổi.
- **Theo dõi SLA theo giờ hành chính:** Tính thời hạn phản hồi đầu tiên và thời hạn xử lý dựa trên giờ làm việc Thứ 2 – Thứ 6 (`08:00–12:00` và `13:30–17:30`, UTC+7, 8 giờ làm việc/ngày). Khi kỹ thuật viên chuyển trạng thái sang **Chờ phản hồi**, đồng hồ SLA tạm dừng và tự động cộng bù khi tiếp tục xử lý.
- **Quy trình 7 trạng thái và chuyển cấp L2:** Hỗ trợ đầy đủ luồng `Mới tạo -> Đã phân công -> Đang xử lý -> Chờ phản hồi -> Đã giải quyết -> Đã đóng / Đã từ chối`. Kỹ thuật viên có thể chuyển cấp lên tuyến L2 kèm kết quả đã kiểm tra, hoặc đóng yêu cầu kèm mã nguyên nhân và hướng khắc phục.
- **Quản lý thiết bị IT:** Lưu hồ sơ máy tính, màn hình, máy in, thiết bị mạng (`Mã tài sản`, `Hostname`, `Địa chỉ IP`, `Vị trí`, `Người sử dụng`), gắn thiết bị trực tiếp vào yêu cầu hỗ trợ và tra cứu lịch sử sự cố theo từng thiết bị.
- **Kho hướng dẫn tự xử lý và quy trình nội bộ:** Hỗ trợ bài hướng dẫn công khai cho nhân viên và tài liệu kỹ thuật nội bộ cho đội IT. Tự động gợi ý bài hướng dẫn phù hợp ngay khi người dùng nhập tiêu đề yêu cầu, đồng thời cho phép chuyển yêu cầu đã xử lý xong thành bài hướng dẫn mới.
- **Trao đổi trực tiếp và tự động đóng yêu cầu:** Nhắn tin hai chiều theo thời gian thực qua SignalR, hỗ trợ ghi chú nội bộ ẩn với người gửi, phím tắt điều hướng nhanh `Ctrl+K` và dịch vụ nền tự động đóng các yêu cầu đã giải quyết quá `3` ngày chưa có phản hồi (`ItsmSettings:AutoCloseDays`).

## Cam kết thời gian xử lý (SLA)

Áp dụng trong khung giờ làm việc Thứ 2 – Thứ 6, `08:00–12:00` và `13:30–17:30` (UTC+7, nghỉ trưa `12:00–13:30`):

| Loại yêu cầu | Mức ưu tiên | Phản hồi đầu tiên | Thời hạn xử lý |
| :--- | :--- | :--- | :--- |
| Sự cố | Khẩn cấp | 15 phút | 1 giờ làm việc |
| Sự cố | Cao | 30 phút | 4 giờ làm việc |
| Sự cố | Trung bình | 2 giờ làm việc | 8 giờ làm việc |
| Sự cố | Thấp | 4 giờ làm việc | 24 giờ làm việc |
| Yêu cầu dịch vụ | Cao | 1 giờ làm việc | 8 giờ làm việc |
| Yêu cầu dịch vụ | Trung bình | 4 giờ làm việc | 16 giờ làm việc |
| Yêu cầu dịch vụ | Thấp | 4 giờ làm việc | 24 giờ làm việc |

## Cài đặt và chạy hệ thống

**Yêu cầu môi trường:** [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) (`9.0.x` trở lên).

```bash
dotnet restore
dotnet build ItTms.sln
dotnet test ItTms.sln
dotnet run --project src/ItTms
```

Mở trình duyệt tại `http://localhost:5050`. Khi khởi chạy lần đầu ở môi trường `Development` (hoặc đặt biến môi trường `ITTMS_SEED_DEMO=true`), hệ thống tự tạo cơ sở dữ liệu SQLite (`ittms.db`), chạy migration và nạp dữ liệu ban đầu gồm trạng thái, tài khoản, thiết bị và kho hướng dẫn mẫu. Ở môi trường Production/Docker, container chạy dưới quyền non-root với volume `/data` và không tự nạp tài khoản mẫu.

### Chạy bằng Docker

```bash
docker build -t it-tms .
docker run -d -p 5050:5050 --name it-tms it-tms
```

## Tài khoản khởi tạo môi trường phát triển

Khi chạy cục bộ lần đầu ở `Development` (hoặc bật `ITTMS_SEED_DEMO=true`), hệ thống tạo sẵn các tài khoản sau để kiểm thử phân quyền. **Cần đổi mật khẩu mặc định trước khi đưa vào vận hành thực tế:**

| Vai trò | Tên đăng nhập | Mật khẩu | Phạm vi sử dụng |
| :--- | :--- | :--- | :--- |
| Quản trị viên | `admin` | `Admin@123` | Quản lý tài khoản, phân quyền, lịch sử hoạt động, thiết bị |
| Trưởng nhóm IT | `leader` | `Leader@123` | Hàng đợi tiếp nhận, phân công, điều chuyển, theo dõi SLA, thiết bị, hướng dẫn |
| Kỹ thuật viên 1 | `staff1` | `Staff@123` | Xử lý yêu cầu được giao, tạm dừng SLA, chuyển cấp L2, viết hướng dẫn |
| Kỹ thuật viên 2 | `staff2` | `Staff@123` | Xử lý yêu cầu phần mềm/ứng dụng, viết hướng dẫn |
| Nhân viên 1 | `user1` | `User@123` | Gửi yêu cầu hỗ trợ, trao đổi trực tiếp, xác nhận đóng và đánh giá |
| Nhân viên 2 | `user2` | `User@123` | Gửi và theo dõi yêu cầu hỗ trợ cá nhân |

## Cấu trúc mã nguồn

```text
IT-TMS/
├── ItTms.sln
├── Dockerfile
├── src/ItTms/
│   ├── Controllers/      # Điều khiển luồng Ticket, Staff, Leader, Admin, Auth, Asset, KnowledgeBase
│   ├── Models/Entities/  # Thực thể Ticket, Asset, KnowledgeArticle, User, Comment, Feedback
│   ├── Models/Enums/     # Các enum nghiệp vụ và nhãn hiển thị tiếng Việt
│   ├── Models/States/    # Máy trạng thái 7 bước, chuyển cấp L2 và kiểm tra điều kiện đóng yêu cầu
│   ├── Services/         # Tính SLA giờ hành chính, tự đóng yêu cầu quá hạn, thông báo
│   ├── Hubs/             # SignalR hub cho trao đổi trực tiếp và thông báo
│   └── Data/             # DbContext, cấu hình EF Core, Migrations và khởi tạo dữ liệu ban đầu
└── tests/ItTms.Tests/    # Bộ test xUnit cho tính toán SLA, ma trận ưu tiên, trạng thái và tự đóng
```
