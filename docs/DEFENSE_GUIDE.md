# DEFENSE_GUIDE.md – Bộ Tài Liệu Chuẩn Bị Bảo Vệ Đồ Án NT106 (55 Câu Hỏi Vấn Đáp)

---

## PHẦN A – 55 CÂU HỎI VẤN ĐÁP TRỌNG TÂM & ĐÁP ÁN CHUẨN

### Nhóm 1: TCP, UDP & Socket Cơ Bản (Câu 1 – 10)

**1. Sự khác nhau cơ bản giữa TCP và UDP là gì? Vì sao đồ án chọn TCP thay vì UDP?**
- **Đáp:** TCP hướng kết nối, đảm bảo truyền tin cậy, đúng thứ tự và kiểm soát tắc nghẽn; UDP không kết nối, có thể mất gói hoặc đảo thứ tự nhưng độ trễ thấp hơn. Escape Together là game giải đố hợp tác: mọi gói đăng nhập, tin nhắn chat, nhặt vật phẩm, mở khóa câu đố đều **không được mất hay đảo thứ tự**, lưu lượng thấp (< 4 KB/gói), nên TCP là lựa chọn tối ưu.
- **Mã nguồn:** `src/EscapeTogether.Server/Networking/TcpGameServer.cs`, `src/EscapeTogether.Client/Services/GameTcpClient.cs`.

**2. `TcpListener`, `TcpClient` và `NetworkStream` có vai trò gì trong .NET?**
- **Đáp:** `TcpListener` mở socket lắng nghe trên IP:Port và chấp nhận kết nối đến (`AcceptTcpClientAsync`); `TcpClient` đại diện cho một đầu cuối kết nối TCP đã thiết lập; `NetworkStream` là luồng đọc/ghi byte trực tiếp trên socket đó.

**3. Tại sao Server bật `tcpClient.NoDelay = true`?**
- **Đáp:** Tắt thuật toán Nagle (vốn gom các gói tin nhỏ chờ ACK mới gửi) để các gói tin nhỏ như chat hay nhấn hotspot được truyền đi tức thì, giảm độ trễ tương tác. (`ClientConnection.cs` & `GameTcpClient.cs`).

**4. Tại sao Server bind địa chỉ `0.0.0.0` (`IPAddress.Any`) thay vì `127.0.0.1`?**
- **Đáp:** `127.0.0.1` chỉ nhận kết nối từ chính máy đó (loopback). Bind `0.0.0.0` cho phép Server lắng nghe trên mọi card mạng, giúp cả Localhost lẫn các máy tính khác trong mạng LAN kết nối tới được. (`ServerOptions.cs`, `TcpGameServer.cs`).

**5. TCP là "byte stream" nghĩa là gì? Hệ quả trực tiếp của nó khi gửi JSON qua TCP là gì?**
- **Đáp:** TCP không đánh dấu ranh giới giữa các lần gọi `WriteAsync`. Hai gói JSON gửi liên tiếp có thể bị gộp lại thành 1 lần đọc (*coalescing*), hoặc 1 gói JSON lớn bị cắt ra làm nhiều mảnh nhỏ (*fragmentation*). Nếu đọc 1 lần `ReadAsync` rồi deserialize thẳng JSON sẽ bị lỗi `JsonException`.

**6. Đồ án giải quyết bài toán ranh giới gói tin (Message Framing) như thế nào?**
- **Đáp:** Dùng **Length-Prefixed JSON**: trước mỗi payload UTF-8 JSON luôn gắn đúng 4 byte biểu diễn độ dài payload theo thứ tự **Big-Endian** (`MessageFramer.EncodePayload`). Bên nhận đọc đủ 4 byte độ dài rồi lặp `ReadExactAsync` cho tới khi đủ chính xác số byte payload. (`src/EscapeTogether.Shared/Protocol/MessageFramer.cs`).

**7. Tại sao chọn Big-Endian cho 4 byte độ dài?**
- **Đáp:** Big-Endian là chuẩn thứ tự byte mạng (*Network Byte Order* – RFC 1700), giúp giao thức nhất quán, không phụ thuộc kiến trúc CPU (x86 Little-Endian hay ARM/MIPS Big-Endian) nhờ `BinaryPrimitives.WriteInt32BigEndian` / `ReadInt32BigEndian`.

