# TESTING.md – Chiến Lược & Kết Quả Kiểm Thử Thực Tế

## 1. Chiến Lược Kiểm Thử
Dự án kết hợp 3 tầng kiểm thử:
1. **Kiểm thử tự động xUnit (`tests/EscapeTogether.Tests`):** Kiểm thử đơn vị cho Framing/PBKDF2 và kiểm thử tích hợp trên **`TcpGameServer` thật + `TcpClient` thật + SQLite thật** (dùng cổng tạm `127.0.0.1:0` và DB tạm độc lập cho mỗi bài test).
2. **Kiểm thử tiến trình thực thi thực tế (Live Process Smoke Test):** Khởi chạy nhị phân biên dịch `EscapeTogether.Server.exe` và kết nối đồng thời 2 socket TCP thực tế (tài khoản demo), đồng thời khởi chạy 2 tiến trình `EscapeTogether.Client.exe` WPF độc lập và chụp ảnh màn hình cửa sổ thực để kiểm tra trực quan (Visual QA).
3. **Checklist kiểm thử LAN thủ công trên 2 máy vật lý:** Do môi trường hiện tại là 1 máy Windows duy nhất, kiểm thử LAN vật lý trên 2 PC được tách riêng thành danh mục kiểm tra thủ công cho sinh viên thực hiện trước khi bảo vệ.

---

## 2. Danh Sách & Kết Quả Thực Tế 22 Automated Tests (xUnit)

**Lệnh thực thi thực tế:** `dotnet test EscapeTogether.sln --verbosity minimal`
**Kết quả ghi nhận:** **`Passed: 27 | Failed: 0 | Skipped: 0 | Total: 27 | Duration: 7 s`** (0 Warnings, 0 Errors) — gồm **22 test bản LAN Raw TCP** và **5 test bản Internet WebSocket/HTTPS**.

