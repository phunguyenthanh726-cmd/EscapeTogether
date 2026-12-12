# Escape Together – The Forgotten Lab

> **Two rooms. Two players. One way out.**
>
> Đề tài môn **NT106 – Lập trình mạng căn bản**: *Xây dựng trò chơi giải đố phối hợp trực tuyến sử dụng mô hình Client–Server*.

![Màn hình Khởi động](docs/screenshots/client_splash.png)
![Màn hình Đăng nhập](docs/screenshots/client_login.png)

---

## 1. Giới thiệu dự án

**Escape Together – The Forgotten Lab** là trò chơi giải đố thoát phòng hợp tác bất đối xứng (*Asymmetric Co-op Escape Room*) 2D Point & Click dành cho **2 người chơi** kết nối qua mạng cục bộ (Localhost / LAN) bằng **Raw TCP Socket** trên nền tảng **.NET 10 LTS**.

Hai người chơi bị mắc kẹt trong hai căn phòng tách biệt của một phòng thí nghiệm ngầm sau sự cố phong tỏa khẩn cấp, với nguồn điện dự phòng chỉ còn **30 phút**:
- **Player A – Scientist (Khu A – Phòng Thí Nghiệm Sinh Học):** Sở hữu bản vẽ mạch điện, ký hiệu mẫu vật, bàn tổng hợp dung dịch, dao động ký và két bí mật.
- **Player B – Operator (Khu B – Phòng Điều Khiển An Ninh):** Sở hữu tủ cầu dao điện, bảng quy đổi ký hiệu, thiết bị an ninh, máy thu phát Radio và máy lưu trữ hồ sơ sự cố.

Không ai có đủ manh mối để tự thoát ra. Người chơi bắt buộc phải giao tiếp thời gian thực qua hệ thống **TCP Room Chat** để trao đổi dữ liệu, mở khóa thiết bị liên phòng (*Cross-room events*) và chinh phục trọn vẹn **7 câu đố hợp tác**.

---

## 2. Tính năng đã triển khai

- **2 Phiên bản tách biệt trong cùng Solution:**
  - **Phiên bản 1 — LAN / Local (Bản NT106 gốc):** `EscapeTogether.Server` dùng **Raw TCP Socket** (`TcpListener`, `TcpClient`, `NetworkStream`) + đóng khung Length-Prefixed JSON 4-byte Big-Endian (`MessageFramer`).
  - **Phiên bản 2 — Internet Edition:** `EscapeTogether.InternetServer` (ASP.NET Core 10 **WebSocket / HTTPS WSS**) kèm endpoint `/health`, tự giữ chỗ **Reconnect 45 giây** (`SessionToken`), Ping RTT (ms) và tệp cấu hình triển khai miễn phí lên **Render / Railway / Fly.io** (`Dockerfile`, `render.yaml`, `fly.toml`, `railway.json`). Xem chi tiết tại [docs/INTERNET_DEPLOYMENT.md](docs/INTERNET_DEPLOYMENT.md).
- **Giao thức đóng khung Length-Prefixed JSON:** Tiền tố độ dài 4 byte Big-Endian + Payload UTF-8 JSON (`MessageFramer`), xử lý trọn vẹn phân mảnh TCP (*fragmentation*), gộp gói (*coalescing*), giới hạn 64 KB và khóa ghi `SemaphoreSlim` chống xung đột luồng.
- **Kiến trúc Server-Authoritative:** Server là nguồn chân lý duy nhất cho danh tính, phòng chơi, vai trò, kho đồ, đáp án câu đố, điều kiện tiên quyết, thời gian đếm ngược (UTC Deadline), gợi ý và lưu kết quả.
- **Xác thực & Cơ sở dữ liệu SQLite (EF Core 10):** Đăng ký, đăng nhập, đăng xuất; băm mật khẩu bằng **PBKDF2-HMAC-SHA256** (salt ngẫu nhiên 16 byte, 100.000 vòng, so sánh hằng thời gian `FixedTimeEquals`); lưu bảng `Users`, `Matches`, `MatchParticipants`.
- **Phòng chờ Multiplayer & Chat thời gian thực:** Mã phòng 6 ký tự duy nhất, giới hạn cứng 2 người/phòng, chống race condition khi vào phòng đồng thời, cô lập tuyệt đối giữa nhiều phòng song song, tự động dọn phòng trống.
- **Trọn bộ 7 câu đố hợp tác & Kho đồ & Gợi ý 3 cấp:** Đầy đủ đồ thị phụ thuộc (`1→3→5`, `2→4→6`, `5+6→7`), thu thập/kiểm tra/sử dụng/tiêu hao vật phẩm, cơ chế chốt thoát hiểm kép đòi hỏi cả 2 người cùng tham gia.
- **Giao diện WPF Dark Mystery – Industrial Laboratory:** 16 màn hình & hộp thoại (Splash, Login, Register, Main Menu, Create/Join Room, Lobby, Scientist Room, Operator Room, Puzzle Dialogs, Inventory Inspection, Victory, Defeat, Match History, Settings, How to Play), tài nguyên hình ảnh và âm thanh WAV gốc, căn chỉnh hotspot chính xác theo tỷ lệ `16:9` trên cả `1366×768` và `1920×1080`.
- **Bộ kiểm thử tự động xUnit:** 27 test case kiểm thử thực tế trên kết nối TCP thật, WebSocket thật và SQLite thật (27/27 Passed).

