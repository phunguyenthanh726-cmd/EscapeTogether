# PROGRESS.md – Nhật ký tiến độ dự án Escape Together

## Trạng thái hiện tại
- **Giai đoạn hiện tại:** Phase 10 – Hoàn thiện kiến trúc 2 phiên bản tách biệt (**LAN Raw TCP** & **Internet WebSocket/HTTPS**)
- **Trạng thái chung:** Đã hoàn thành toàn bộ 2 phiên bản trong cùng Solution (`EscapeTogether.Server` bản LAN Raw TCP gốc và `EscapeTogether.InternetServer` bản Internet WebSocket/HTTPS sẵn sàng Render/Railway/Fly.io), kiểm thử tự động **27/27 Passed**, đóng gói và kiểm chứng thực thi thực tế cả `release/lan/` và `release/internet/`.
- **Cập nhật lần cuối:** 2026-12-12

## Môi trường thực tế đã kiểm tra
- **Hệ điều hành:** Windows 10/11 x64 (`10.0.26300`)
- **.NET SDK đã cài:** `8.0.428`, `10.0.401` (LTS), `11.0.101`
- **.NET Runtimes đã cài:** `Microsoft.NETCore.App 10.0.16`, `Microsoft.WindowsDesktop.App 10.0.16`
- **Git:** `2.55.0.windows.5` (nhánh cục bộ `main`, không tạo/push remote)

## Công việc đã hoàn thành (Verified Checkpoints)
- [x] **Phase 0:** Khởi tạo Git, `.gitignore`, `global.json`, `EscapeTogether.sln`, 4 project `.csproj`, `AGENTS.md`, `PROGRESS.md`, `docs/TASKS.md`.
- [x] **Phase 1:** `EscapeTogether.Shared` (ProtocolConstants, MessageTypes, MessageEnvelope, MessageFramer 4-byte Big-Endian 64KB, Enums, DTOs) + `TcpGameServer` + `ClientConnection` (SemaphoreSlim write lock) + `GameTcpClient`.
- [x] **Phase 2:** SQLite + EF Core 10 (`Users`, `Matches`, `MatchParticipants`), `AppDbContextFactory` (WAL mode + foreign keys + demo seed), `PasswordHasher` (PBKDF2-HMAC-SHA256, 16-byte random salt, 100.000 iterations, FixedTimeEquals), `InputValidator`, `RateLimiter`.
- [x] **Phase 3:** `RoomManager` & `GameRoom` (mã phòng 6 ký tự, giới hạn 2 người, chống race condition đồng thời, cô lập phòng, dọn phòng trống), Ready/Start guards, Room-scoped Real-time Chat.
- [x] **Phase 4 & 5:** `LabContentCatalog` & `GameSessionEngine` — đủ 19 đối tượng (9 Khu A Scientist, 10 Khu B Operator), 5 vật phẩm kho đồ, 7 câu đố hợp tác theo đồ thị `1→3→5`, `2→4→6`, `5+6→7`, cô lập manh mối, mở khóa liên phòng, gợi ý 3 cấp, đếm ngược `DeadlineUtc`, chốt kép P7, ghi kết quả SQLite đúng 1 lần, quay lại sảnh.
- [x] **Phase 6:** Tạo 6 ảnh nền/biểu trưng gốc (`assets/images/*.jpg`), 5 icon kho đồ PNG (`assets/images/icons/*.png`), 9 tệp âm thanh WAV gốc (`assets/audio/*.wav`), ứng dụng WPF Client Simple MVVM đầy đủ 16 màn hình & hộp thoại theo chủ đề Dark Mystery – Industrial Laboratory.
- [x] **Phase 7:** Viết và chạy thực tế 22 bài test tự động xUnit (**22/22 Passed**); kiểm chứng thực thi `Server.exe` với 2 TCP socket đăng nhập/tạo/vào phòng; chạy đồng thời 2 tiến trình `Client.exe`; chụp & kiểm tra trực quan ảnh chụp màn hình DPI-aware (`docs/screenshots/client_splash.png`, `docs/screenshots/client_login.png`).
- [x] **Phase 8:** Hoàn thiện toàn bộ tài liệu tiếng Việt: `README.md`, `docs/PRD.md`, `docs/GAME_DESIGN.md`, `docs/ARCHITECTURE.md`, `docs/NETWORK_PROTOCOL.md`, `docs/DATABASE.md`, `docs/UI_DESIGN.md`, `docs/TESTING.md`, `docs/ASSET_LICENSES.md`, `docs/LEARNING_GUIDE.md` (9 cấp độ), `docs/DEFENSE_GUIDE.md` (55 câu hỏi), `docs/REPORT.md` (20 mục), `docs/DEMO_SCRIPT.md`.
- [x] **Phase 9:** Tạo 6 script PowerShell (`scripts/*.ps1`), đóng gói bản Release Framework-Dependent và kiểm chứng thực thi thực tế.
- [x] **Phase 10 (2 Phiên bản LAN + Internet):** Tách giao diện `IClientConnection` + `RoomTimerCoordinator`; thêm `SessionToken` & `ResumeSessionRequest` (giữ chỗ Reconnect 45s cho bản Internet, giữ nguyên hủy tức thì cho bản LAN); xây dựng `EscapeTogether.InternetServer` (ASP.NET Core 10 WebSocket `/ws`, `/health`, `Dockerfile`, `render.yaml`, `fly.toml`, `railway.json`); thêm `GameWebSocketClient` + chuyển đổi LAN/Internet + đo Ping ms + tự động Reconnect trong `EscapeTogether.Client`; viết thêm 5 bài test WebSocket/Reconnect (**27/27 Passed**); xuất 2 bộ phát hành tách biệt `release/lan/` và `release/internet/` kèm [docs/INTERNET_DEPLOYMENT.md](docs/INTERNET_DEPLOYMENT.md).

