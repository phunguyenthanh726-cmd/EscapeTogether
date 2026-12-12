# LEARNING_GUIDE.md – Lộ Trình Học Ngược Mã Nguồn (Reverse Learning Guide)

Tài liệu này được biên soạn theo phương pháp **Reverse Learning**: thay vì đọc lý thuyết rời rạc, bạn sẽ học từng khái niệm C#, lập trình mạng TCP, bất đồng bộ, SQLite và WPF thông qua chính **mã nguồn thực tế của dự án Escape Together – The Forgotten Lab**.

---

## CẤP ĐỘ 1 – Nền Tảng C# & OOP (C# Fundamentals)

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Shared/Enums/GameEnums.cs`
  - `src/EscapeTogether.Shared/DTOs/AuthDtos.cs`, `LobbyDtos.cs`, `GameDtos.cs`
  - `src/EscapeTogether.Server/Game/GameDefinitions.cs`
  - `src/EscapeTogether.Server/Game/LabContentCatalog.cs`
- **Lớp / Thành phần tiêu biểu:** `PlayerRole`, `RoomState`, `RoomObjectDto`, `ServerObjectDefinition`, `LabContentCatalog.ValidateAnswer`.
- **Luồng thực thi & Giải thích kỹ thuật:**
  - `enum` giúp biểu diễn tập trạng thái hữu hạn an toàn kiểu (`Waiting`, `Ready`, `Playing`, `Won`, `Lost`, `Aborted`) thay vì dùng chuỗi tự do dễ sai chính tả.
  - Các lớp DTO dùng `sealed class` với property `get; set;` và `required init` (`ServerObjectDefinition`) để đảm bảo đối tượng cấu hình bất biến sau khi khởi tạo.
  - `LabContentCatalog` dùng `Dictionary<string, ServerObjectDefinition>` với `StringComparer.OrdinalIgnoreCase` để tra cứu đối tượng theo `Id` trong $O(1)$ và dùng `switch expression` trong `ValidateAnswer`.
- **Gợi ý đặt Breakpoint:** Đặt breakpoint tại `LabContentCatalog.ValidateAnswer` (`src/EscapeTogether.Server/Game/LabContentCatalog.cs`), chạy test `Complete7PuzzleCooperativeWalkthrough` bằng *Debug Test* để quan sát giá trị `puzzleId`, `submitterRole`, `rawAnswer`.
- **Lỗi thường gặp:** So sánh chuỗi bằng `==` mà quên chuẩn hóa chữ hoa/thường hoặc khoảng trắng đầu cuối (`Trim().ToUpperInvariant()`).
- **Bài tập thực hành:** Thử bổ sung một cách viết hợp lệ khác cho Puzzle 4 (ví dụ chấp nhận `HELIX 1984 X9` có dấu cách) rồi viết thêm 1 `[Fact]` trong `EndToEndGameplayTests.cs` để kiểm chứng.
- **Câu hỏi tự kiểm tra:**
  - *Hỏi:* Vì sao các lớp dữ liệu cấu hình trong `LabContentCatalog` dùng `init` thay vì `set`?
  - *Đáp:* Để ngăn mã ở nơi khác vô tình sửa đổi dữ liệu câu đố gốc trong lúc nhiều phòng đang dùng chung danh mục tĩnh đó.

---

## CẤP ĐỘ 2 – Nền Tảng Lập Trình Mạng (Networking Fundamentals)

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Server/Networking/TcpGameServer.cs`
  - `src/EscapeTogether.Server/Networking/ClientConnection.cs`
  - `src/EscapeTogether.Client/Services/GameTcpClient.cs`
  - `src/EscapeTogether.Server/Program.cs` (`GetLocalIPv4Addresses`)