---

## 3. Công nghệ sử dụng

| Thành phần | Công nghệ |
|---|---|
| Ngôn ngữ & Nền tảng | C# / .NET 10 LTS (`net10.0` & `net10.0-windows`) |
| Ứng dụng Client | WPF + XAML + Simple MVVM + WPF `MediaPlayer` |
| Ứng dụng Server | .NET 10 Console Application |
| Lập trình mạng | Raw TCP Socket (`TcpListener`, `TcpClient`, `NetworkStream`), `System.Text.Json` |
| Cơ sở dữ liệu | SQLite + Entity Framework Core 10 (`Microsoft.EntityFrameworkCore.Sqlite`) |
| Bảo mật mật khẩu | PBKDF2-HMAC-SHA256 (`Rfc2898DeriveBytes.Pbkdf2`) |
| Kiểm thử tự động | xUnit (`EscapeTogether.Tests`) |

---

## 4. Yêu cầu hệ thống

- Hệ điều hành: **Windows 10 / Windows 11 (x64)** (để chạy WPF Client).
- **.NET 10 SDK** (đã kiểm chứng trên `.NET SDK 10.0.401` / `11.0.101` và `Microsoft.WindowsDesktop.App 10.0.16`).
- Không yêu cầu cơ sở dữ liệu ngoài, Docker hay dịch vụ trả phí.

---

## 5. Cài đặt, Build và Kiểm thử

```powershell
# 1. Khôi phục gói NuGet và biên dịch toàn bộ Solution
.\scripts\build.ps1

# 2. Chạy toàn bộ 22 kiểm thử tự động xUnit
.\scripts\test.ps1
```

Hoặc chạy trực tiếp bằng .NET CLI:
```powershell
dotnet build EscapeTogether.sln
dotnet test EscapeTogether.sln
```

---

## 6. Hướng dẫn khởi chạy & Demo

### 6.1. Chạy Server độc lập
```powershell
.\scripts\start-server.ps1
# Hoặc tùy chỉnh cổng / thời gian trận:
.\scripts\start-server.ps1 -Port 5500 -DurationSeconds 1800
```
Server mặc định lắng nghe trên `0.0.0.0:5500`, tự động tạo file SQLite `escapetogether.db`, hiển thị cả địa chỉ `[Local]` và `[LAN]` IPv4, và khởi tạo sẵn 2 tài khoản demo cục bộ:
- `scientist_demo` / `DemoLab123`
- `operator_demo` / `DemoLab123`

> **Lưu ý bảo mật:** Hai tài khoản demo chỉ phục vụ thử nghiệm cục bộ/LAN học phần NT106. Truyền tải TCP thô không bật TLS nên **không** mở cổng công khai ra Internet.

### 6.2. Chạy Client độc lập
```powershell
.\scripts\start-client.ps1
```

### 6.3. Demo nhanh 2 Client trên cùng một máy (Local Demo)
```powershell
.\scripts\demo-local.ps1
```
Script sẽ tự động mở 1 cửa sổ Server và 2 cửa sổ Client độc lập kết nối tới `127.0.0.1:5500`.

### 6.4. Demo qua mạng LAN (2 máy tính cùng Wi-Fi/Router)
1. **Máy chủ (Host):** Chạy `.\scripts\start-server.ps1` và ghi lại địa chỉ `[LAN]` (ví dụ `192.168.1.140:5500`). Nếu Windows Defender Firewall hỏi quyền truy cập mạng Private, chọn **Allow access** cho cổng TCP `5500`.
2. **Máy Client 1 & Client 2:** Mở `EscapeTogether.Client.exe` → nhấn **⚙ Cài Đặt Server** → nhập IP LAN của máy chủ và cổng `5500` → nhấn **Lưu cài đặt**.
3. Đăng nhập 2 tài khoản khác nhau → 1 máy tạo phòng, chia sẻ mã 6 ký tự → máy kia tham gia → cả hai nhấn **Sẵn Sàng** → Chủ phòng nhấn **Bắt Đầu Trò Chơi**.