## Kết quả Build, Test & Release thực tế
- **Debug Build (`dotnet build EscapeTogether.sln`):** Thành công toàn bộ 5 project — **0 Errors, 0 Warnings**.
- **Automated Tests (`dotnet test`):** **Passed: 27 / 27 | Failed: 0 | Skipped: 0** (22 LAN Raw TCP + 5 Internet WebSocket/Reconnect).
- **Release Publish (`release/lan/` & `release/internet/`):** Thành công — **0 Errors, 0 Warnings**; đã kiểm chứng thực thi trực tiếp cả `release/lan/` (Raw TCP Ping/Pong + Client `[LAN Raw TCP]`) và `release/internet/` (`/health` HTTP 200 + WebSocket Ping/Pong + Client `[Internet WSS]`).

## Giới hạn & Hạng mục chưa kiểm chứng thủ công
1. Chưa kiểm thử vật lý mạng LAN trên 2 máy tính riêng biệt (môi trường chỉ có 1 máy Windows; đã cung cấp checklist chi tiết trong `docs/TESTING.md`).
2. Chưa bấm chuột thủ công đi qua từng câu đố trên 2 cửa sổ WPF (toàn bộ 7 câu đố, kho đồ, gợi ý, thắng/thua/ngắt kết nối đã được xác thực tự động End-to-End qua TCP thật; 2 cửa sổ WPF đã được khởi chạy và kiểm tra hiển thị thực tế ở Splash & Login).
3. Raw TCP không bật TLS (chỉ dùng cho Localhost/LAN học thuật, không mở công khai ra Internet).
4. Không hỗ trợ kết nối lại (Reconnect) vào giữa trận khi đứt mạng — trận sẽ được hủy an toàn (`Aborted`).

## Tác vụ tiếp theo (dành cho sinh viên trước khi nộp)
- Tự chạy `.\scripts\demo-local.ps1` để chơi thử trọn vẹn 7 câu đố bằng chuột theo `docs/DEMO_SCRIPT.md`.
- Kiểm thử LAN trên 2 máy tính thật theo checklist ở `docs/TESTING.md`.
- Điền thông tin cá nhân vào trang bìa `docs/REPORT.md` và ôn tập 55 câu hỏi tại `docs/DEFENSE_GUIDE.md`.