**8. Chuyện gì xảy ra nếu `ReadAsync` chỉ trả về 1 byte mỗi lần? Làm sao chứng minh mã nguồn xử lý được?**
- **Đáp:** `ReadHeaderAsync` và `ReadExactAsync` dùng vòng lặp `while (totalRead < buffer.Length)` cộng dồn số byte đọc được vào `buffer.AsMemory(totalRead, ...)`. Đã chứng minh bằng bài test tự động `ReadEnvelopeAsync_Fragmented1ByteAtATime_ReassemblesHeaderAndPayload` trong `MessageFramerTests.cs`.

**9. Làm sao phân biệt "Client đóng kết nối sạch" với "Client mất kết nối giữa chừng khi đang truyền gói"?**
- **Đáp:** Khi `ReadAsync` trả về `0`: nếu `totalRead == 0` (chưa đọc byte nào của gói mới) thì là đóng kết nối sạch (`ReadEnvelopeAsync` trả về `null`); nếu đã đọc dở `1..3` byte header hoặc đang đọc dở payload thì ném `EndOfStreamException`. (`MessageFramer.cs`).

**10. Tại sao phải đặt giới hạn `MaxMessageSize = 65_536` (64 KB) trên Server?**
- **Đáp:** Ngăn chặn tấn công cạn kiệt bộ nhớ (OOM/DoS): nếu kẻ tấn công gửi 4 byte header giả mạo độ dài 2 GB (`0x7FFFFFFF`), Server chưa đọc payload mà cấp phát `new byte[2GB]` sẽ lập tức sập. Kiểm tra `payloadLength <= 0 || payloadLength > MaxMessageSize` giúp từ chối ngay và đóng kết nối vi phạm.

---

### Nhóm 2: Bất Đồng Bộ, Đa Luồng & Đồng Bộ Hóa (Câu 11 – 20)

**11. Server xử lý nhiều Client kết nối cùng lúc như thế nào?**
- **Đáp:** Vòng `AcceptLoopAsync` liên tục `await _listener.AcceptTcpClientAsync(ct)`. Mỗi khi có Client mới, Server tạo `ClientConnection`, lưu vào `ConcurrentDictionary` và khởi chạy một tác vụ bất đồng bộ `Task.Run(() => ClientReadLoopAsync(connection, ct))` độc lập.

**12. Tại sao dùng `async/await` thay vì tạo 1 Thread hệ điều hành riêng (`new Thread`) cho mỗi Client?**
- **Đáp:** Mỗi OS Thread tốn khoảng ~1 MB stack và chi phí context-switch lớn, trong khi socket hầu hết thời gian ở trạng thái chờ I/O. `async/await` trả luồng về ThreadPool trong lúc chờ I/O mạng (IOCP trên Windows), mở rộng tốt hơn nhiều và tiêu tốn ít tài nguyên.

**13. Điều gì xảy ra nếu 2 luồng cùng gọi `NetworkStream.WriteAsync` trên cùng một kết nối TCP?**
- **Đáp:** Các byte của hai frame (ví dụ phản hồi `SubmitPuzzleResponse` và sự kiện `TimerSync`) có thể bị trộn lẫn (*frame interleaving*), làm hỏng hoàn toàn header 4 byte của khung tiếp theo.

**14. Đồ án ngăn chặn ghi đồng thời hỏng khung bằng cách nào? Tại sao dùng `SemaphoreSlim` thay vì `lock`?**
- **Đáp:** Dùng `SemaphoreSlim _writeLock = new(1, 1)` trong cả `ClientConnection.SendAsync` (Server) và `GameTcpClient.SendEnvelopeInternalAsync` (Client). Phải dùng `SemaphoreSlim` vì từ khóa `lock` của C# không cho phép dùng `await` bên trong thân khối.

