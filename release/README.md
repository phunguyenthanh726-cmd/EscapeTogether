# Hướng Dẫn 2 Bản Đóng Gói Phát Hành (Release)

Chạy `.\scripts\publish.ps1` sẽ tự động đóng gói **2 phiên bản tách biệt** tại thư mục `release/`:

## 1. Phiên bản 1 — LAN / Local (Bản NT106 Raw TCP gốc)
- **Server:** `release/lan/server/EscapeTogether.Server.exe` (Raw TCP Socket, mặc định cổng `5500`, bật sẵn tài khoản demo `scientist_demo` / `operator_demo`).
- **Client:** `release/lan/client/EscapeTogether.Client.exe` (kèm `edition.json` mặc định chế độ **LAN Raw TCP**, lưu cài đặt riêng vào `settings.lan.json`).
- **Cách chạy nhanh:**
  1. Chạy `release\lan\server\EscapeTogether.Server.exe`
  2. Mở 2 cửa sổ `release\lan\client\EscapeTogether.Client.exe`

## 2. Phiên bản 2 — Internet Edition (WebSocket / HTTPS WSS)
- **Server:** `release/internet/server/EscapeTogether.InternetServer.exe` (ASP.NET Core 10 WebSocket Server, cổng `8080`, endpoint `/ws`, health check `/health`, tự giữ chỗ Reconnect `45s`). Có thể deploy trực tiếp lên **Render / Railway / Fly.io** bằng `Dockerfile`, `render.yaml`, `fly.toml`, `railway.json` (xem chi tiết tại `docs/INTERNET_DEPLOYMENT.md`).
- **Client:** `release/internet/client/EscapeTogether.Client.exe` (kèm `edition.json` mặc định chế độ **Internet WSS**, lưu cài đặt riêng vào `settings.internet.json`, tự động Reconnect nếu rớt mạng giữa trận, hiển thị Ping ms).
- **Cách chạy nhanh cục bộ:** Chạy `.\scripts\demo-internet-local.ps1`.
- **Cách chơi qua Internet:** Gửi thư mục `release/internet/client/` cho bạn bè, vào **⚙ Cài Đặt Server** nhập `wss://<ten-mien-render-hoac-fly>/ws`.

## Loại bản đóng gói
- Mặc định là **Framework-Dependent** (gọn nhẹ, yêu cầu máy Windows x64 đã cài .NET 10 Runtime & .NET 10 Windows Desktop Runtime).
- Để đóng gói **Self-Contained** (chạy trên máy Windows chưa cài .NET), chạy `.\scripts\publish.ps1 -SelfContained`.
