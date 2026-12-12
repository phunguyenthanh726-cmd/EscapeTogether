# INTERNET_DEPLOYMENT.md – Hướng Dẫn 2 Phiên Bản & Triển Khai Bản Internet (Render / Railway / Fly.io)

Dự án **Escape Together – The Forgotten Lab** cung cấp **2 phiên bản tách biệt dùng chung lõi Game Engine & Giao diện WPF** trong cùng 1 Solution `EscapeTogether.sln`:

---

## 1. So Sánh 2 Phiên Bản

| Tiêu chí | Phiên bản 1 – LAN / Local (Bản NT106 gốc) | Phiên bản 2 – Internet Edition |
|---|---|---|
| **Server Project** | `src/EscapeTogether.Server` | `src/EscapeTogether.InternetServer` (ASP.NET Core 10) |
| **Giao thức truyền tải** | **Raw TCP Socket** (`TcpListener` / `TcpClient` / `NetworkStream` + 4-byte Big-Endian `MessageFramer`) | **WebSocket over HTTPS (`wss://`)** qua `ClientWebSocket` / ASP.NET Core WebSockets |
| **Mã hóa đường truyền** | Không (chỉ chạy Localhost / LAN tin cậy) | **TLS/HTTPS tự động** do reverse proxy của Render / Railway / Fly.io cấp |
| **Hành vi rớt mạng trong trận** | Hủy trận an toàn ngay (`Aborted`) | **Giữ chỗ 45 giây (`DisconnectGraceSeconds=45`)** + Client tự động kết nối lại bằng `SessionToken` (`ResumeSessionRequest`) |
| **Giữ kết nối & Đo Ping** | `Ping`/`Pong` | `KeepAliveInterval=20s` + Ping định kỳ 15s + hiển thị độ trễ **RTT (ms)** trên HUD |
| **Tài khoản demo mặc định** | Bật sẵn (`scientist_demo` / `operator_demo`) | **Tắt mặc định trên Internet** (`SEED_DEMO_ACCOUNTS=false`) để bảo mật; người chơi tự Đăng ký |
| **Health Check Cloud** | Không | `GET /health` trả HTTP 200 JSON |
| **Thư mục đóng gói Release** | `release/lan/server/` & `release/lan/client/` | `release/internet/server/` & `release/internet/client/` |
| **Tệp cấu hình tách biệt** | `settings.lan.json` (tự động qua `edition.json`) | `settings.internet.json` (tự động qua `edition.json`) |

---

## 2. Chạy Thử Bản Internet Ngay Trên Máy Cục Bộ (Trước Khi Deploy Cloud)

```powershell
.\scripts\demo-internet-local.ps1
```
Hoặc chạy thủ công:
```powershell
.\scripts\start-internet-server.ps1 -Port 8080 -SeedDemo
```
Kiểm tra máy chủ hoạt động bằng trình duyệt tại `http://127.0.0.1:8080/health`, sau đó mở `release\internet\client\EscapeTogether.Client.exe` (mặc định đã trỏ sẵn `ws://127.0.0.1:8080/ws`).

---

## 3. Triển Khai Miễn Phí Lên Internet (Chọn 1 trong 3 nền tảng)

Toàn bộ cấu hình đóng gói đã có sẵn ngay tại thư mục gốc repository:
- `Dockerfile` (Multi-stage .NET 10 Linux container)
- `render.yaml` (Render.com Blueprint)
- `fly.toml` (Fly.io – region `sin` Singapore độ trễ thấp nhất về Việt Nam)
- `railway.json` (Railway.app)

### Cách 1: Deploy lên **Render.com** (Dễ nhất, gói Free không cần thẻ tín dụng)
1. Đẩy mã nguồn lên một repository GitHub của bạn (Public hoặc Private).
2. Đăng nhập [https://render.com](https://render.com) → chọn **New +** → **Blueprint** (hoặc **Web Service** → chọn **Docker**).
3. Kết nối repository GitHub vừa tạo; Render sẽ tự đọc `render.yaml` và `Dockerfile`!
4. Sau khoảng 2–3 phút build, bạn nhận được URL HTTPS, ví dụ:
   `https://escape-together-internet.onrender.com`
5. Kiểm tra trình duyệt mở `https://escape-together-internet.onrender.com/health` thấy `"status": "ok"`.
6. **Gửi cho bạn bè chơi qua Internet:**
   - Gửi thư mục `release/internet/client/` (chạy `EscapeTogether.Client.exe`).
   - Vào **⚙ Cài Đặt Server** → chọn **Internet (WebSocket WSS)** → nhập:
     `wss://escape-together-internet.onrender.com/ws`
     *(hoặc dán thẳng `https://escape-together-internet.onrender.com`, Client sẽ tự chuyển đổi sang `wss://.../ws`!)*
   - Nhấn **Lưu cài đặt** → Đăng ký tài khoản mới → Tạo phòng & gửi mã 6 ký tự cho bạn bè ở bất kỳ đâu trên Internet!

> **Lưu ý với Render Free Tier:** Dịch vụ miễn phí của Render tự ngủ sau 15 phút không có truy cập và mất ~30–50 giây để đánh thức lần đầu (SQLite ở `/tmp` sẽ reset khi container ngủ/khởi động lại). Khi kết nối lần đầu, nếu thấy báo timeout hãy đợi ~20 giây rồi nhấn Đăng nhập lại.

### Cách 2: Deploy lên **Fly.io** (Giữ bền vững SQLite Volume + Ping cực thấp tại Singapore)
1. Cài đặt `flyctl` và đăng nhập `fly auth login`.
2. Chạy 3 lệnh tại thư mục gốc dự án:
   ```powershell
   fly launch --no-deploy --copy-config
   fly volumes create escape_data --region sin --size 1
   fly deploy
   ```
3. Địa chỉ chơi qua Internet của bạn sẽ là: `wss://<ten-app-cua-ban>.fly.dev/ws` (đã có ổ đĩa `/data` lưu bền vững `escapetogether-internet.db`!).

### Cách 3: Deploy lên **Railway.app**
1. Đăng nhập [https://railway.app](https://railway.app) → **New Project** → **Deploy from GitHub repo**.
2. Railway tự nhận diện `railway.json` và `Dockerfile`.
3. Vào mục **Settings → Networking → Generate Domain** để lấy tên miền HTTPS, và có thể gắn **Volume** mount vào `/data` để lưu lịch sử SQLite lâu dài.
4. Kết nối từ Client bằng `wss://<your-railway-domain>/ws`.

---

## 4. Biến Môi Trường Hỗ Trợ Trên `EscapeTogether.InternetServer`

| Biến môi trường | Giá trị mặc định | Ý nghĩa |
|---|---|---|
| `PORT` | `8080` | Cổng HTTP/WebSocket (Render/Railway/Fly.io tự động cấp) |
| `DATABASE_PATH` | `escapetogether-internet.db` | Đường dẫn tệp SQLite (nên trỏ vào `/data/...` khi có Volume) |
| `DISCONNECT_GRACE_SECONDS` | `45` | Thời gian (giây) giữ chỗ cho người chơi rớt mạng giữa trận để tự Reconnect |
| `GAME_DURATION_SECONDS` | `1800` | Thời lượng đếm ngược trận đấu (mặc định 30 phút) |
| `SEED_DEMO_ACCOUNTS` | `false` | Đặt `true` chỉ khi muốn tạo sẵn tài khoản demo thử nghiệm |
| `MAX_CONNECTIONS` | `200` | Giới hạn số kết nối WebSocket đồng thời tối đa |