**15. Race Condition là gì? Hãy nêu ít nhất 2 vị trí Race Condition trong đồ án và cách đã phòng tránh.**
- **Đáp:** Race condition xảy ra khi nhiều luồng đọc/ghi cùng tài nguyên chia sẻ dẫn đến kết quả sai phụ thuộc thứ tự chạy.
  - *Vị trí 1:* Nhiều người cùng gửi `JoinRoomRequest` vào phòng đang có 1 người → Khóa `_roomsLock` + `room.SyncRoot` đảm bảo kiểm tra `Count < 2` và thêm người là nguyên tử (kiểm chứng bằng `SimultaneousJoinAttempts_ExactlyOneSecondPlayerSucceeds`).
  - *Vị trí 2:* Hết giờ trận đấu xảy ra đúng lúc người chơi nộp đáp án thắng Puzzle 7 → Cả hai nhánh đều tranh giành `lock (room.SyncRoot)`, nhánh thắng khóa sẽ chuyển trạng thái khỏi `Playing` và bật `MatchResultPersisted = true`, nhánh sau tự thoát và không lưu DB lần 2.

**16. Tại sao trong `MessageRouter.cs` không gọi `await conn.SendAsync(...)` khi đang giữ `lock (room.SyncRoot)`?**
- **Đáp:** Gửi mạng có thể chậm nếu bộ đệm TCP của một Client đầy. Giữ khóa trong khi chờ I/O sẽ làm nghẽn toàn bộ phòng (và có thể gây deadlock). Mã nguồn luôn dựng xong snapshot và sao chép danh sách peer trong `lock`, nhả khóa rồi mới gửi mạng bất đồng bộ.

**17. `CancellationToken` được dùng ở những đâu trong dự án?**
- **Đáp:** (1) Dừng `AcceptLoopAsync` và `ClientReadLoopAsync` khi Server nhận `Ctrl+C`; (2) Hủy `RoomTimerLoopAsync` ngay lập tức khi trận đấu kết thúc thắng/thua/hủy; (3) Hủy `ConnectAsync` và `SendRequestAsync` khi quá thời gian timeout trên Client.

**18. Nếu một Client gửi dữ liệu rác hoặc đột ngột sập, các Client khác trên Server có bị ảnh hưởng không?**
- **Đáp:** Không. Toàn bộ vòng đọc của từng kết nối nằm trong `try / catch / finally` riêng tại `TcpGameServer.ClientReadLoopAsync`. Mọi lỗi (`MessageProtocolException`, `IOException`, `Exception`) chỉ đóng và dọn dẹp kết nối lỗi đó. (Đã chứng minh bằng `MalformedFrameFromBadClient_DoesNotCrashServerForHealthyClients`).

**19. Vì sao `ConcurrentDictionary` vẫn cần kết hợp với `lock` ở `RoomManager`?**
- **Đáp:** `ConcurrentDictionary` chỉ đảm bảo nguyên tử cho từng thao tác đơn lẻ (`TryAdd`, `TryGetValue`), không bảo vệ tổ hợp nhiều bước như *"kiểm tra user chưa ở phòng nào + tạo mã không trùng + thêm phòng + gán `CurrentRoomCode`"*. Dùng `_roomsLock` gọn và an toàn hơn.

**20. `PeriodicTimer` trong `RoomTimerLoopAsync` có ưu điểm gì so với `Task.Delay` hay `System.Timers.Timer`?**
- **Đáp:** `PeriodicTimer` tích hợp tự nhiên với `async/await` và `CancellationToken`, không chồng chéo tick (re-entrancy), không gây ngoại lệ ngầm trên luồng callback và giải phóng sạch bằng `using`.

---

### Nhóm 3: Giao Thức Ứng Dụng, Unicast/Broadcast & Room Isolation (Câu 21 – 30)

**21. Giải thích cấu trúc `MessageEnvelope` và vai trò của `RequestId`.**
- **Đáp:** `MessageEnvelope` gồm `Version`, `Type`, `RequestId`, `Payload`. `RequestId` là chuỗi định danh tương quan do Client sinh ra cho mỗi Request; Server gắn nguyên `RequestId` đó vào Response để `GameTcpClient` khớp đúng `TaskCompletionSource` đang `await` ngay cả khi có nhiều sự kiện xen vào giữa.

