# BÁO CÁO ĐỒ ÁN MÔN HỌC
# NT106 – LẬP TRÌNH MẠNG CĂN BẢN

---

## 1. TRANG BÌA

```
TRƯỜNG ĐẠI HỌC: [Điền tên Trường]
KHOA:           [Điền tên Khoa]

                    BÁO CÁO ĐỒ ÁN MÔN HỌC
                NT106 – LẬP TRÌNH MẠNG CĂN BẢN

                         ĐỀ TÀI:
     XÂY DỰNG TRÒ CHƠI GIẢI ĐỐ PHỐI HỢP TRỰC TUYẾN
           SỬ DỤNG MÔ HÌNH CLIENT–SERVER
        (ESCAPE TOGETHER – THE FORGOTTEN LAB)

Giảng viên hướng dẫn: [Điền họ tên Giảng viên]
Sinh viên thực hiện:  [Điền họ tên Sinh viên – MSSV]
Lớp:                  [Điền mã lớp]
Học kỳ / Năm học:     [Điền học kỳ / năm học]
```

> **Ghi chú minh bạch học thuật (AI-Assisted Development & Reverse Learning):**
> Bản thảo báo cáo này cùng phần khung mã nguồn, bộ kiểm thử và tài liệu kỹ thuật của dự án được xây dựng với sự hỗ trợ của công cụ AI theo phương pháp *AI-assisted Development kết hợp Reverse Learning*. Sinh viên cần tự đọc hiểu toàn bộ mã nguồn (tham chiếu `docs/LEARNING_GUIDE.md`), tự chạy lại thực nghiệm/demo trên máy cá nhân và điều chỉnh văn phong, trích dẫn, thông tin trang bìa theo đúng quy định của giảng viên và nhà trường trước khi nộp.

---

## 2. LỜI MỞ ĐẦU

Trong lĩnh vực lập trình ứng dụng mạng, mô hình **Client–Server** dựa trên giao thức **TCP Socket** là nền tảng quan trọng để xây dựng các hệ thống giao tiếp thời gian thực có độ tin cậy cao. Thay vì chỉ xây dựng các ứng dụng gửi/nhận tin nhắn đơn giản, đồ án môn học **NT106 – Lập trình mạng căn bản** này đặt mục tiêu phát triển một trò chơi giải đố hợp tác hoàn chỉnh mang tên **Escape Together – The Forgotten Lab**, trong đó việc giao tiếp mạng là yếu tố bắt buộc để người chơi phối hợp vượt qua thử thách.

Quá trình thực hiện tập trung giải quyết những bài toán kinh điển của lập trình mạng: thiết kế giao thức đóng khung trên luồng byte TCP (*Message Framing*), xử lý phân mảnh gói tin, quản lý nhiều kết nối bất đồng bộ đồng thời, đảm bảo an toàn đa luồng (*Thread Safety*), bảo mật xác thực mật khẩu và lưu trữ lịch sử bằng cơ sở dữ liệu quan hệ.

---

## 3. MỤC LỤC

1. Trang bìa
2. Lời mở đầu
3. Mục lục
4. Giới thiệu đề tài
5. Lý do chọn đề tài
6. Mục tiêu và phạm vi
7. Cơ sở lý thuyết lập trình mạng
8. Phân tích yêu cầu
9. Thiết kế hệ thống
10. Thiết kế giao thức mạng
11. Thiết kế cơ sở dữ liệu
12. Thiết kế trò chơi
13. Triển khai chương trình
14. Kiểm thử
15. Kết quả đạt được
16. Hạn chế
17. Hướng phát triển
18. Kết luận
19. Tài liệu tham khảo
20. Phụ lục

---

## 4. GIỚI THIỆU ĐỀ TÀI

**Escape Together – The Forgotten Lab** (*Two rooms. Two players. One way out.*) là trò chơi Desktop 2D Point & Click thuộc thể loại giải đố thoát phòng hợp tác bất đối xứng dành cho 2 người chơi trên mạng cục bộ (Localhost / LAN).