| Tệp kiểm thử | Tên bài kiểm thử | Kịch bản xác minh | Kết quả |
|---|---|---|---|
| `MessageFramerTests.cs` | `EncodeAndDecode_ValidMessage_UsesBigEndian4ByteLengthPrefix` | Kiểm tra byte-by-byte header 4 byte Big-Endian & UTF-8 tiếng Việt + ký hiệu | **Passed** |
| `MessageFramerTests.cs` | `ReadEnvelopeAsync_Fragmented1ByteAtATime_ReassemblesHeaderAndPayload` | Giả lập phân mảnh TCP 1 byte mỗi lần `ReadAsync` | **Passed** |
| `MessageFramerTests.cs` | `ReadEnvelopeAsync_MultipleCoalescedFramesInOneBuffer_DecodesAllInOrder` | Gộp 3 khung liên tiếp trong cùng buffer, đọc từng 7 byte | **Passed** |
| `MessageFramerTests.cs` | `ReadEnvelopeAsync_InvalidOrOversizedLength_ThrowsProtocolViolation` (×3: `0`, `-42`, `65537`) | Từ chối độ dài 0, âm và vượt quá 64 KB | **Passed** (3/3) |
| `MessageFramerTests.cs` | `ReadEnvelopeAsync_MalformedJson_ThrowsProtocolViolation` | Bắt JSON lỗi định dạng | **Passed** |
| `MessageFramerTests.cs` | `ReadEnvelopeAsync_TruncatedMidHeaderOrMidPayload_ThrowsEndOfStream` | Ngắt kết nối giữa header hoặc giữa payload ném `EndOfStreamException` | **Passed** |
| `MessageFramerTests.cs` | `RealTcpServer_ConcurrentConnectionsAndConcurrentOutgoingWrites_ZeroCorruption` | 6 Client thật bắn đồng thời 120 gói tin TCP, không hỏng khung | **Passed** |
| `AuthenticationAndSecurityTests.cs` | `PasswordHasher_HashesWithUniqueSaltAndVerifiesCorrectly` | Salt ngẫu nhiên duy nhất, không lộ mật khẩu gốc, xác minh đúng/sai | **Passed** |
| `AuthenticationAndSecurityTests.cs` | `AuthLifecycle_RegisterDuplicateLoginInvalidPasswordAndLogout_WorkCorrectly` | Đăng ký, chặn trùng (không phân biệt hoa thường), sai MK, chặn trùng phiên, đăng xuất | **Passed** |
| `AuthenticationAndSecurityTests.cs` | `UnauthorizedRequests_AreRejectedBeforeLogin` | Chặn `CreateRoom`, `GetMatchHistory`, `InteractObject` khi chưa đăng nhập | **Passed** |
| `AuthenticationAndSecurityTests.cs` | `MalformedFrameFromBadClient_DoesNotCrashServerForHealthyClients` | 1 Client gửi header gian lận 999.999 byte không ảnh hưởng Client khác | **Passed** |
| `LobbyAndChatTests.cs` | `LobbyFlow_FullRoomRejection_ReadyAndStartConditions_AndCleanup` | Mã phòng sai, phòng đủ 2 người chặn người thứ 3, điều kiện Ready/Owner, dọn phòng trống | **Passed** |
| `LobbyAndChatTests.cs` | `SimultaneousJoinAttempts_ExactlyOneSecondPlayerSucceeds` | 5 Client cùng gửi `JoinRoomRequest` đồng thời → đúng 1 thành công, 4 bị từ chối | **Passed** |
| `LobbyAndChatTests.cs` | `MultipleIndependentRooms_ChatIsStrictlyScopedToOwnRoom` | Chat phòng A không bao giờ rò rỉ sang phòng B; chặn tin rỗng | **Passed** |
| `EndToEndGameplayTests.cs` | `Complete7PuzzleCooperativeWalkthrough_EnforcesSecurityAndPersistsVictoryHistory` | Phá đảo đủ 7 câu đố qua TCP thật: cô lập manh mối, chặn vượt tiên quyết, kho đồ, gợi ý, giải P1+P2 song song, P7 2 người, lưu SQLite đúng 1 lần, quay về sảnh | **Passed** |
| `EndToEndGameplayTests.cs` | `TimerExpiration_TriggersDefeatAndPersistsLostMatchOnce` | Hết giờ 2 giây tự kết thúc `Lost` và lưu DB đúng 1 lần | **Passed** |
| `EndToEndGameplayTests.cs` | `UnexpectedDisconnectionDuringMatch_AbortsSafelyAndNotifiesPartner` | Ngắt socket Operator đột ngột → Scientist nhận `PlayerDisconnected` + `GameEnded(Aborted)` + lưu DB | **Passed** |
| `SecurityAndEdgeCaseTests.cs` | `InputValidation_RejectsInvalidUsernamePasswordAndOversizedChat` | Từ chối username ngắn/ký tự lạ, mật khẩu ngắn, chat > 300 ký tự | **Passed** |
| `SecurityAndEdgeCaseTests.cs` | `WrongRoleSubmission_AndProgressive3LevelHints_AreEnforcedByServer` | Operator không thể giải hộ P1 dù biết đáp án; gợi ý 1→2→3 không đếm trùng và không tự giải | **Passed** |
| `SecurityAndEdgeCaseTests.cs` | `RateLimiter_RejectsExcessiveBurstWithoutCrashingServer` | Gửi burst vượt ngưỡng trả mã `RATE_LIMITED` an toàn | **Passed** |
| `InternetWebSocketTests.cs` | `HealthEndpoint_ReturnsOkJsonForCloudPaaSProbes` | Kiểm tra `GET /health` trả HTTP 200 JSON cho Render / Railway / Fly.io | **Passed** |
| `InternetWebSocketTests.cs` | `InternetWebSocket_FullAuthLobbyChatAndCrossRoomUnlock_WorksCleanly` | Auth, Lobby, Chat, Ping/Pong, Puzzle 1 & mở khóa liên phòng qua WebSocket thật | **Passed** |
| `InternetWebSocketTests.cs` | `InternetWebSocket_ReconnectWithinGracePeriod_ResumesActiveMatchSeamlessly` | Rớt WebSocket giữa trận → giữ chỗ → `ResumeSessionRequest` tiếp tục chơi liền mạch | **Passed** |
| `InternetWebSocketTests.cs` | `InternetWebSocket_GracePeriodExpires_AbortsMatchSafelyAndPersistsOnce` | Quá thời gian grace period → tự hủy `Aborted` và lưu SQLite đúng 1 lần | **Passed** |
| `InternetWebSocketTests.cs` | `InternetWebSocket_OversizedFrameOver64KB_DoesNotCrashHealthyClients` | Khung WebSocket > 64 KB bị chặn an toàn, không ảnh hưởng Client khác | **Passed** |

---

## 3. Các Lỗi Thực Tế Đã Phát Hiện & Sửa Trong Quá Trình Kiểm Thử