**22. Phân biệt Request–Response và Server-Pushed Event trong giao thức của đồ án.**
- **Đáp:** Request–Response có `RequestId != null` (ví dụ `LoginRequest` → `LoginResponse`, `SubmitPuzzleRequest` → `SubmitPuzzleResponse`). Server-Pushed Event do Server chủ động đẩy xuống với `RequestId == null` (ví dụ `ChatMessageReceived`, `PuzzleSolved`, `ObjectUnlocked`, `TimerSync`, `GameEnded`).

**23. Phân biệt Application-level Unicast và Room-scoped Broadcast trong dự án.**
- **Đáp:** Unicast gửi tới đúng 1 `ClientConnection` (như `InteractObjectResponse`, `InspectItemResponse`, hoặc `GameStateUpdated` được lọc riêng từng vai trò). Room-scoped Broadcast lặp qua `room.Players` đang kết nối của duy nhất phòng đó để phát `ChatMessageReceived`, `RoomStateUpdated`, `PuzzleSolved`.

**24. Làm thế nào đảm bảo tin nhắn hoặc sự kiện của Phòng A không bao giờ rò rỉ sang Phòng B?**
- **Đáp:** Mỗi `ClientConnection` chỉ gắn với tối đa 1 `CurrentRoomCode`. Khi xử lý chat hay sự kiện game, `MessageRouter` chỉ tra cứu đúng `GameRoom` tương ứng rồi duyệt `room.Players` của riêng phòng đó. Đã kiểm chứng qua `MultipleIndependentRooms_ChatIsStrictlyScopedToOwnRoom`.

**25. Phòng bị bỏ trống (cả 2 người rời đi hoặc mất mạng) được dọn dẹp ra sao?**
- **Đáp:** `RemovePlayerFromRoomAsync` xóa người chơi khỏi `room.Players`, sau đó gọi `_roomManager.TryRemoveEmptyRoom(roomCode)`. Nếu không còn người chơi kết nối, Server hủy timer và xóa `GameRoom` khỏi `_rooms` để tránh rò rỉ bộ nhớ.

**26. Nếu Chủ phòng (Owner) rời khỏi phòng chờ trước khi bắt đầu thì sao?**
- **Đáp:** `RemovePlayerFromRoomAsync` tự động chuyển `room.OwnerUserId` sang người chơi còn lại (`room.Players[0].UserId`) và phát `RoomStateUpdated` để phòng tiếp tục hoạt động bình thường.

**27. Server có sử dụng `Ping`/`Pong` hay cơ chế gì để phát hiện Client ngắt kết nối?**
- **Đáp:** Có hỗ trợ `Ping`/`Pong`, đồng thời vòng đọc `ReadEnvelopeAsync` trên TCP sẽ lập tức nhận EOF (`0` byte) hoặc `IOException` khi kết nối đóng/reset, kích hoạt khối `finally` gọi `HandleDisconnectAsync`.

**28. Điều gì xảy ra nếu một người chơi mất kết nối giữa lúc trận đấu đang diễn ra (`RoomState.Playing`)?**
- **Đáp:** `RemovePlayerFromRoomAsync` gọi `room.Engine.TryAbort()`, hủy timer, lưu kết quả `MatchResult.Aborted` vào SQLite đúng 1 lần, đồng thời đẩy `PlayerDisconnected` (`MatchAborted = true`) và `GameEnded` (`Aborted`) sang người chơi còn lại để chuyển màn hình an toàn.

**29. Tại sao `GameStarted` và `GameStateUpdated` không gửi chung 1 payload giống hệt nhau cho cả 2 người?**
- **Đáp:** Vì tính bất đối xứng và chống gian lận: nếu gửi chung 1 payload chứa toàn bộ đối tượng của cả 2 phòng thì Client của Scientist có thể đọc lén manh mối của Operator bằng công cụ debug. `GameSessionEngine.BuildSnapshotFor(role)` lọc chỉ trả về đối tượng và kho đồ thuộc đúng vai trò người nhận.

**30. Giải thích cơ chế chống spam (`RateLimiter`) trên Server.**
- **Đáp:** Mỗi `ClientConnection` sở hữu một `RateLimiter` cửa sổ trượt (mặc định 120 gói / 10 giây). Nếu Client gửi vượt ngưỡng, `MessageRouter` lập tức trả về `ErrorPayload("RATE_LIMITED")` mà không xử lý tiếp hay làm sập kết nối.