Hai người chơi bị mắc kẹt trong hai căn phòng tách biệt của một phòng thí nghiệm ngầm (**Scientist – Khu A** và **Operator – Khu B**) với thời gian đếm ngược **30 phút**. Mỗi người chỉ nhìn thấy vật thể và manh mối trong phòng của mình; để hoàn thành trọn vẹn **7 câu đố liên kết**, hai người phải liên tục trao đổi thông tin qua hệ thống chat thời gian thực và kích hoạt các sự kiện mở khóa liên phòng (*Cross-room events*).

---

## 5. LÝ DO CHỌN ĐỀ TÀI

1. **Gắn chặt lập trình mạng vào trải nghiệm cốt lõi:** Khác với các game chỉ thêm bảng điểm online, trong trò chơi hợp tác bất đối xứng, nếu không có kết nối mạng Client–Server thì trò chơi không thể hoàn thành.
2. **Bao quát trọn vẹn nội dung môn học NT106:** Đề tài buộc phải triển khai thực tế Raw TCP Socket (`TcpListener`, `TcpClient`, `NetworkStream`), lập trình bất đồng bộ `async/await`, đóng khung Length-Prefixed JSON, Unicast/Broadcast theo phòng, xử lý mất kết nối và phòng chống Race Condition.
3. **Tính trực quan và giá trị học thuật cao:** Dễ trình diễn trực tiếp bằng 2 cửa sổ Client kết nối vào 1 Server, dễ kiểm chứng bằng bộ test tự động và phù hợp làm tài liệu tự học ngược mã nguồn (*Reverse Learning*).

---

## 6. MỤC TIÊU VÀ PHẠM VI

### 6.1. Mục tiêu
- Xây dựng hệ thống **Authoritative Client–Server** bằng **C# / .NET 10 LTS** sử dụng **Raw TCP Socket** (không thay thế bằng HTTP, WebSocket hay SignalR).
- Hoàn thiện 1 chương truyện gồm 2 phòng tương tác độc lập, 7 câu đố hợp tác theo đồ thị phụ thuộc, kho đồ, gợi ý 3 cấp, đếm ngược 30 phút và lưu lịch sử trận đấu vào **SQLite**.
- Hoàn thiện giao diện WPF phong cách *Dark Mystery – Industrial Laboratory*, bộ kiểm thử tự động xUnit và bộ tài liệu kỹ thuật/học tập đầy đủ.

### 6.2. Phạm vi
- **Trong phạm vi:** Đăng ký/đăng nhập/đăng xuất, phòng chờ 2 người với mã phòng 6 ký tự, nhiều phòng độc lập song song, chat theo phòng, 7 câu đố, kho đồ, gợi ý, thắng/thua/hủy khi ngắt kết nối, lịch sử trận đấu, cài đặt Local/LAN và âm thanh.
- **Ngoài phạm vi:** Không dùng game engine 3D, không có di chuyển vật lý, không dùng dịch vụ đám mây trả phí, không mở cổng công khai Internet không TLS.

---

## 7. CƠ SỞ LÝ THUYẾT LẬP TRÌNH MẠNG

### 7.1. Mô hình Client–Server & Authoritative Server
Trong mô hình Client–Server, Server mở cổng lắng nghe bị động còn các Client chủ động khởi tạo kết nối. Với biến thể **Authoritative Server**, mọi phép kiểm tra hợp lệ (như kiểm tra đáp án tại `LabContentCatalog.ValidateAnswer` hay kiểm tra quyền sở hữu vật phẩm trong `GameSessionEngine.UseItem`) đều thực thi độc quyền trên Server nhằm ngăn chặn gian lận từ phía Client.

### 7.2. Giao thức TCP và bài toán phân mảnh luồng byte (TCP Framing)
TCP (*Transmission Control Protocol*, RFC 9293) cung cấp kênh truyền hướng kết nối, tin cậy và bảo toàn thứ tự byte. Tuy nhiên, TCP là **byte stream** chứ không phải **message stream**: một lần gửi 200 byte có thể đến đích dưới dạng 3 phân mảnh (40 + 60 + 100 byte), hoặc 2 gói 50 byte có thể bị gộp chung trong 1 lần `ReadAsync`.

