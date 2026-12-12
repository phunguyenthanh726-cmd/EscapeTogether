# DEMO_SCRIPT.md – Kịch Bản Trình Diễn Trực Tiếp (Live Demo Script)

Thời lượng trình diễn gợi ý: **5 – 7 phút** (trên 1 máy với 2 cửa sổ Client, hoặc trên 2 máy tính qua LAN).

---

## Chuẩn Bị Trước Khi Vào Phòng Bảo Vệ (2 phút)
1. Kiểm tra đã build sạch: chạy `.\scripts\test.ps1` xác nhận `22/22 Passed`.
2. Mở sẵn cửa sổ PowerShell tại thư mục gốc `EscapeTogether`.
3. Chuẩn bị sẵn tờ ghi chú nhanh đáp án 7 câu đố bên dưới để không bị chậm khi demo:
   - **P1 (Scientist):** `4179`
   - **P2 (Operator):** Nhặt Cầu chì 30A → Lắp vào Tủ Cầu Dao → `A=ON, B=OFF, C=ON, D=ON` (`1011`)
   - **P3 (Scientist):** Nhặt Ống Azure (B3) ở Tủ Mẫu → Lắp vào Bàn Hóa Chất → `B3-R1-Y4`
   - **P4 (Operator):** `HELIX-1984-X9`
   - **P5 (Operator):** `108.5-DELTA` → Nhận Chip Alpha (`OMEGA-72`)
   - **P6 (Operator + Scientist):** Operator nhặt Thẻ #09 → Quẹt lên Máy Hồ Sơ Sự Cố → Scientist nhập `NOVA-C09-0314` → Nhận Mô-đun Beta (`SIGMA-48`)
   - **P7 (Cả 2):** Scientist nhập `OMEGA-72` (Chốt A) + Operator nhập `SIGMA-48` (Chốt B) ⇒ **CHIẾN THẮNG!**

---

## Kịch Bản Từng Bước (Step-by-Step)

### Bước 1 – Khởi chạy Server & Quan sát Log (0:30)
- Chạy `.\scripts\demo-local.ps1` (hoặc mở Server bằng `.\scripts\start-server.ps1` rồi mở 2 Client).
- **Lời dẫn:** *"Đây là Server viết bằng Raw TCP Socket (`TcpListener`) trên .NET 10, lắng nghe cổng 5500, tự động tạo SQLite và hiển thị cả IP Local lẫn IP LAN. Server cũng khởi tạo 2 tài khoản demo cục bộ."*
- Xếp 2 cửa sổ Client nằm cạnh nhau (trái: Scientist, phải: Operator) và để lộ cửa sổ Console Server phía dưới.

### Bước 2 – Xác Thực & Phòng Chờ Multiplayer (0:45)
- **Client Trái:** Đăng nhập `scientist_demo` / `DemoLab123` → Nhấn **Tạo Phòng** → Copy mã phòng 6 ký tự (ví dụ `K7M4P2`).
- **Client Phải:** Đăng nhập `operator_demo` / `DemoLab123` → Nhấn **Tham Gia Phòng** → Nhập mã phòng → Vào sảnh.
- **Nhấn mạnh cho hội đồng:** Chỉ sang Log Server thấy `[TCP] Accepted connection`, `[AUTH] logged in`, `[LOBBY] created/joined room`, đồng thời 2 Client tự cập nhật danh sách người chơi qua sự kiện đẩy `RoomStateUpdated`.
- Gửi 1 tin nhắn trong Lobby Chat từ Client Trái → Client Phải hiện ngay lập tức kèm timestamp từ Server.
- Cả 2 nhấn **Sẵn Sàng** → Nút **Bắt Đầu Trò Chơi** bên Chủ phòng sáng lên → Nhấn **Bắt Đầu**.