---

### Nhóm 4: Kiến Trúc Authoritative, Logic 7 Câu Đố & Bảo Mật (Câu 31 – 42)

**31. "Authoritative Server" nghĩa là gì? Chứng minh dự án thực sự là Authoritative Server.**
- **Đáp:** Server là nguồn chân lý duy nhất. Trong dự án: toàn bộ đáp án 7 câu đố (`LabContentCatalog.ValidateAnswer`), manh mối riêng tư, kho đồ, điều kiện tiên quyết, bộ đếm 30 phút (`DeadlineUtc`), gợi ý và lưu kết quả chỉ nằm trong `EscapeTogether.Server`. `EscapeTogether.Shared` và `EscapeTogether.Client` không hề chứa bất kỳ đáp án nào.

**32. Nếu một sinh viên tự sửa mã Client để gửi trực tiếp `SubmitPuzzleRequest("final_escape", "OMEGA-72")` ngay giây đầu tiên thì Server xử lý thế nào?**
- **Đáp:** Server kiểm tra `IsPuzzleUnlocked("final_escape")` → thấy Puzzle 5 và Puzzle 6 chưa nằm trong `_solvedPuzzles` → từ chối ngay lập tức (`Success = false`: *"Chưa hoàn thành các câu đố tiên quyết"*). Đã có test `bypassP7` chứng minh.

**33. Nếu Operator biết đáp án Puzzle 1 (`4179`) và gửi gói `SubmitPuzzleRequest` giả mạo lên Server thì sao?**
- **Đáp:** Server kiểm tra `puzzle.SolverRole != PlayerRole.None && puzzle.SolverRole != role` (lấy `role` từ `RoomPlayer` trên Server, không lấy từ Client) → từ chối ngay. Đã kiểm chứng trong `WrongRoleSubmission_AndProgressive3LevelHints_AreEnforcedByServer`.

**34. Làm sao ngăn Client giả mạo `UserId` hoặc `Username` của người khác khi gửi Chat hoặc xem Lịch sử?**
- **Đáp:** Các DTO như `SendChatRequest`, `GetMatchHistoryRequest`, `CreateRoomRequest` thậm chí không có trường `UserId`/`Username`. Server luôn lấy danh tính trực tiếp từ `ClientConnection.UserId` đã được gắn sau `HandleLoginAsync`.

**35. Giải thích đồ thị phụ thuộc 7 câu đố và cơ chế mở khóa liên phòng (Cross-room Unlocking).**
- **Đáp:** Hai nhánh song song: `P1 (Giải mã ký hiệu) → P3 (Công thức dung dịch) → P5 (Tín hiệu Radio)` và `P2 (Khôi phục điện) → P4 (Mật khẩu an ninh) → P6 (Thí nghiệm bí mật)`, hội tụ tại `P7 (Thoát hiểm kép)`. Ví dụ: Scientist giải xong P1 sẽ mở khóa `op_formula_manual` bên phòng Operator; Operator giải xong P2 sẽ cấp điện mở `sci_lab_monitor` bên phòng Scientist (`ApplyPuzzleRewardsAndUnlocks`).

**36. Điều gì đảm bảo Câu đố 7 bắt buộc CẢ HAI người chơi phải hợp tác?**
- **Đáp:** Giải P5 thưởng `OMEGA-72` cho **Operator**, giải P6 thưởng `SIGMA-48` cho **Scientist**. Nhưng ở P7, **Scientist** phải nhập `OMEGA-72` vào Chốt A và **Operator** phải nhập `SIGMA-48` vào Chốt B (`FinalScientistConfirmed && FinalOperatorConfirmed`). Cả hai buộc phải đọc mã cho nhau và cùng xác nhận mới thắng.

**37. Kho đồ (Inventory) được bảo mật trên Server như thế nào?**
- **Đáp:** Danh sách vật phẩm của mỗi vai trò nằm trong `_inventories[role]` trên `GameSessionEngine`. Server kiểm tra chống nhặt trùng (`_collectedObjects`), kiểm tra quyền sở hữu khi `InspectItem` và `UseItem`, kiểm tra đúng `TargetObjectId` và tự tiêu hao vật phẩm khi `ConsumedOnUse == true`.

