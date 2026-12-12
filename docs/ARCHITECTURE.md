# ARCHITECTURE.md – Kiến Trúc Hệ Thống Escape Together

## 1. Tổng quan Kiến trúc Authoritative Client–Server

**Escape Together – The Forgotten Lab** áp dụng mô hình **Authoritative Client–Server** thuần túy trên **Raw TCP Socket**. Toàn bộ trạng thái quan trọng của trò chơi (xác thực, phiên kết nối, phòng chơi, vai trò, kho đồ, đáp án 7 câu đố, điều kiện tiên quyết, thời gian đếm ngược và kết quả trận đấu) đều được lưu giữ và xác thực độc quyền trên **`EscapeTogether.Server`**.

`EscapeTogether.Client` đóng vai trò **Thin Presentation & Input Client**: chỉ gửi yêu cầu hành động của người dùng, hiển thị trạng thái đã được Server lọc theo đúng vai trò (`BuildSnapshotFor(PlayerRole)`) và cập nhật UI khi nhận sự kiện đẩy từ Server.

```mermaid
flowchart TB
    subgraph Clients["Desktop Clients (WPF .NET 10 Windows)"]
        C1["Client A (Scientist)\nMainViewModel + GameplayViewModel\nGameTcpClient"]
        C2["Client B (Operator)\nMainViewModel + GameplayViewModel\nGameTcpClient"]
    end

    subgraph Shared["EscapeTogether.Shared (.NET 10)"]
        Proto["MessageEnvelope + MessageFramer\n(4-byte Big-Endian + UTF-8 JSON)\nDTOs & Enums"]
    end

    subgraph Server["EscapeTogether.Server (.NET 10 Console)"]
        TCP["TcpGameServer\n(TcpListener + AcceptLoop + ClientReadLoop)"]
        Router["MessageRouter\n(Auth / Lobby / Chat / Gameplay Validation)"]
        Rooms["RoomManager & GameRoom\n(In-Memory Rooms + SyncRoot + Timers)"]
        Engine["GameSessionEngine & LabContentCatalog\n(7 Puzzles + Inventory + Hints + Clues)"]
        Sec["Security\n(PasswordHasher PBKDF2 + InputValidator + RateLimiter)"]
        Data["Data Layer\n(AppDbContextFactory + UserRepository + MatchRepository)"]
    end

    DB[("SQLite Database\nescapetogether.db")]

    C1 <-->|"Raw TCP Stream\nLength-Prefixed JSON"| TCP
    C2 <-->|"Raw TCP Stream\nLength-Prefixed JSON"| TCP
    C1 -.-> Proto
    C2 -.-> Proto
    TCP -.-> Proto
    TCP --> Router
    Router --> Sec
    Router --> Rooms
    Rooms --> Engine
    Router --> Data
    Data --> DB
```

---

## 2. Sơ đồ Phụ thuộc Giữa Các Project

```mermaid
flowchart LR
    Shared["EscapeTogether.Shared\n(Zero NuGet dependencies)"]
    Server["EscapeTogether.Server\n(EF Core Sqlite 10)"]
    Client["EscapeTogether.Client\n(WPF net10.0-windows)"]
    Tests["EscapeTogether.Tests\n(xUnit 2.9 + Test SDK)"]

    Server --> Shared
    Client --> Shared
    Tests --> Shared
    Tests --> Server
```

| Project | Trách nhiệm cốt lõi | Tuyệt đối KHÔNG chứa |
|---|---|---|
| `EscapeTogether.Shared` | `ProtocolConstants`, `MessageTypes`, `MessageEnvelope`, `MessageFramer`, `GameEnums`, DTOs | Đáp án câu đố, manh mối bí mật, logic kiểm chứng game |
| `EscapeTogether.Server` | `TcpGameServer`, `ClientConnection`, `MessageRouter`, `RoomManager`, `GameRoom`, `GameSessionEngine`, `LabContentCatalog`, `PasswordHasher`, EF Core SQLite | Mã giao diện WPF |
| `EscapeTogether.Client` | `MainViewModel`, `GameplayViewModel`, `GameTcpClient`, `AudioService`, `SettingsService`, 13 UserControl Views + 2 Overlay Dialogs | Đáp án câu đố, kiểm tra thắng/thua cục bộ, truy cập SQLite |
| `EscapeTogether.Tests` | Kiểm thử đơn vị & tích hợp trên kết nối TCP thật và SQLite tạm thời | Mã sản phẩm |

---

## 3. Sơ Đồ Lớp Các Mô-đun Trọng Tâm