### Bước 3 – Trình Diễn Tính Bất Đối Xứng & Cô Lập Manh Mối (1:00)
- Chỉ rõ hai màn hình hoàn toàn khác nhau:
  - Trái: **SCIENTIST • KHU A** (Phòng thí nghiệm sinh học).
  - Phải: **OPERATOR • KHU B** (Phòng điều khiển an ninh).
- Chỉ thanh đồng hồ đếm ngược 30:00 đồng bộ từ Server (`DeadlineUtc`).
- **Demo Puzzle 1 & Hiệu ứng Liên phòng (Cross-room Unlock):**
  1. Scientist nhấn **Bảng Ký Hiệu** → thấy `▲ ◆ ● ★` → nhắn sang Chat.
  2. Operator nhấn **Bảng Quy Đổi** → dịch `4179` → nhắn lại.
  3. Scientist mở **Tủ Mẫu (P1)** → thử bấm sai `1111` để chứng minh **Server từ chối đáp án sai + âm báo lỗi** → sau đó bấm `4179` → **Mở khóa thành công!**
  4. Chỉ ngay cho hội đồng thấy: đồng thời trên máy Operator hiện thông báo nổi + **Tài Liệu Công Thức** bên Khu B tự chuyển từ trạng thái Khóa sang Mở!

### Bước 4 – Trình Diễn Kho Đồ & Gợi Ý (1:00)
- **Operator:** Nhấn **Hộp Dụng Cụ** → Thu thập **Cầu chì gốm 30A** (hiện icon dưới Kho Đồ) → Nhấn **Tủ Cầu Dao (P2)** → Lắp cầu chì (vật phẩm tự tiêu hao) → Gạt 4 công tắc `ON-OFF-ON-ON` (`1011`) → **Xong Puzzle 2**, bật sáng **Màn Hình Lab** bên Scientist!
- Nhấn nút **💡 Gợi ý** để minh họa gợi ý cấp 1 đẩy sang cả 2 Client và tăng bộ đếm `HintCount`.

### Bước 5 – Phá Đảo Nhanh Tới Chốt Thoát Hiểm Kép & Chiến Thắng (1:30)
- Lần lượt giải nhanh **P3** (Scientist nhặt ống B3 → lắp Bàn Hóa Chất → chọn `B3-R1-Y4`), **P4** (Operator nhập `HELIX-1984-X9`), **P5** (Operator chỉnh Radio `108.5-DELTA` → bấm **Xem** Chip Alpha thấy `OMEGA-72`), **P6** (Operator nhặt Thẻ #09 → dùng lên Máy Hồ Sơ → Scientist nhập `NOVA-C09-0314` → bấm **Xem** Mô-đun Beta thấy `SIGMA-48`).
- **Nhấn mạnh Puzzle 7 (Chốt Kép):**
  - Scientist nhập `OMEGA-72` tại Cửa Khu A → Server thông báo *"Đã kích hoạt Chốt A, đang chờ Operator..."* (chưa thắng ngay!).
  - Operator nhập `SIGMA-48` tại Cửa Khu B → Cả hai màn hình lập tức chuyển sang **Màn hình Chiến Thắng** kèm âm thanh fanfare và thống kê trận đấu!

### Bước 6 – Kiểm Chứng Lịch Sử SQLite & Bộ Kiểm Thử Tự Động (0:45)
- Nhấn **Về Menu Chính** → Mở **Lịch Sử Trận Đấu** → Chỉ rõ trận vừa chơi đã được lưu vào SQLite đúng 1 lần kèm vai trò, tên đồng đội, thời gian, 7/7 câu đố và số gợi ý.
- (Nếu giảng viên hỏi về xử lý lỗi/ngắt kết nối/phân mảnh TCP): Chạy nhanh lệnh `.\scripts\test.ps1` trực tiếp trước mặt hội đồng để thấy **22/22 bài test tự động xanh 100%** trong 3 giây (bao gồm test phân mảnh 1 byte, 5 người tranh vào phòng, hết giờ và rớt mạng đột ngột).