**38. Đồng hồ đếm ngược 30 phút đồng bộ giữa Server và Client như thế nào để chống gian lận chỉnh giờ máy Client?**
- **Đáp:** Server lưu mốc `DeadlineUtc = DateTime.UtcNow.AddSeconds(1800)` và gửi `TimerSync` định kỳ (mỗi 5 giây, và mỗi 1 giây ở 10 giây cuối). Dù Client có chỉnh đồng hồ Windows lùi lại 1 tiếng, `RoomTimerLoopAsync` trên Server vẫn hết giờ đúng theo đồng hồ Server và gửi `GameEnded(Lost)`.

**39. Hệ thống gợi ý (Hint System) hoạt động ra sao và có làm lộ đáp án không mong muốn không?**
- **Đáp:** Mỗi câu đố có 3 cấp gợi ý tăng dần (1: định hướng chung → 2: chi tiết hơn → 3: hướng dẫn mạnh). Server lưu `_puzzleHintsRevealed[puzzleId]` và cộng `HintCount` (tối đa 3 lần/câu đố, yêu cầu thêm sẽ lặp lại mức 3 mà không cộng trùng). Gợi ý không bao giờ tự mở khóa hay tự đánh dấu hoàn thành câu đố.

**40. Quá trình băm mật khẩu trong `PasswordHasher.cs` hoạt động như thế nào?**
- **Đáp:** Dùng `Rfc2898DeriveBytes.Pbkdf2` với thuật toán `SHA-256`, **salt ngẫu nhiên 16 byte** cho từng tài khoản (nên 2 tài khoản cùng mật khẩu có 2 chuỗi hash hoàn toàn khác nhau), **100.000 vòng lặp** để chống brute-force, và so sánh bằng `CryptographicOperations.FixedTimeEquals` để chống timing attack.

**41. Tại sao không nên đăng nhập cùng 1 tài khoản từ 2 máy Client cùng lúc?**
- **Đáp:** Vì 1 `UserId` tham gia cùng 1 phòng với chính mình sẽ phá vỡ cơ chế phân vai 2 người chơi và lịch sử `MatchParticipants` (có ràng buộc `UNIQUE(MatchId, UserId)`). Server dùng `_activeUserConnections` từ chối đăng nhập trùng phiên đang hoạt động.

**42. Việc chưa mã hóa TLS trên Raw TCP có rủi ro gì? Trong thực tế phải làm gì để khắc phục?**
- **Đáp:** Trên mạng công cộng/Wi-Fi không tin cậy, kẻ nghe lén (Wireshark) có thể đọc được gói tin JSON rõ (gồm cả mật khẩu đăng nhập). Vì vậy dự án giới hạn rõ chỉ demo trên Localhost/LAN với tài khoản thử nghiệm; khi đưa ra Internet cần bọc `NetworkStream` trong `SslStream` với chứng chỉ TLS 1.3.

---

### Nhóm 5: Cơ Sở Dữ Liệu, WPF/MVVM, Kiểm Thử & Triển Khai (Câu 43 – 55)

**43. Giải thích lược đồ 3 bảng SQLite trong `AppDbContext.cs` và lý do tách `MatchParticipants`.**
- **Đáp:** Quan hệ giữa `Users` và `Matches` là **nhiều–nhiều (N–N)** (1 người chơi nhiều trận, 1 trận có 2 người chơi với 2 vai trò khác nhau). Bảng trung gian `MatchParticipants` phân rã quan hệ N–N thành hai quan hệ 1–N và lưu thêm thuộc tính `PlayerRole` của từng người trong trận đó.

**44. Tại sao không dùng chung 1 biến `AppDbContext` duy nhất cho toàn bộ Server?**
- **Đáp:** `DbContext` của EF Core **không hỗ trợ đa luồng (not thread-safe)**; 2 Client đăng nhập hoặc lưu trận đồng thời trên cùng một `DbContext` sẽ gây ngoại lệ `InvalidOperationException`. Dự án dùng `AppDbContextFactory` tạo mới `AppDbContext` riêng cho từng thao tác ngắn hạn, kết hợp SQLite `WAL mode`.

