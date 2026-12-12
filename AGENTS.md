# AGENTS.md – Hướng dẫn phát triển dự án Escape Together

## 1. Tổng quan dự án
- **Tên trò chơi:** Escape Together – The Forgotten Lab
- **Học phần:** NT106 – Lập trình mạng căn bản
- **Mô hình:** Authoritative Client–Server sử dụng Raw TCP Socket (`TcpListener`, `TcpClient`, `NetworkStream`), giao thức Length-Prefixed JSON (4-byte Big-Endian + UTF-8 JSON).
- **Công nghệ:** C#, .NET 10 LTS (`net10.0` & `net10.0-windows`), WPF (Simple MVVM), SQLite + Entity Framework Core 10, PBKDF2-HMAC-SHA256, xUnit.

## 2. Ràng buộc kiến trúc (BẮT BUỘC)
1. **Không thay thế Raw TCP Socket** bằng HTTP, WebSocket, SignalR hoặc dịch vụ đám mây.
2. **Server là nguồn chân lý duy nhất (Single Source of Truth):**
   - Toàn bộ đáp án câu đố, logic mở khóa, kiểm tra quyền sở hữu vật phẩm, điều kiện tiên quyết, thời gian đếm ngược (UTC deadline), thắng/thua và lưu kết quả chỉ tồn tại và được xác thực trên `EscapeTogether.Server`.
   - Không bao giờ đặt đáp án câu đố hoặc gợi ý bí mật trong `EscapeTogether.Shared` hoặc `EscapeTogether.Client`.
   - Không bao giờ gửi manh mối riêng của Scientist sang Client của Operator và ngược lại.
3. **Framing an toàn:**
   - Mọi gói tin TCP đi qua `MessageFramer`: 4 byte độ dài (Big-Endian) + payload UTF-8 JSON, giới hạn tối đa `ProtocolConstants.MaxMessageSize` (64 KB).
   - Không bao giờ giả định 1 lần `ReadAsync` đọc trọn 1 gói tin.
   - Mọi thao tác ghi ra `NetworkStream` trên một kết nối phải được đồng bộ hóa bằng `SemaphoreSlim` để tránh hỏng khung dữ liệu (frame interleaving).
4. **An toàn đa luồng & Cơ sở dữ liệu:**
   - Trạng thái phòng chơi trong bộ nhớ được bảo vệ bằng khóa `SyncRoot` cho từng `GameRoom` và `RoomManager`.
   - Không dùng chung một `AppDbContext` giữa nhiều luồng đồng thời; luôn tạo mới từ `AppDbContextFactory`.
   - Kết quả trận đấu chỉ được ghi vào SQLite đúng một lần (`MatchResultSaved`).

## 3. Tiêu chuẩn mã nguồn
- Đặt tên identifier tiếng Anh rõ nghĩa, dễ đọc cho sinh viên học tập (Reverse Learning).
- Tránh lạm dụng kế thừa phức tạp, reflection không cần thiết hoặc trừu tượng hóa quá mức.
- Tài liệu và giao tiếp sử dụng tiếng Việt; comment giải thích ngắn gọn các điểm mấu chốt về mạng, framing, đồng bộ luồng và bảo mật.
- Không để lại mã chết, file rác hoặc kết quả build/test giả mạo.

## 4. Quy tắc bảo mật
- Mật khẩu luôn băm bằng PBKDF2-HMAC-SHA256 kèm salt ngẫu nhiên 16 byte, 100.000 vòng lặp và so sánh hằng thời gian (`CryptographicOperations.FixedTimeEquals`).
- Danh tính người dùng luôn lấy từ phiên đã xác thực trên Server (`ClientSession`), không tin `UserId` hay `Username` do Client tự gửi.
- Kiểm tra kích thước thông điệp, giới hạn độ dài chuỗi đầu vào, thành viên phòng, vai trò người chơi, quyền sở hữu vật phẩm và rate limit trên mỗi kết nối.

## 5. Yêu cầu kiểm thử
- Mọi tính năng lõi phải có bài test tự động bằng xUnit trong `tests/EscapeTogether.Tests`:
  - Framing TCP (phân mảnh header, phân mảnh payload, gộp nhiều gói, vượt kích thước, JSON lỗi, EOF, ghi đồng thời).
  - Xác thực & phân quyền.
  - Lobby, giới hạn 2 người, cô lập phòng, dọn phòng bỏ trống.
  - Toàn bộ 7 câu đố, phụ thuộc câu đố, cô lập manh mối, kho đồ, gợi ý, hết giờ, ngắt kết nối, lưu lịch sử trận đấu.
- Luôn chạy `dotnet build` và `dotnet test` thực tế và cập nhật kết quả thực vào `PROGRESS.md`.

## 6. Phục hồi ngữ cảnh khi tiếp tục phiên làm việc
Nếu một phiên làm việc bị gián đoạn:
1. Đọc `AGENTS.md`, `PROGRESS.md` và `docs/TASKS.md`.
2. Kiểm tra `git status` và `git log -n 5`.
3. Chạy kiểm tra build/test hiện tại.
4. Tiếp tục từ tác vụ tiếp theo chưa hoàn thành, không khởi tạo lại dự án và không viết lại các mô-đun đã hoạt động tốt.