- **Lớp / Phương thức tiêu biểu:** `TcpListener`, `TcpClient`, `NetworkStream`, `TcpGameServer.StartAsync`, `AcceptLoopAsync`, `GameTcpClient.ConnectAsync`.
- **Luồng thực thi & Giải thích kỹ thuật:**
  - **IP & Port:** Server lắng nghe trên `0.0.0.0:5500` (`IPAddress.Any`) để chấp nhận cả kết nối nội bộ (`127.0.0.1`) lẫn các máy trong mạng LAN (`192.168.x.x`).
  - **Vì sao chọn TCP thay vì UDP:** Trò chơi giải đố đòi hỏi **độ tin cậy 100% và đúng thứ tự** (tin nhắn chat, lệnh mở khóa thiết bị, nộp đáp án không được phép mất gói hay đảo thứ tự); lưu lượng mỗi gói rất nhỏ (< 4 KB) nên TCP lý tưởng hơn UDP.
  - **Tắt thuật toán Nagle (`tcpClient.NoDelay = true`):** Giảm độ trễ gửi các gói nhỏ như tin nhắn chat và phản hồi tương tác.
- **Gợi ý đặt Breakpoint:** Đặt breakpoint tại dòng `_listener.AcceptTcpClientAsync(ct)` trong `TcpGameServer.cs` và dòng `client.ConnectAsync(...)` trong `GameTcpClient.cs` để thấy bắt tay 3 bước TCP hoàn tất và `RemoteEndPoint` xuất hiện.
- **Lỗi thường gặp:** Bind Server vào `127.0.0.1` khiến máy khác trong LAN không kết nối được; hoặc quên mở Windows Firewall cho cổng 5500.
- **Bài tập thực hành:** Chạy `EscapeTogether.Server.exe --port 6000` và đổi cổng trong màn hình Cài đặt của Client thành `6000` để kết nối thử.
- **Câu hỏi tự kiểm tra:**
  - *Hỏi:* Tại sao `TestServerHost.cs` lại gán `Port = 0` khi chạy unit/integration test?
  - *Đáp:* Cổng `0` yêu cầu hệ điều hành tự cấp một cổng trống ngẫu nhiên (ephemeral port), nhờ đó nhiều bài test chạy song song không bao giờ đụng cổng `AddressAlreadyInUse`.

---

## CẤP ĐỘ 3 – Lập Trình Bất Đồng Bộ & An Toàn Đa Luồng (Async & Thread Safety)

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Server/Networking/TcpGameServer.cs` (`AcceptLoopAsync`, `ClientReadLoopAsync`, `RoomTimerLoopAsync`)
  - `src/EscapeTogether.Server/Networking/ClientConnection.cs` (`_writeLock`)
  - `src/EscapeTogether.Server/Rooms/RoomManager.cs` (`_roomsLock`)
  - `src/EscapeTogether.Server/Rooms/GameRoom.cs` (`SyncRoot`)
- **Lớp / Phương thức tiêu biểu:** `async/await`, `Task.Run`, `CancellationToken`, `PeriodicTimer`, `SemaphoreSlim`, `ConcurrentDictionary`, `lock`.
- **Luồng thực thi & Giải thích kỹ thuật:**
  - Mỗi Client kết nối được phục vụ bởi một tác vụ bất đồng bộ `ClientReadLoopAsync` không chiếm giữ luồng CPU khi đang chờ dữ liệu mạng (`await stream.ReadAsync`).
  - **Ngăn Race Condition khi vào phòng đồng thời:** Xem `RoomManager.JoinRoom` — khóa `_roomsLock` rồi khóa `room.SyncRoot` đảm bảo kiểm tra `room.Players.Count >= 2` và `room.Players.Add(...)` là thao tác nguyên tử.
  - **Ngăn hỏng khung TCP khi ghi đồng thời:** Vì `lock` C# không dùng được với `await`, `ClientConnection.SendAsync` sử dụng `await _writeLock.WaitAsync()` (`SemaphoreSlim(1, 1)`) để xếp hàng các thao tác ghi ra cùng một `NetworkStream`.
  - **Hủy an toàn (`CancellationToken`):** Khi trận đấu kết thúc hoặc Server tắt, `CancelTimer()` hủy `PeriodicTimer` ngay lập tức mà không rò rỉ tác vụ nền.
- **Gợi ý đặt Breakpoint:** Debug test `SimultaneousJoinAttempts_ExactlyOneSecondPlayerSucceeds` (`LobbyAndChatTests.cs`) tại dòng `lock (room.SyncRoot)` trong `RoomManager.cs`.
- **Lỗi thường gặp:** Gọi `await` bên trong `lock (...)` hoặc gọi `.Result` trên luồng UI/ThreadPool gây deadlock.
- **Bài tập thực hành:** Thử tạm bỏ `_writeLock` trong `ClientConnection.cs` rồi chạy test `RealTcpServer_ConcurrentConnectionsAndConcurrentOutgoingWrites_ZeroCorruption` nhiều lần để tự chứng kiến lỗi hỏng khung TCP, sau đó khôi phục lại!

---

## CẤP ĐỘ 4 – Giao Thức Mạng & Đóng Khung (Protocol & Message Framing)

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Shared/Protocol/ProtocolConstants.cs`
  - `src/EscapeTogether.Shared/Protocol/MessageTypes.cs`
  - `src/EscapeTogether.Shared/Protocol/MessageEnvelope.cs`
  - `src/EscapeTogether.Shared/Protocol/MessageFramer.cs`
