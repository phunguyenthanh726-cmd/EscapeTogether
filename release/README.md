# Hướng Dẫn Bản Đóng Gói Phát Hành (Release)

Thư mục này chứa bản biên dịch phát hành của **Escape Together – The Forgotten Lab** được tạo bởi `scripts/publish.ps1`.

## Loại bản đóng gói
- **Mặc định:** **Framework-Dependent (`win-x64`, Release)** — dung lượng gọn nhẹ, yêu cầu máy chạy Windows x64 đã cài **.NET 10 Runtime** và **.NET 10 Windows Desktop Runtime** (cho WPF Client).
- **Tùy chọn độc lập hoàn toàn:** Chạy `.\scripts\publish.ps1 -SelfContained` để đóng gói kèm toàn bộ .NET 10 Runtime nếu cần mang sang máy tính chưa cài .NET.

## Cấu trúc sau khi chạy `scripts/publish.ps1`
- `release/server/EscapeTogether.Server.exe` — Máy chủ Authoritative TCP (tự tạo `escapetogether.db` tại thư mục làm việc khi khởi chạy).
- `release/client/EscapeTogether.Client.exe` — Ứng dụng trò chơi WPF kèm toàn bộ thư mục `assets/images/` và `assets/audio/`.

## Cách khởi chạy nhanh bản Release
1. Mở terminal tại `release/server/` và chạy:
   ```powershell
   .\EscapeTogether.Server.exe --port 5500
   ```
2. Mở 2 cửa sổ `release/client/EscapeTogether.Client.exe` (trên cùng máy hoặc trên 2 máy trong cùng mạng LAN — vào **⚙ Cài Đặt Server** để nhập IP LAN của máy chủ).
3. Dùng tài khoản demo (`scientist_demo` / `DemoLab123` và `operator_demo` / `DemoLab123`) hoặc tự đăng ký tài khoản mới.

> Lưu ý Git: Các tệp nhị phân tạo ra trong `release/server/` và `release/client/` được bỏ qua trong `.gitignore` để không làm phình kích thước kho mã nguồn; bạn luôn có thể tái tạo trong vài giây bằng `.\scripts\publish.ps1`.
