# PRD.md – Đặc Tả Yêu Cầu Sản Phẩm (Product Requirements Document)

## 1. Thông tin chung
- **Tên sản phẩm:** Escape Together – The Forgotten Lab
- **Khẩu hiệu:** *Two rooms. Two players. One way out.*
- **Môn học:** NT106 – Lập trình mạng căn bản
- **Thể loại:** Multiplayer Asymmetric Cooperative Escape Room (2D Point & Click)
- **Nền tảng mục tiêu:** Windows Desktop (.NET 10 LTS, WPF Client + Raw TCP Console Server)

## 2. Bài toán & Mục tiêu sản phẩm
1. Chứng minh thực tế kiến thức lập trình mạng nền tảng bằng **Raw TCP Socket** (`TcpListener`, `TcpClient`, `NetworkStream`), tự thiết kế giao thức ứng dụng Length-Prefixed JSON thay vì phụ thuộc HTTP/SignalR/WebSocket.
2. Tạo ra trải nghiệm chơi mạng thực chất: tính năng mạng không phải phụ trợ mà là **cơ chế cốt lõi** (2 người ở 2 phòng khác nhau buộc phải trao đổi manh mối qua mạng mới giải được game).
3. Đảm bảo tính **Authoritative Server** (chống gian lận phía Client, cô lập manh mối riêng tư, xác thực danh tính dựa trên phiên Server).
4. Mã nguồn trong sáng, phân tách trách nhiệm rõ ràng để sinh viên đọc hiểu ngược (*Reverse Learning*) và bảo vệ đồ án.

## 3. Đối tượng sử dụng
- **Người chơi A (Chủ phòng / Scientist):** Khởi tạo phòng, khám phá Khu A, trao đổi manh mối và kích hoạt các thiết bị sinh học/hóa học.
- **Người chơi B (Khách / Operator):** Tham gia bằng mã phòng, vận hành Khu B, khôi phục nguồn điện, an ninh, radio và giải mã hồ sơ.
- **Giảng viên / Hội đồng đánh giá:** Quan sát demo 2 Client trên cùng máy hoặc qua LAN, kiểm tra log Server, cơ sở dữ liệu SQLite, bộ kiểm thử tự động và vấn đáp mã nguồn.

## 4. Sơ đồ Use Case tổng quan

```mermaid
flowchart LR
    P1(["Người chơi A\n(Scientist)"])
    P2(["Người chơi B\n(Operator)"])

    subgraph Auth["Xác thực & Hồ sơ"]
        UC1["Đăng ký / Đăng nhập / Đăng xuất"]
        UC2["Xem lịch sử trận đấu (SQLite)"]
        UC3["Cấu hình IP/Port & Âm thanh"]
    end

    subgraph Lobby["Phòng chờ Multiplayer"]
        UC4["Tạo phòng (cấp mã 6 ký tự)"]
        UC5["Tham gia phòng bằng mã"]
        UC6["Trò chuyện thời gian thực"]
        UC7["Sẵn sàng & Bắt đầu trận"]
    end

    subgraph Game["Lối chơi Hợp tác 2 Phòng"]
        UC8["Tương tác vật thể & đọc manh mối riêng"]
        UC9["Thu thập / Kiểm tra / Sử dụng vật phẩm"]
        UC10["Giải 7 câu đố liên kết & mở khóa liên phòng"]
        UC11["Yêu cầu gợi ý 3 cấp"]
        UC12["Kích hoạt thoát hiểm kép & Nhận kết quả"]
    end

    P1 --> UC1 & UC2 & UC3 & UC4 & UC6 & UC7 & UC8 & UC9 & UC10 & UC11 & UC12
    P2 --> UC1 & UC2 & UC3 & UC5 & UC6 & UC7 & UC8 & UC9 & UC10 & UC11 & UC12
```

## 5. Yêu cầu chức năng (Functional Requirements)