- **Lớp / Phương thức tiêu biểu:** `MessageFramer.EncodeEnvelope`, `MessageFramer.ReadEnvelopeAsync`, `ReadHeaderAsync`, `ReadExactAsync`, `BinaryPrimitives.WriteInt32BigEndian`.
- **Luồng thực thi & Giải thích kỹ thuật:**
  - TCP không có khái niệm "gói tin ứng dụng". `MessageFramer` gắn 4 byte độ dài Big-Endian trước JSON UTF-8.
  - `ReadHeaderAsync` đọc lặp tới khi đủ 4 byte; nếu trả về 0 ngay byte đầu tiên → EOF sạch (`null`); nếu mất giữa chừng → `EndOfStreamException`.
  - `ReadExactAsync` đọc lặp tới khi đủ chính xác `payloadLength` byte, bất chấp TCP chia nhỏ gói thành từng mảnh 1 byte.
  - Mô hình lai **Request–Response** (khớp `RequestId` qua `TaskCompletionSource` trong `GameTcpClient.SendRequestAsync`) kết hợp **Server-Pushed Event** (`RequestId == null`, đẩy trực tiếp qua `ServerEventReceived`).
- **Gợi ý đặt Breakpoint:** Debug test `ReadEnvelopeAsync_Fragmented1ByteAtATime_ReassemblesHeaderAndPayload` trong `MessageFramerTests.cs` và bấm Step Into (`F11`) vào `ReadHeaderAsync` và `ReadExactAsync`.
- **Bài tập thực hành:** Thêm một thông điệp mới `HeartbeatStatsRequest` / `HeartbeatStatsResponse` trả về số phòng đang hoạt động trên Server.

---

## CẤP ĐỘ 5 – Kiến Trúc Server (Connection, Auth, Session, Rooms, Unicast/Broadcast)

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Server/Networking/MessageRouter.cs`
  - `src/EscapeTogether.Server/Rooms/RoomManager.cs`
  - `src/EscapeTogether.Server/Rooms/GameRoom.cs`
- **Phương thức tiêu biểu:** `MessageRouter.HandleMessageAsync`, `HandleLoginAsync`, `HandleJoinRoomAsync`, `HandleSendChatAsync`, `RemovePlayerFromRoomAsync`, `BroadcastRoomSnapshotAsync`.
- **Luồng thực thi & Giải thích kỹ thuật:**
  - **Session gắn với kết nối:** Sau khi `HandleLoginAsync` xác minh mật khẩu, Server gán `conn.SetAuthenticated(user.Id, user.Username)` và đăng ký vào `_activeUserConnections`. Mọi thao tác sau đó chỉ tin `conn.UserId`, không tin bất kỳ `UserId` nào Client gửi lên.
  - **Unicast vs. Room-scoped Broadcast:** Phản hồi `SendChatResponse` gửi **Unicast** cho đúng người gửi; sự kiện `ChatMessageReceived` được **Room Broadcast** cho danh sách `GetConnectedPeersLocked(room)` của riêng phòng đó.
  - **Role-Filtered Unicast:** Trong `BroadcastRoleGameSnapshotsAsync`, mỗi người chơi trong cùng một phòng nhận **một bản `GameStateSnapshotDto` khác nhau** chỉ chứa vật thể và kho đồ của vai trò mình.
- **Gợi ý đặt Breakpoint:** Đặt breakpoint tại `HandleSendChatAsync` và `BroadcastRoleGameSnapshotsAsync` trong `MessageRouter.cs`.

---

## CẤP ĐỘ 6 – Lõi Logic Trò Chơi (Authoritative Game Engine)

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Server/Game/GameSessionEngine.cs`
  - `src/EscapeTogether.Server/Game/LabContentCatalog.cs`