Trong dự án, vấn đề này được giải quyết bằng kỹ thuật **Length-Prefixed Framing** tại `src/EscapeTogether.Shared/Protocol/MessageFramer.cs`: gắn tiền tố 4 byte độ dài chuẩn Big-Endian trước mỗi chuỗi UTF-8 JSON.

### 7.3. Lập trình bất đồng bộ (`async/await`, `Task`, `CancellationToken`)
Thay vì chặn luồng hệ điều hành (*blocking I/O*), các lời gọi `AcceptTcpClientAsync`, `ReadAsync`, `WriteAsync` nhường luồng cho ThreadPool trong khi chờ dữ liệu mạng, giúp Server dễ dàng phục vụ đồng thời nhiều kết nối và nhiều phòng chơi.

### 7.4. An toàn đa luồng & Bảo mật cơ bản
- Đồng bộ ghi socket bằng `SemaphoreSlim(1, 1)` tránh hỏng khung.
- Bảo vệ trạng thái chia sẻ bằng khóa phân tầng `_roomsLock` → `room.SyncRoot`.
- Lưu trữ mật khẩu an toàn bằng hàm dẫn xuất khóa **PBKDF2-HMAC-SHA256** kèm salt ngẫu nhiên 16 byte và so sánh hằng thời gian `CryptographicOperations.FixedTimeEquals`.

---

## 8. PHÂN TÍCH YÊU CẦU

Hệ thống đáp ứng đầy đủ 11 nhóm yêu cầu chức năng (được đặc tả chi tiết trong `docs/PRD.md`):
- **Xác thực:** Đăng ký, đăng nhập, đăng xuất, chống trùng tài khoản/phiên đăng nhập.
- **Phòng chờ:** Tạo mã phòng 6 ký tự, vào phòng (tối đa 2 người), trạng thái Sẵn sàng, chủ phòng bắt đầu, rời phòng, dọn phòng trống.
- **Giao tiếp:** Chat trong sảnh và trong trận, phạm vi cô lập theo phòng, gắn timestamp từ Server.
- **Lối chơi:** Phân vai Scientist/Operator, cô lập manh mối riêng, 7 câu đố theo đồ thị `1→3→5`, `2→4→6`, `5+6→7`, kho đồ, gợi ý 3 cấp, đồng hồ 30 phút đồng bộ `DeadlineUtc`, thắng/thua/ngắt kết nối và lưu lịch sử SQLite.

---

## 9. THIẾT KẾ HỆ THỐNG

Giải pháp `EscapeTogether.sln` được tổ chức thành 4 project gọn gàng, phân tách trách nhiệm rõ ràng (chi tiết xem `docs/ARCHITECTURE.md`):
- **`EscapeTogether.Shared` (`net10.0`):** Giao thức dùng chung, `MessageEnvelope`, `MessageFramer`, DTOs, Enums (không chứa đáp án và không có phụ thuộc NuGet ngoài).
- **`EscapeTogether.Server` (`net10.0`):** Console Server chứa `TcpGameServer`, `ClientConnection`, `MessageRouter`, `RoomManager`, `GameRoom`, `GameSessionEngine`, `LabContentCatalog`, `PasswordHasher`, `AppDbContextFactory`.
- **`EscapeTogether.Client` (`net10.0-windows`):** Ứng dụng WPF (Simple MVVM) gồm `GameTcpClient`, `AudioService`, `SettingsService`, `MainViewModel`, `GameplayViewModel`, 13 màn hình UserControl + 2 hộp thoại Overlay.
- **`EscapeTogether.Tests` (`net10.0`):** Bộ 22 kiểm thử tự động xUnit trên kết nối TCP thật.