| Mã | Nhóm | Yêu cầu | Tiêu chí đạt |
|---|---|---|---|
| FR-01 | Tài khoản | Đăng ký, đăng nhập, đăng xuất qua TCP | Kiểm tra độ dài/ký tự, chống trùng username, băm PBKDF2-SHA256, chống trùng phiên đăng nhập |
| FR-02 | Phòng chờ | Tạo phòng, vào phòng bằng mã, tối đa 2 người, sẵn sàng, bắt đầu, rời phòng | Từ chối người thứ 3, chỉ bắt đầu khi đủ 2 người sẵn sàng và chủ phòng gửi lệnh, tự dọn phòng trống |
| FR-03 | Chat | Trò chuyện trong sảnh và trong trận đấu | Gắn tên người gửi, vai trò, timestamp từ Server; chỉ phát trong phạm vi phòng; chặn tin rỗng / quá 300 ký tự |
| FR-04 | Cô lập vai trò | Phân vai Scientist & Operator trên Server | Không bao giờ gửi đối tượng hoặc manh mối của phòng kia sang Client không có quyền |
| FR-05 | 7 Câu đố | 7 câu đố hợp tác theo đồ thị `1→3→5`, `2→4→6`, `5+6→7` | Không thể bỏ qua tiên quyết; câu đố 7 cần xác nhận chéo từ cả 2 người chơi |
| FR-06 | Kho đồ | Thu thập, kiểm tra, sử dụng và tiêu hao vật phẩm | Server kiểm soát quyền sở hữu, chống nhặt trùng, từ chối dùng sai mục tiêu |
| FR-07 | Gợi ý | Hệ thống gợi ý 3 cấp tiến triển cho từng câu đố | Đếm `HintCount` trên Server, không tự động giải hay mở khóa câu đố |
| FR-08 | Đồng hồ | Đếm ngược 30 phút theo `DeadlineUtc` của Server | Đồng bộ định kỳ `TimerSync`; hết giờ tự kết thúc với `MatchResult.Lost` |
| FR-09 | Ngắt kết nối | Xử lý mất kết nối an toàn trong sảnh và trong trận | Không làm sập Server; trong trận sẽ hủy an toàn (`Aborted`), báo cho đồng đội và ghi lịch sử 1 lần |
| FR-10 | Lịch sử | Lưu trữ và truy vấn lịch sử trận đấu theo tài khoản | Lưu bảng `Matches` & `MatchParticipants` trong SQLite đúng 1 lần mỗi trận |
| FR-11 | Cài đặt | Cấu hình Server IP/Port, âm lượng nhạc/SFX, Mute, Fullscreen | Lưu cục bộ sang `settings.json`, hỗ trợ chuyển đổi Localhost ↔ LAN |

## 6. Yêu cầu phi chức năng (Non-Functional Requirements)
- **An toàn khung TCP:** Xử lý đúng gói tin bị chia nhỏ 1 byte hoặc gộp nhiều gói; từ chối gói > 64 KB.
- **Đa luồng an toàn:** Chịu được nhiều kết nối đồng thời, vào phòng đồng thời và thao tác giải đố đồng thời không gây race condition hay lỗi `DbContext`.
- **Trải nghiệm giao diện:** Phong cách Dark Mystery Industrial Lab nhất quán, hiển thị chuẩn trên độ phân giải `1366×768` và `1920×1080`, hotspot bám sát hình nền khi thay đổi kích thước cửa sổ.
- **Chi phí bằng 0 & Tự chạy cục bộ:** Không phụ thuộc API trả phí hay dịch vụ đám mây.

## 7. Phạm vi không triển khai (Out of Scope)
- Không dùng game engine 3D, vật lý phức tạp hay di chuyển nhân vật tự do.
- Không dùng HTTP/WebSocket/SignalR/Microservices hay tạo câu đố bằng AI lúc chạy.
- Không triển khai ghép trận xếp hạng (competitive matchmaking) hay TLS Internet công khai (chỉ phục vụ Local/LAN học thuật).