- **Phương thức tiêu biểu:** `BuildSnapshotFor`, `InteractObject`, `CollectItem`, `UseItem`, `SubmitPuzzle`, `RequestHint`, `ApplyPuzzleRewardsAndUnlocks`, `TryExpireByTimeout`.
- **Luồng thực thi & Giải thích kỹ thuật:**
  - **Kiểm tra phân quyền vai trò:** `if (obj.OwnerRole != role)` ngăn Scientist gọi `InteractObject("op_decoding_ledger")`.
  - **Kiểm tra đồ thị tiên quyết:** `IsPuzzleUnlocked(puzzle.Id)` kiểm tra `puzzle.Prerequisites.All(pre => _solvedPuzzles.Contains(pre))`.
  - **Chốt thoát hiểm kép (Puzzle 7):** Đòi hỏi cả `FinalScientistConfirmed` (nhập `OMEGA-72`) và `FinalOperatorConfirmed` (nhập `SIGMA-48`) đều `true` mới chuyển `State = RoomState.Won`.
  - **Đồng bộ đồng hồ:** Server lưu `DeadlineUtc` làm chân lý duy nhất; gửi `TimerSync` định kỳ để Client bù trôi đồng hồ cục bộ, còn quyết định thua cuộc chỉ do `RoomTimerLoopAsync` → `HandleRoomTimeoutAsync` trên Server thực thi.
- **Gợi ý đặt Breakpoint:** Đặt breakpoint tại `GameSessionEngine.SubmitPuzzle` khi chạy test `Complete7PuzzleCooperativeWalkthrough`.

---