```mermaid
flowchart LR
    C1["WPF Client A\n(Scientist)"] <-->|"TCP Length-Prefixed JSON"| S["EscapeTogether.Server\nTcpGameServer + MessageRouter\nRoomManager + GameSessionEngine"]
    C2["WPF Client B\n(Operator)"] <-->|"TCP Length-Prefixed JSON"| S
    S <-->|"EF Core 10\nAppDbContextFactory"| DB[("SQLite\nescapetogether.db")]
```

---

## 10. THIẾT KẾ GIAO THỨC MẠNG

Chi tiết đầy đủ nằm tại `docs/NETWORK_PROTOCOL.md`. Điểm nhấn kỹ thuật:
- **Khung truyền:** `[4-byte Big-Endian Int32 Length][UTF-8 JSON Payload]`, giới hạn `MaxMessageSize = 65_536` byte (64 KB).
- **Khung bao `MessageEnvelope`:** Gồm `version`, `type`, `requestId` (tương quan Request–Response; `null` với Server-pushed Event) và `payload`.
- **Hơn 35 loại thông điệp** phủ trọn 4 nhóm: Hệ thống (`Ping`, `Pong`, `Error`, `SystemNotification`), Xác thực & Lịch sử (`Register`, `Login`, `Logout`, `GetMatchHistory`), Phòng chờ & Chat (`CreateRoom`, `JoinRoom`, `SetReady`, `StartGame`, `SendChat`, `ChatMessageReceived`, `RoomStateUpdated`, `PlayerDisconnected`), Lối chơi (`GameStarted`, `InteractObject`, `CollectItem`, `InspectItem`, `UseItem`, `SubmitPuzzle`, `PuzzleSolved`, `ObjectUnlocked`, `RequestHint`, `TimerSync`, `GameEnded`).

---

## 11. THIẾT KẾ CƠ SỞ DỮ LIỆU

Chi tiết đầy đủ nằm tại `docs/DATABASE.md`. Hệ thống dùng **SQLite + Entity Framework Core 10** với 3 bảng chuẩn hóa:
1. **`Users`:** `Id` (PK), `Username`, `NormalizedUsername` (`UNIQUE`), `PasswordHash` (PBKDF2-SHA256), `CreatedAtUtc`.
2. **`Matches`:** `Id` (PK), `RoomCode`, `StartedAtUtc`, `EndedAtUtc` (`INDEX`), `Result` (`Won`/`Lost`/`Aborted`), `DurationSeconds`, `SolvedPuzzleCount`, `HintCount`.
3. **`MatchParticipants`:** `Id` (PK), `MatchId` (FK → `Matches`, Cascade), `UserId` (FK → `Users`, Restrict), `PlayerRole` (`Scientist`/`Operator`), ràng buộc `UNIQUE(MatchId, UserId)`.

Cơ sở dữ liệu tự khởi tạo qua `EnsureCreatedAsync()`, bật `PRAGMA journal_mode=WAL` và `PRAGMA foreign_keys=ON`, đảm bảo an toàn đa luồng nhờ `AppDbContextFactory`.

---

## 12. THIẾT KẾ TRÒ CHƠI

Chi tiết đầy đủ nằm tại `docs/GAME_DESIGN.md`. Trò chơi gồm 19 đối tượng tương tác (9 đối tượng Khu A Scientist, 10 đối tượng Khu B Operator), 5 vật phẩm kho đồ (`item_spare_fuse`, `item_catalyst_vial`, `item_incident_keycard`, `item_override_key_alpha`, `item_override_key_beta`) và 7 câu đố hợp tác theo cấu trúc:
- **Nhánh A:** Puzzle 1 (*Giải Mã Ký Hiệu*: `4179`) → Puzzle 3 (*Công Thức Dung Dịch*: `B3-R1-Y4`) → Puzzle 5 (*Tín Hiệu Tần Số*: `108.5-DELTA` ⇒ nhận `OMEGA-72`).
- **Nhánh B:** Puzzle 2 (*Khôi Phục Nguồn Điện*: `1011`) → Puzzle 4 (*Mật Khẩu An Ninh*: `HELIX-1984-X9`) → Puzzle 6 (*Thí Nghiệm Bí Mật*: `NOVA-C09-0314` ⇒ nhận `SIGMA-48`).
- **Hội tụ:** Puzzle 7 (*Thoát Hiểm Kép*): Scientist nhập `OMEGA-72` (từ Operator) tại Chốt A **và** Operator nhập `SIGMA-48` (từ Scientist) tại Chốt B để chiến thắng.