### 6.5. Chạy thử & Triển khai Phiên bản 2 (Internet WebSocket / Render / Railway / Fly.io)
```powershell
# Chạy thử Bản Internet ngay trên máy cục bộ (1 InternetServer :8080 + 2 Client WSS):
.\scripts\demo-internet-local.ps1
```
Để triển khai miễn phí lên **Render.com**, **Fly.io** hoặc **Railway.app** cho bạn bè chơi từ xa qua `wss://<domain>/ws`, xem hướng dẫn chi tiết từng bước tại [docs/INTERNET_DEPLOYMENT.md](docs/INTERNET_DEPLOYMENT.md).

### 6.6. Đóng gói đồng thời cả 2 bản Release
```powershell
.\scripts\publish.ps1
```
Xuất ra 2 bộ đóng gói hoàn toàn tách biệt:
- `release/lan/server/` & `release/lan/client/` (mặc định chế độ **LAN Raw TCP**, lưu cài đặt riêng `settings.lan.json`)
- `release/internet/server/` & `release/internet/client/` (mặc định chế độ **Internet WSS**, lưu cài đặt riêng `settings.internet.json`)

---

## 7. Cấu trúc tài liệu dự án

| Tài liệu | Nội dung |
|---|---|
| [AGENTS.md](AGENTS.md) | Ràng buộc kiến trúc, chuẩn code, bảo mật và quy trình phục hồi ngữ cảnh |
| [PROGRESS.md](PROGRESS.md) | Nhật ký tiến độ thực tế, kết quả build/test và trạng thái dự án |
| [docs/PRD.md](docs/PRD.md) | Đặc tả yêu cầu sản phẩm & Use Case |
| [docs/GAME_DESIGN.md](docs/GAME_DESIGN.md) | Cốt truyện, bản đồ 2 phòng, trọn bộ 7 câu đố, đáp án & hướng dẫn phá đảo |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Kiến trúc hệ thống, đa luồng, đồng bộ hóa & sơ đồ lớp |
| [docs/NETWORK_PROTOCOL.md](docs/NETWORK_PROTOCOL.md) | Giao thức Raw TCP, Framing 4-byte Big-Endian, danh mục gói tin & Sequence Diagrams |
| [docs/DATABASE.md](docs/DATABASE.md) | Lược đồ SQLite, ER Diagram, ràng buộc & chiến lược truy cập đa luồng |
| [docs/UI_DESIGN.md](docs/UI_DESIGN.md) | Hệ thống thiết kế Dark Mystery Industrial Lab & 16 màn hình WPF |
| [docs/TESTING.md](docs/TESTING.md) | Chiến lược kiểm thử, kết quả chạy 22 test tự động & checklist test LAN |
| [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md) | Danh mục nguồn gốc & bản quyền tài nguyên hình ảnh và âm thanh |
| [docs/LEARNING_GUIDE.md](docs/LEARNING_GUIDE.md) | Lộ trình Reverse Learning 9 cấp độ bám sát mã nguồn thực tế |
| [docs/DEFENSE_GUIDE.md](docs/DEFENSE_GUIDE.md) | Bộ 55 câu hỏi vấn đáp NT106 có đáp án chuẩn & bài tập thực hành |
| [docs/REPORT.md](docs/REPORT.md) | Bản thảo Báo cáo đồ án môn học NT106 (đủ 20 mục) |
| [docs/DEMO_SCRIPT.md](docs/DEMO_SCRIPT.md) | Kịch bản trình diễn trực tiếp trước hội đồng |
| [docs/INTERNET_DEPLOYMENT.md](docs/INTERNET_DEPLOYMENT.md) | So sánh 2 phiên bản & hướng dẫn deploy Bản Internet lên Render / Railway / Fly.io |

---

## 8. Xử lý sự cố thường gặp (Troubleshooting)

- **Client báo không kết nối được máy chủ:** Kiểm tra `EscapeTogether.Server` đã chạy chưa, kiểm tra đúng IP/Port trong mục Cài đặt (`127.0.0.1:5500` cho local), và kiểm tra tường lửa Windows nếu chơi qua LAN.
- **Không thể nhấn "Bắt Đầu Trò Chơi":** Cần đủ 2 người chơi trong phòng, **cả hai** đều nhấn **Sẵn Sàng**, và chỉ **Chủ phòng** mới có nút bắt đầu sáng lên.
- **Tài khoản báo đang đăng nhập ở phiên khác:** Đóng cửa sổ Client cũ hoặc đăng xuất trước khi đăng nhập lại cùng tài khoản đó.
- **Không nghe thấy âm thanh:** Kiểm tra nút âm lượng hoặc mục **Cài Đặt** xem tùy chọn *Mute* có đang bật không.