## CẤP ĐỘ 7 – Cơ Sở Dữ Liệu SQLite, EF Core & Bảo Mật

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Server/Data/AppDbContext.cs`, `AppDbContextFactory.cs`
  - `src/EscapeTogether.Server/Data/UserRepository.cs`, `MatchRepository.cs`
  - `src/EscapeTogether.Server/Security/PasswordHasher.cs`, `InputValidator.cs`, `RateLimiter.cs`
- **Luồng thực thi & Giải thích kỹ thuật:**
  - **PBKDF2-HMAC-SHA256:** `PasswordHasher.HashPassword` tạo 16 byte salt ngẫu nhiên từ `RandomNumberGenerator.GetBytes`, chạy 100.000 vòng SHA-256, lưu chuỗi `PBKDF2$SHA256$100000$<salt>$<hash>`. Khi xác minh dùng `CryptographicOperations.FixedTimeEquals` để tránh tấn công đo thời gian (timing attack).
  - **Chống chia sẻ DbContext:** `AppDbContextFactory.CreateDbContext()` đảm bảo mỗi truy vấn có một `AppDbContext` ngắn hạn và giải phóng ngay qua `await using`.
  - **Rate Limiting:** `RateLimiter` dùng hàng đợi `Queue<DateTime>` loại bỏ dấu thời gian cũ hơn cửa sổ trượt rồi từ chối yêu cầu vượt ngưỡng.
- **Bài tập thực hành:** Dùng công cụ *DB Browser for SQLite* mở file `escapetogether.db` sau khi chơi 1 trận để quan sát trực tiếp cột `PasswordHash` (không chứa mật khẩu rõ) và quan hệ 3 bảng `Users` – `MatchParticipants` – `Matches`.

---

## CẤP ĐỘ 8 – Ứng Dụng Desktop WPF & Simple MVVM

- **Tệp nguồn trọng tâm:**
  - `src/EscapeTogether.Client/Mvvm/ObservableObject.cs`, `RelayCommand.cs`
  - `src/EscapeTogether.Client/ViewModels/MainViewModel.cs`, `GameplayViewModel.cs`, `DisplayModels.cs`
  - `src/EscapeTogether.Client/Themes/LabTheme.xaml`
  - `src/EscapeTogether.Client/Views/GameplayView.xaml`
- **Luồng thực thi & Giải thích kỹ thuật:**
  - **Data Binding & INotifyPropertyChanged:** Khi `MainViewModel.CurrentScreen` đổi từ `Lobby` sang `Gameplay`, `OnPropertyChanged` tự động bật `GameplayView` và ẩn `LobbyView` mà không cần can thiệp thủ công vào từng control.
  - **WPF Dispatcher:** Trong `MainViewModel.OnServerEventReceived`, vì sự kiện từ `GameTcpClient` đến trên luồng nền, ta bắt buộc gọi `Application.Current?.Dispatcher.BeginInvoke(...)` trước khi thêm tin nhắn vào `ObservableCollection<ChatEntryViewModel>` (nếu không WPF sẽ ném `NotSupportedException`).
  - **Responsive Hotspots:** `GameplayView.xaml` bọc ảnh `1600×900` và `ItemsControl` hotspot trong `<Viewbox Stretch="Uniform">`.
- **Gợi ý đặt Breakpoint:** Đặt breakpoint tại `HandleServerEventOnUiThread` trong `MainViewModel.cs` và `InteractObjectAsync` trong `GameplayViewModel.cs`.

---

## CẤP ĐỘ 9 – Kiểm Thử Tự Động & Gỡ Lỗi Thực Chiến (Testing & Debugging)

- **Tệp nguồn trọng tâm:**
  - `tests/EscapeTogether.Tests/TestHelpers/TestServerHost.cs`, `TcpTestClient.cs`
  - `tests/EscapeTogether.Tests/MessageFramerTests.cs`
  - `tests/EscapeTogether.Tests/AuthenticationAndSecurityTests.cs`
  - `tests/EscapeTogether.Tests/LobbyAndChatTests.cs`
  - `tests/EscapeTogether.Tests/EndToEndGameplayTests.cs`
  - `tests/EscapeTogether.Tests/SecurityAndEdgeCaseTests.cs`
- **Kỹ năng gỡ lỗi TCP cần nắm:**
  1. Đọc log màu của `ServerLogger` theo mốc thời gian UTC (`[TCP]`, `[AUTH]`, `[LOBBY]`, `[GAME]`, `[DB]`, `[PROTOCOL]`).
  2. Chạy từng bài test cụ thể bằng lệnh: `dotnet test --filter "FullyQualifiedName~Complete7Puzzle"`.
  3. Dùng `Test-NetConnection 127.0.0.1 -Port 5500` để kiểm tra cổng TCP khi debug kết nối LAN.
- **Thứ tự đọc mã nguồn đề xuất trong 3 ngày:**
  - **Ngày 1:** `EscapeTogether.Shared` (tất cả 7 tệp) → `MessageFramerTests.cs`.
  - **Ngày 2:** `Server/Security` → `Server/Data` → `Server/Networking` (`TcpGameServer`, `ClientConnection`, `MessageRouter`) → `Server/Rooms` → `Server/Game`.
  - **Ngày 3:** `Client/Services/GameTcpClient.cs` → `ViewModels` → `Themes/LabTheme.xaml` → `Views/GameplayView.xaml` → `EndToEndGameplayTests.cs`.