---

## 13. TRIỂN KHAI CHƯƠNG TRÌNH

- **Giao diện WPF (`src/EscapeTogether.Client`):** Áp dụng chủ đề *Dark Mystery – Industrial Laboratory* (`#0D1117`, `#161B22`, `#00D084`, `#F59E0B`, `#EF4444`) trong `Themes/LabTheme.xaml`, triển khai đủ 16 màn hình & hộp thoại (Splash, Login, Register, Main Menu, Create Room, Join Room, Lobby, Scientist Room, Operator Room, Object/Puzzle Dialogs chuyên biệt, Inventory Inspection, Victory, Defeat, Match History, Settings, How to Play).
- **Kỹ thuật Hotspot thích ứng độ phân giải:** Kết hợp tọa độ chuẩn hóa `[0..1]` và `<Viewbox Stretch="Uniform">` trên Canvas `1600×900` giúp hotspot khớp chính xác với đồ vật vẽ trên ảnh phòng ở cả `1366×768` và `1920×1080`.
- **Tài nguyên gốc:** 6 ảnh minh họa độ phân giải cao, 5 icon kho đồ PNG và 9 tệp âm thanh PCM WAV được sinh nguyên bản (ghi rõ tại `docs/ASSET_LICENSES.md`).

---

## 14. KIỂM THỬ

Chi tiết nằm tại `docs/TESTING.md`. Kết quả thực thi thực tế ghi nhận trên máy phát triển Windows x64 (.NET 10.0.16):
- **Biên dịch giải pháp (`dotnet build EscapeTogether.sln`):** Thành công toàn bộ 4 project, **0 Errors, 0 Warnings**.
- **Kiểm thử tự động xUnit (`dotnet test EscapeTogether.sln`):** **22 / 22 Passed, 0 Failed, 0 Skipped** (thời gian chạy 3 giây), bao phủ:
  - 9 test case Framing TCP (Big-Endian, phân mảnh 1 byte, gộp gói, độ dài âm/0/>64KB, JSON lỗi, EOF, 6 Client ghi đồng thời 120 gói).
  - 4 test case Xác thực & Bảo mật (PBKDF2, trùng username/phiên, chặn truy cập chưa đăng nhập, cô lập Client gửi khung lỗi).
  - 3 test case Lobby & Chat (chặn người thứ 3, 5 Client tranh vào cùng lúc, cô lập chat giữa 2 phòng độc lập, dọn phòng trống).
  - 3 test case E2E Gameplay (phá đảo trọn bộ 7 câu đố + lưu SQLite đúng 1 lần, hết giờ thua `Lost`, ngắt kết nối đột ngột hủy an toàn `Aborted`).
  - 3 test case Validation, sai vai trò, gợi ý 3 cấp và `RateLimiter`.
- **Kiểm chứng thực thi trực tiếp:** Khởi chạy nhị phân `EscapeTogether.Server.exe` kết nối 2 socket TCP đăng nhập demo/tạo phòng/vào phòng thành công; chạy đồng thời 2 cửa sổ `EscapeTogether.Client.exe` ổn định và chụp ảnh màn hình kiểm tra trực quan (`docs/screenshots/client_splash.png`, `docs/screenshots/client_login.png`).

---

## 15. KẾT QUẢ ĐẠT ĐƯỢC