```mermaid
classDiagram
    class TcpGameServer {
        -TcpListener _listener
        -ConcurrentDictionary~string,ClientConnection~ _connections
        -RoomManager _roomManager
        -MessageRouter _router
        +int ListeningPort
        +StartAsync(ct) Task
        +StopAsync() Task
    }

    class ClientConnection {
        -TcpClient _tcpClient
        -NetworkStream _stream
        -SemaphoreSlim _writeLock
        +string ConnectionId
        +int? UserId
        +string? Username
        +string? CurrentRoomCode
        +SendAsync(envelope, ct) Task~bool~
    }

    class RoomManager {
        -Dictionary~string,GameRoom~ _rooms
        -object _roomsLock
        +CreateRoom(conn)
        +JoinRoom(conn, code)
        +GetRoom(code) GameRoom?
        +TryRemoveEmptyRoom(code) bool
    }

    class GameRoom {
        +string RoomCode
        +object SyncRoot
        +int OwnerUserId
        +RoomState State
        +List~RoomPlayer~ Players
        +GameSessionEngine? Engine
        +bool MatchResultPersisted
        +CancellationTokenSource? TimerCts
    }

    class GameSessionEngine {
        +DateTime StartedAtUtc
        +DateTime DeadlineUtc
        +RoomState State
        +int HintCount
        +bool FinalScientistConfirmed
        +bool FinalOperatorConfirmed
        +BuildSnapshotFor(role, partnerConnected) GameStateSnapshotDto
        +InteractObject(role, objectId) InteractObjectResponse
        +CollectItem(role, objectId) CollectItemResponse
        +UseItem(role, itemId, targetId) ItemUseOutcome
        +SubmitPuzzle(role, user, puzzleId, answer) PuzzleSubmissionOutcome
        +RequestHint(puzzleId) HintRequestOutcome
    }

    TcpGameServer "1" --> "*" ClientConnection
    TcpGameServer "1" --> "1" RoomManager
    RoomManager "1" --> "*" GameRoom
    GameRoom "1" --> "0..1" GameSessionEngine
```

---

## 4. Chiến Lược Đồng Bộ Luồng & Ngăn Chặn Race Condition

Vì nhiều Client kết nối song song trên các tác vụ `Task` độc lập, Server áp dụng 4 quy tắc đồng bộ đơn giản nhưng chặt chẽ:

1. **Khóa ghi theo kết nối (`ClientConnection._writeLock` – `SemaphoreSlim(1, 1)`):**
   Mọi thao tác ghi khung TCP (`MessageFramer.WriteEnvelopeAsync`) trên một `NetworkStream` đều phải đi qua `_writeLock`. Nhờ vậy, khi Response của một request, sự kiện `ChatMessageReceived` và sự kiện `TimerSync` xảy ra cùng mili-giây, các byte khung không bao giờ bị đan xen (*frame interleaving*).
2. **Khóa phân tầng cho Phòng chơi (`RoomManager._roomsLock` → `GameRoom.SyncRoot`):**
   - Thao tác tạo/xóa/tìm phòng và kiểm tra chỗ trống khi `JoinRoom` được khóa theo thứ tự cố định (`_roomsLock` ngoài, `room.SyncRoot` trong) để tránh deadlock và đảm bảo khi 5 Client cùng gửi `JoinRoomRequest` vào phòng còn 1 chỗ, **đúng 1 Client** thành công.
   - Không bao giờ thực hiện `await` mạng khi đang giữ `lock (room.SyncRoot)`: mọi dữ liệu gửi đi (snapshot, event, danh sách peer) được dựng xong trong vùng khóa, rồi mới gửi ra mạng sau khi nhả khóa.
3. **Đảm bảo lưu kết quả trận đấu đúng một lần (`GameRoom.MatchResultPersisted`):**
   Khi xảy ra tranh chấp giữa hết giờ (`HandleRoomTimeoutAsync`), chiến thắng (`HandleSubmitPuzzleAsync`) và ngắt kết nối (`RemovePlayerFromRoomAsync`), chỉ nhánh đầu tiên giành được `lock (room.SyncRoot)` mới chuyển trạng thái từ `Playing` sang `Won`/`Lost`/`Aborted` và đánh dấu `MatchResultPersisted = true`.
4. **Cô lập `DbContext` bằng `AppDbContextFactory`:**
   EF Core `DbContext` không thread-safe. Mọi phương thức trong `UserRepository` và `MatchRepository` đều gọi `await using AppDbContext db = _dbFactory.CreateDbContext();` để cấp phát ngữ cảnh riêng cho từng thao tác SQLite (kết hợp `PRAGMA journal_mode=WAL`).
5. **An toàn luồng giao diện phía Client (`Dispatcher.BeginInvoke`):**
   Vòng đọc nền `GameTcpClient.ReceiveLoopAsync` chạy trên ThreadPool; mọi sự kiện đẩy từ Server đều được `MainViewModel` chuyển về UI Thread bằng `Application.Current.Dispatcher.BeginInvoke(...)` trước khi cập nhật `ObservableCollection` hoặc thuộc tính WPF.

---

## 5. Quyết Định Bảo Mật & Đánh Đổi Thiết Kế (Tradeoffs)

- **Băm mật khẩu PBKDF2-HMAC-SHA256 tích hợp sẵn trong .NET:** Không cần thêm gói bên thứ ba, dùng 16 byte salt ngẫu nhiên, 100.000 vòng và `CryptographicOperations.FixedTimeEquals`.
- **Trạng thái phòng lưu trong RAM, kết quả lưu trong SQLite:** Giữ độ trễ gameplay thấp (< 5 ms trên localhost/LAN) mà không làm phức tạp lược đồ DB; dữ liệu bền vững chỉ gồm người dùng và lịch sử trận đấu.
- **Đánh đổi về mã hóa đường truyền (No TLS in v1):** Để sinh viên dễ dàng quan sát gói tin TCP và học bản chất Length-Prefixed Framing trên localhost/LAN, dự án dùng Raw TCP không bọc `SslStream`. Tài liệu ghi nhận rõ giới hạn này: không triển khai công khai ra Internet nếu chưa bổ sung TLS.