1. **Đường dẫn ProjectReference trong `EscapeTogether.Tests.csproj`:** Lần restore đầu tiên báo thiếu `tests\EscapeTogether.Shared` thay vì `..\..\src\EscapeTogether.Shared` → Đã sửa và restore sạch.
2. **Cảnh báo bảo mật NuGet `NU1903` trên `SQLitePCLRaw.lib.e_sqlite3 2.1.11`:** Khi dùng `Microsoft.EntityFrameworkCore.Sqlite 10.0.0` phát sinh cảnh báo bảo mật mức cao → Đã nâng cấp lên `10.0.*`, triệt tiêu hoàn toàn cảnh báo `NU1903`.
3. **Trùng tên `ProtocolViolationException` với `System.Net.ProtocolViolationException`:** Gây lỗi biên dịch `CS0104` tại `TcpGameServer.cs` → Đã đổi tên thành `MessageProtocolException` nhất quán toàn giải pháp.
4. **Converter sai kiểu cho `IsEnabled` trên `LoginView.xaml`:** Nút đăng nhập trỏ nhầm `BoolToVis` thay vì nghịch đảo `bool` → Đã bổ sung `InverseBoolConverter` (`InvBool`).
5. **Tệp `btn_click.wav` bị rỗng payload (44 byte):** Do PowerShell làm phẳng mảng 1 phần tử lúc tổng hợp → Đã tổng hợp lại thành 2.470 byte WAV chuẩn.
6. **Kích thước cửa sổ mặc định ở tỷ lệ DPI 125%:** Khi chụp ảnh màn hình thực tế phát hiện cửa sổ `1366×768` DIP phóng lên `1707×960` vật lý dễ tràn màn hình laptop `1366×768` có DPI 125% → Đã tối ưu mặc định về `1280×720` (`MinWidth=1000`, `MinHeight=600`) và kiểm chứng lại bằng ảnh chụp DPI-aware không bị cắt mép.

---

## 4. Phạm Vi Đã Kiểm Chứng vs. Chưa Kiểm Chứng Thủ Công

- **Đã kiểm thử tự động (22/22 Passed):** Framing, bảo mật, xác thực, phòng chờ, chat, cô lập phòng, trọn bộ 7 câu đố, kho đồ, gợi ý, hết giờ, ngắt kết nối, lưu lịch sử SQLite.
- **Đã kiểm chứng thực thi thực tế cục bộ:** Chạy `EscapeTogether.Server.exe` thật (seed tài khoản demo, đăng nhập 2 TCP socket, tạo/vào phòng), khởi chạy đồng thời 2 tiến trình WPF `EscapeTogether.Client.exe` ổn định, chụp ảnh màn hình thật `Splash` và `Login`, kiểm chứng bản đóng gói `release/`.
- **Chưa kiểm thử trên phần cứng thật (cần sinh viên thực hiện):**
  - Chơi tương tác chuột đầy đủ xuyên suốt 7 câu đố bằng tay trên 2 cửa sổ WPF.
  - Chạy thực tế qua mạng **LAN trên 2 máy tính vật lý khác nhau** (kiểm tra Windows Defender Firewall cổng TCP 5500).

---

## 5. Checklist Kiểm Thử LAN Thủ Công (2 Máy Tính Vật Lý)
- [ ] Máy A & Máy B kết nối cùng một router Wi-Fi / LAN (không bật AP Isolation).
- [ ] Máy A chạy `.\scripts\start-server.ps1` (hoặc `release\server\EscapeTogether.Server.exe`) và cho phép Firewall Private Network ở cổng `5500`.
- [ ] Ghi lại địa chỉ IPv4 LAN hiển thị trên console Server (ví dụ `192.168.1.x`).
- [ ] Trên Máy B, chạy `ping <IP_Máy_A>` hoặc `Test-NetConnection <IP_Máy_A> -Port 5500` xác nhận `TcpTestSucceeded : True`.
- [ ] Mở Client trên cả 2 máy → Cài Đặt → nhập `<IP_Máy_A>` và cổng `5500` → Lưu.
- [ ] Chơi thử ít nhất 1 trận đầy đủ từ Đăng nhập → Sảnh → Chat → 7 Câu đố → Thắng → Kiểm tra Lịch sử trận đấu trên cả 2 máy.
- [ ] Thử ngắt Wi-Fi trên Máy B giữa trận để xác minh Máy A nhận thông báo hủy an toàn và Server không bị treo.