**45. Tại sao trạng thái phòng chơi đang diễn ra không lưu xuống SQLite ở mỗi lần người chơi click?**
- **Đáp:** Lưu trạng thái tạm thời trong RAM (`RoomManager`) giúp độ trễ cực thấp, đơn giản hóa giao dịch và tránh khóa ghi file SQLite liên tục; chỉ dữ liệu cần bền vững (`Users` và kết quả trận đã kết thúc) mới ghi vào SQLite.

**46. Kiến trúc Simple MVVM trong `EscapeTogether.Client` hoạt động như thế nào?**
- **Đáp:** `Views` (XAML) chỉ chịu trách nhiệm hiển thị và gắn Binding; `ViewModels` (`MainViewModel`, `GameplayViewModel`) triển khai `INotifyPropertyChanged` (`ObservableObject`) và cung cấp `ICommand` (`RelayCommand`, `AsyncRelayCommand`); `Services` (`GameTcpClient`, `AudioService`, `SettingsService`) lo mạng, âm thanh và cấu hình.

**47. Tại sao trong `MainViewModel.OnServerEventReceived` phải gọi `Application.Current.Dispatcher.BeginInvoke`?**
- **Đáp:** Vì `GameTcpClient.ReceiveLoopAsync` chạy trên luồng nền (ThreadPool). Trong WPF, mọi thành phần UI và `ObservableCollection` gắn với UI chỉ được cập nhật trên **UI Thread (Dispatcher Thread)**, nếu sửa trực tiếp từ luồng nền sẽ gây lỗi crash ứng dụng.

**48. Làm thế nào để các vùng nhấn (Hotspot) trên hình nền phòng không bị lệch khi phóng to/thu nhỏ cửa sổ từ `1366×768` lên `1920×1080`?**
- **Đáp:** Server định nghĩa tọa độ hotspot theo hệ chuẩn hóa `0.0..1.0`. Client chiếu lên cùng một `Canvas Width="1600" Height="900"` chứa cả ảnh nền `16:9` lẫn các nút hotspot, rồi bọc toàn bộ trong `<Viewbox Stretch="Uniform">` để co giãn đồng tỷ lệ tuyệt đối.

**49. Nếu máy tính không có loa hoặc thiếu file âm thanh thì ứng dụng Client có bị crash không?**
- **Đáp:** Không. `AudioService` kiểm tra `File.Exists` trước khi mở và bao bọc mọi thao tác `MediaPlayer` trong `try/catch` an toàn, đảm bảo âm thanh chỉ là trải nghiệm phụ trợ không bao giờ làm sập game.

**50. Tại sao `EscapeTogether.Client` không được tham chiếu tới `EscapeTogether.Server`?**
- **Đáp:** Để giữ ranh giới kiến trúc chặt chẽ: Client chỉ biết hợp đồng giao tiếp chung trong `EscapeTogether.Shared`. Nhờ đó đáp án câu đố và mã kết nối SQLite hoàn toàn không có mặt trong bản phân phối Client.

**51. Bộ kiểm thử tự động trong `EscapeTogether.Tests` đã kiểm thử những gì? Chúng có chạy trên TCP thật không?**
- **Đáp:** Có 22 bài test xUnit kiểm tra đầy đủ: Framing (phân mảnh 1 byte, gộp gói, vượt 64 KB, JSON lỗi, EOF, ghi đồng thời 6 Client), Auth & PBKDF2, Lobby & race condition 5 người tranh 1 chỗ, cô lập phòng, phá đảo đủ 7 câu đố, hết giờ, ngắt kết nối đột ngột và Rate Limiter. Hầu hết test tích hợp chạy trên **`TcpGameServer` thật + `TcpClient` thật + SQLite thật** (22/22 Passed).

**52. Khi triển khai demo qua LAN cần lưu ý những cấu hình mạng nào?**
- **Đáp:** Hai máy phải chung lớp mạng LAN/Wi-Fi (không bật AP Isolation), máy chạy Server mở cho phép Windows Defender Firewall ở cổng TCP `5500` (Inbound Private), hai máy Client nhập đúng IPv4 LAN của máy chủ trong mục Cài Đặt.