1. Hoàn thành 100% kiến trúc Authoritative Client–Server bằng Raw TCP Socket chuẩn học phần NT106.
2. Xây dựng trò chơi hoàn chỉnh có thể chơi từ đầu tới cuối với đủ 7 câu đố hợp tác, 2 phòng bất đối xứng, kho đồ, gợi ý 3 cấp, đếm ngược và lịch sử SQLite.
3. Toàn bộ 22/22 bài kiểm thử tự động đạt 100%, biên dịch sạch không lỗi không cảnh báo, có sẵn 6 script PowerShell vận hành/đóng gói bản Release.
4. Hệ thống tài liệu kỹ thuật, học ngược mã nguồn (`LEARNING_GUIDE.md`) và ôn tập vấn đáp 55 câu (`DEFENSE_GUIDE.md`) đồng bộ hoàn toàn với mã nguồn thực tế.

---

## 16. HẠN CHẾ

1. **Chưa mã hóa TLS (`SslStream`):** Giao tiếp TCP thô chỉ phù hợp môi trường Localhost và mạng LAN tin cậy; không nên mở công khai Internet.
2. **Chưa hỗ trợ Reconnect giữa trận:** Khi một người chơi rớt mạng đột ngột, trận đấu lập tức hủy an toàn (`Aborted`) thay vì chờ kết nối lại.
3. **Kiểm thử LAN 2 máy vật lý chưa thực hiện trong môi trường 1 máy:** Đã kiểm chứng đa tiến trình trên Localhost và cung cấp checklist chi tiết để kiểm thử trên 2 máy LAN vật lý trước buổi bảo vệ.
4. **Nội dung hiện có 1 chương truyện (7 câu đố):** Chưa hỗ trợ nạp nhiều chương truyện động từ tệp kịch bản ngoài.

---

## 17. HƯỚNG PHÁT TRIỂN

- Tích hợp `SslStream` (TLS 1.3) mã hóa đầu cuối cho tầng TCP.
- Bổ sung cơ chế giữ phiên Reconnect 30 giây nếu một người chơi bị gián đoạn mạng tạm thời.
- Bổ sung bảng xếp hạng thời gian phá đảo (Leaderboard) và nhiều chương truyện mới đọc từ tệp JSON trên Server.
- Hỗ trợ tùy chọn hoán đổi vai trò Scientist/Operator ngay trong phòng chờ.

---

## 18. KẾT LUẬN

Đồ án **Escape Together – The Forgotten Lab** đã hoàn thành các mục tiêu đề ra của học phần **NT106 – Lập trình mạng căn bản**. Dự án chứng minh rằng chỉ với Raw TCP Socket thuần túy của .NET 10, kết hợp giao thức đóng khung chặt chẽ, xử lý bất đồng bộ đúng chuẩn và kiến trúc Authoritative Server, ta hoàn toàn có thể xây dựng một trò chơi nhiều người chơi hoàn chỉnh, an toàn, ổn định và có tính giáo dục cao.

---

## 19. TÀI LIỆU THAM KHẢO

1. Microsoft Learn – *TCP/IP Networking in .NET (`TcpListener`, `TcpClient`, `NetworkStream`)*: https://learn.microsoft.com/en-us/dotnet/fundamentals/networking/sockets/tcp-classes
2. Microsoft Learn – *Entity Framework Core with SQLite*: https://learn.microsoft.com/en-us/ef/core/providers/sqlite/
3. Microsoft Learn – *Windows Presentation Foundation (WPF) for .NET*: https://learn.microsoft.com/en-us/dotnet/desktop/wpf/
4. RFC 9293 – *Transmission Control Protocol (TCP)*, IETF.
5. OWASP Password Storage Cheat Sheet – *PBKDF2-HMAC-SHA256 Guidelines*: https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html

---

## 20. PHỤ LỤC

- **Phụ lục A – Danh sách tệp nguồn chính:** Xem cấu trúc thư mục trong `README.md` và lộ trình đọc trong `docs/LEARNING_GUIDE.md`.
- **Phụ lục B – Hướng dẫn phá đảo đủ 7 câu đố:** Xem Mục 7 của `docs/GAME_DESIGN.md`.
- **Phụ lục C – Kịch bản demo trực tiếp:** Xem `docs/DEMO_SCRIPT.md`.
- **Phụ lục D – Bộ 55 câu hỏi vấn đáp:** Xem `docs/DEFENSE_GUIDE.md`.