**53. Bản đóng gói `release/` là Framework-dependent hay Self-contained? Ưu nhược điểm là gì?**
- **Đáp:** Bản đóng gói hiện tại là **Framework-dependent (`win-x64`)** — dung lượng rất nhẹ (vài MB thay vì >150 MB), yêu cầu máy chạy đã cài .NET 10 Runtime / Windows Desktop Runtime 10 (có thể chuyển sang `--self-contained true` dễ dàng nếu cần chạy trên máy trắng chưa cài .NET).

**54. Những hạn chế hiện tại của phiên bản 1.0 là gì?**
- **Đáp:** (1) Chưa bật mã hóa TLS (`SslStream`) cho kết nối mạng công cộng; (2) Chưa có cơ chế Reconnect (kết nối lại tiếp tục trận cũ khi rớt mạng tạm thời — hiện tại sẽ hủy an toàn `Aborted`); (3) Mới có 1 chương truyện (7 câu đố) và chưa kiểm thử thực tế trên 2 máy LAN vật lý riêng biệt trong môi trường build này.

**55. Nếu có thêm thời gian, bạn sẽ mở rộng đồ án theo hướng nào?**
- **Đáp:** (1) Bọc `SslStream` (TLS 1.3) cho giao tiếp TCP; (2) Bổ sung thời gian chờ Reconnect 30 giây trước khi hủy trận; (3) Hỗ trợ chọn nhiều Chapter (đọc kịch bản câu đố từ file cấu hình JSON trên Server); (4) Tích hợp bảng xếp hạng thời gian phá đảo nhanh nhất (Leaderboard) từ SQLite.

---

## PHẦN B – BÀI TẬP THỰC HÀNH TỰ CHỈNH SỬA MÃ NGUỒN (CHO SINH VIÊN)

1. **Bài tập 1 (Dễ – UI & Gameplay):** Thêm hiển thị số lần nhập sai đáp án trên màn hình Chiến thắng bằng cách thêm trường `WrongAttempts` vào `GameSessionEngine`, `GameEndedEvent` và `VictoryView.xaml`.
2. **Bài tập 2 (Trung bình – Giao thức & Lobby):** Bổ sung tính năng **Đổi vai (Swap Roles)** trong Lobby để chủ phòng chọn ai làm Scientist / ai làm Operator trước khi nhấn Bắt đầu.
3. **Bài tập 3 (Nâng cao – Networking):** Thêm gói tin `Ping` định kỳ mỗi 15 giây từ Client (`GameTcpClient`) để đo độ trễ RTT (ms) hiển thị lên góc phải thanh HUD của `GameplayView.xaml`.
4. **Bài tập 4 (Nâng cao – Bảo mật):** Viết thử một nhánh nhánh phụ bọc `SslStream` với chứng chỉ self-signed cho kết nối giữa `TcpGameServer` và `GameTcpClient`.

---

## PHẦN C – GỢI Ý CẤU TRÚC SLIDE THUYẾT TRÌNH (10 PHÚT)

1. **Slide 1 (0:30):** Giới thiệu đề tài, mục tiêu môn NT106 & Demo trailer ngắn (ảnh Splash/Login/2 Phòng).
2. **Slide 2 (1:00):** Tổng quan bài toán trò chơi hợp tác bất đối xứng (*Two rooms. Two players. One way out.*).
3. **Slide 3 (1:30):** Kiến trúc Authoritative Client–Server & Phân tách 4 Project (`Shared`, `Server`, `Client`, `Tests`).
4. **Slide 4 (2:00):** Thiết kế giao thức Raw TCP + Length-Prefixed JSON (4-byte Big-Endian), xử lý phân mảnh & `SemaphoreSlim`.
5. **Slide 5 (1:30):** Đa luồng, đồng bộ phòng chơi (`SyncRoot`), SQLite EF Core & bảo mật PBKDF2-SHA256.
6. **Slide 6 (3:00):** **Demo trực tiếp** 1 Server + 2 Client (Login → Lobby → Chat → Giải 2 câu đố + hiệu ứng liên phòng → Xem lịch sử SQLite & Log Server).
7. **Slide 7 (0:30):** Kết quả kiểm thử tự động (22/22 Passed), hạn chế, hướng phát triển & Hỏi đáp.
