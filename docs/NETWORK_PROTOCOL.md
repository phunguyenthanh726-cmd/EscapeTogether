# NETWORK_PROTOCOL.md – Đặc Tả Giao Thức Mạng Raw TCP

## 1. Vòng Đời Kết Nối TCP
1. Server khởi tạo `TcpListener` lắng nghe trên `0.0.0.0:5500` (có thể cấu hình qua `--port`).
2. Client mở kết nối TCP bền vững (*persistent TCP connection*) bằng `TcpClient.ConnectAsync(host, port)` với `NoDelay = true` (tắt thuật toán Nagle để giảm độ trễ chat và tương tác).
3. Mỗi kết nối được gắn một `ClientConnection` (Server) và một vòng đọc bất đồng bộ `ReadLoopAsync` liên tục gọi `MessageFramer.ReadEnvelopeAsync`.
4. Phiên làm việc duy trì xuyên suốt từ Đăng nhập → Sảnh → Chơi game → Lịch sử → Đăng xuất cho tới khi người dùng thoát hoặc kết nối bị ngắt.

---

## 2. Đóng Khung Thông Điệp (Message Framing)

TCP là **luồng byte liên tục (byte stream)**, không bảo toàn ranh giới thông điệp. Một lần gọi `NetworkStream.ReadAsync` có thể nhận chỉ 1 byte đầu header (*TCP fragmentation*) hoặc nhận liền 3 gói tin gộp lại (*TCP coalescing*).

`EscapeTogether.Shared/Protocol/MessageFramer.cs` giải quyết triệt để vấn đề này bằng kỹ thuật **Length-Prefixed JSON**:

```
+--------------------------------+--------------------------------------------+
|   4-byte Length Prefix         |        UTF-8 JSON Payload                  |
|   Signed Int32 (Big-Endian)    |        [1 .. 65,536 bytes]                 |
+--------------------------------+--------------------------------------------+
| Byte 0 | Byte 1 | Byte 2 | B3  | {"version":1,"type":"...","payload":{...}} |
+--------------------------------+--------------------------------------------+
```

- **Thứ tự byte (Byte Order):** **Big-Endian** (Network Byte Order), đọc/ghi qua `BinaryPrimitives.WriteInt32BigEndian` và `BinaryPrimitives.ReadInt32BigEndian`.
- **Giới hạn kích thước:** `ProtocolConstants.MaxMessageSize = 65_536` byte (64 KB). Mọi header có giá trị `<= 0` hoặc `> 65536` sẽ lập tức ném `MessageProtocolException` và đóng kết nối vi phạm.
- **Đọc chính xác (`ReadHeaderAsync` & `ReadExactAsync`):** Lặp `ReadAsync` cho tới khi đủ chính xác 4 byte header và đủ chính xác `payloadLength` byte thân gói. Nếu nhận `0` byte ngay trước byte đầu của header ⇒ peer đóng kết nối sạch (`return null`); nếu nhận `0` byte giữa chừng ⇒ ném `EndOfStreamException`.
- **Ghi an toàn đa luồng:** Cả `ClientConnection` và `GameTcpClient` đều khóa bằng `SemaphoreSlim(1, 1)` quanh `MessageFramer.WriteEnvelopeAsync`.

---

## 3. Cấu Trúc Khung Bao (Message Envelope)

Mọi gói tin (cả Request, Response và Server Event) đều dùng chung `MessageEnvelope`:

```json
{
  "version": 1,
  "type": "SubmitPuzzleRequest",
  "requestId": "a1b2c3d4e5",
  "payload": {
    "puzzleId": "symbol_decoder",
    "answer": "4179"
  }
}
```

- `version` (`int`): Phiên bản giao thức (`1`).
- `type` (`string`): Tên loại thông điệp chuẩn hóa trong `MessageTypes`.
- `requestId` (`string?`): Mã tương quan (*correlation ID*) cho cặp Request–Response. Với **Server-pushed Event**, `requestId` là `null`.
- `payload` (`JsonElement?`): Dữ liệu JSON riêng của từng loại thông điệp (camelCase).

---

## 4. Danh Mục Đầy Đủ Các Loại Thông Điệp (`MessageTypes`)

### 4.1. Kết nối & Hệ thống
| Type | Chiều | Mô tả |
|---|---|---|
| `Ping` / `Pong` | C ↔ S | Kiểm tra kết nối sống |
| `Error` | S → C | Trả lỗi mức giao thức / xác thực / rate limit (`code`, `message`) |
| `SystemNotification` | S → C | Thông báo nổi hệ thống (`severity`, `message`, `timestampUtc`) |
| `ServerShutdown` | S → C | Cảnh báo trước khi Server tắt an toàn |

### 4.2. Xác thực & Lịch sử
| Type | Chiều | Payload chính |
|---|---|---|
| `RegisterRequest` / `RegisterResponse` | C ↔ S | `username`, `password` → `success`, `message`, `userId`, `username` |
| `LoginRequest` / `LoginResponse` | C ↔ S | `username`, `password` → `success`, `message`, `userId`, `username` |
| `LogoutRequest` / `LogoutResponse` | C ↔ S | `{}` → `success`, `message` |
| `GetMatchHistoryRequest` / `GetMatchHistoryResponse` | C ↔ S | `limit` → `matches[]` (`roomCode`, `result`, `durationSeconds`, `solvedPuzzleCount`, `hintCount`, `yourRole`, `partnerUsername`) |

### 4.3. Phòng chờ & Chat
| Type | Chiều | Phạm vi | Payload chính |
|---|---|---|---|
| `CreateRoomRequest` / `CreateRoomResponse` | C ↔ S | Unicast | `{}` → `room` (`RoomSnapshotDto`) |
| `JoinRoomRequest` / `JoinRoomResponse` | C ↔ S | Unicast | `roomCode` → `room` |
| `LeaveRoomRequest` / `LeaveRoomResponse` | C ↔ S | Unicast | `{}` → `success`, `message` |
| `SetReadyRequest` / `SetReadyResponse` | C ↔ S | Unicast | `isReady` → `room` |
| `StartGameRequest` / `StartGameResponse` | C ↔ S | Unicast | `{}` → `success`, `message` |
| `ReturnToLobbyRequest` / `ReturnToLobbyResponse` | C ↔ S | Unicast | `{}` → `room` |
| `RoomStateUpdated` | S → C | Room Broadcast | `RoomSnapshotDto` mới nhất |
| `SendChatRequest` / `SendChatResponse` | C ↔ S | Unicast | `text` → `success`, `message` |
| `ChatMessageReceived` | S → C | Room Broadcast | `senderUsername`, `senderRole`, `isSystem`, `text`, `timestampUtc` |
| `PlayerDisconnected` | S → C | Room Broadcast | `roomCode`, `username`, `message`, `matchAborted` |

### 4.4. Lối chơi Hợp tác (Gameplay)
| Type | Chiều | Phạm vi | Payload chính |
|---|---|---|---|
| `GameStarted` | S → C | Role-filtered Unicast | `GameStateSnapshotDto` (chỉ gồm đối tượng & kho đồ của đúng vai trò người nhận) |
| `GetGameStateRequest` / `GetGameStateResponse` | C ↔ S | Unicast | `{}` → `gameState` |
| `GameStateUpdated` | S → C | Role-filtered Unicast | `GameStateSnapshotDto` sau mỗi thay đổi trạng thái |
| `InteractObjectRequest` / `InteractObjectResponse` | C ↔ S | Unicast | `objectId` → `title`, `description`, `clueText`, `canCollectItem`, `canSubmitPuzzle`, `interactionKind`... |
| `CollectItemRequest` / `CollectItemResponse` | C ↔ S | Unicast | `objectId` → `collectedItem` |
| `InspectItemRequest` / `InspectItemResponse` | C ↔ S | Unicast | `itemId` → `item` (`inspectionText`) |
| `UseItemRequest` / `UseItemResponse` | C ↔ S | Unicast | `itemId`, `targetObjectId` → `itemConsumed`, `revealedClue` |
| `SubmitPuzzleRequest` / `SubmitPuzzleResponse` | C ↔ S | Unicast | `puzzleId`, `answer` → `success`, `isCorrect`, `puzzleCompleted`, `message` |
| `PuzzleSolved` | S → C | Room Broadcast | `puzzleId`, `puzzleTitle`, `solvedByUsername`, `narrativeMessage`, `solvedPuzzleCount` |
| `ObjectUnlocked` | S → C | Room Broadcast | `objectId`, `objectName`, `targetRole`, `message` |
| `RequestHintRequest` / `RequestHintResponse` | C ↔ S | Unicast | `puzzleId?` → `hintLevel`, `hintText`, `totalHintsUsed` |
| `HintReceived` | S → C | Room Broadcast | `requestedByUsername`, `puzzleTitle`, `hintLevel`, `hintText`, `totalHintsUsed` |
| `TimerSync` | S → C | Room Broadcast | `serverUtcNow`, `deadlineUtc`, `remainingSeconds` |
| `GameEnded` | S → C | Room Broadcast | `roomCode`, `result`, `reason`, `durationSeconds`, `solvedPuzzleCount`, `hintCount` |

---

## 5. Ví Dụ Gói Tin JSON Thực Tế

**Ví dụ 1 – Request giải câu đố 1 (Client Scientist → Server):**
```json
{
  "version": 1,
  "type": "SubmitPuzzleRequest",
  "requestId": "9f3c21a0b8",
  "payload": {
    "puzzleId": "symbol_decoder",
    "answer": "4179"
  }
}
```

**Ví dụ 2 – Event mở khóa liên phòng (Server → Cả 2 Client trong phòng):**
```json
{
  "version": 1,
  "type": "ObjectUnlocked",
  "payload": {
    "objectId": "op_formula_manual",
    "objectName": "Tài Liệu Công Thức Ổn Định",
    "targetRole": "operator",
    "message": "Tài Liệu Công Thức Ổn Định đã hiện lên trên bàn điều khiển Khu B!"
  }
}
```

---

## 6. Sơ Đồ Tuần Tự (Mermaid Sequence Diagrams)

### 6.1. Luồng Xác Thực (Authentication)
```mermaid
sequenceDiagram
    participant C as WPF Client
    participant S as TcpGameServer / MessageRouter
    participant DB as SQLite (UserRepository)

    C->>S: TCP Connect (127.0.0.1:5500)
    C->>S: LoginRequest {username, password} [reqId=1]
    S->>DB: GetByUsernameAsync(normalizedUsername)
    DB-->>S: UserEntity (PasswordHash)
    S->>S: PasswordHasher.VerifyPassword (PBKDF2 + FixedTimeEquals)
    S->>S: Check _activeUserConnections & SetAuthenticated(userId)
    S-->>C: LoginResponse {success: true, userId, username} [reqId=1]
```

### 6.2. Luồng Tạo Phòng & Tham Gia Phòng
```mermaid
sequenceDiagram
    participant A as Client A (Owner)
    participant S as Server (RoomManager)
    participant B as Client B (Guest)

    A->>S: CreateRoomRequest {} [reqId=10]
    S->>S: Lock _roomsLock -> Generate 6-char code
    S-->>A: CreateRoomResponse {roomCode: "K7M4P2"} [reqId=10]

    B->>S: JoinRoomRequest {roomCode: "K7M4P2"} [reqId=11]
    S->>S: Lock _roomsLock -> Lock room.SyncRoot -> Check Count < 2
    S-->>B: JoinRoomResponse {success: true, room} [reqId=11]
    S-->>A: RoomStateUpdated {players: [A, B]}
    S-->>B: RoomStateUpdated {players: [A, B]}
    S-->>A: ChatMessageReceived (System: B joined)
    S-->>B: ChatMessageReceived (System: B joined)
```

### 6.3. Luồng Chat Thời Gian Thực Theo Phòng
```mermaid
sequenceDiagram
    participant A as Client A
    participant S as Server (MessageRouter)
    participant B as Client B (Same Room)
    participant X as Client X (Other Room)

    A->>S: SendChatRequest {text: "4 ký hiệu là ▲ ◆ ● ★"} [reqId=20]
    S->>S: Validate text (1..300 chars) & derive Sender from ClientConnection
    S-->>A: SendChatResponse {success: true} [reqId=20]
    S-->>A: ChatMessageReceived {sender: A, role: scientist, timestampUtc}
    S-->>B: ChatMessageReceived {sender: A, role: scientist, timestampUtc}
    Note over X: Tuyệt đối không nhận gói tin do cô lập theo roomCode
```

### 6.4. Luồng Sẵn Sàng & Bắt Đầu Trận Đấu
```mermaid
sequenceDiagram
    participant A as Client A (Owner)
    participant S as Server
    participant B as Client B

    A->>S: SetReadyRequest {isReady: true}
    S-->>A: RoomStateUpdated {canStart: false}
    S-->>B: RoomStateUpdated {canStart: false}
    B->>S: SetReadyRequest {isReady: true}
    S-->>A: RoomStateUpdated {canStart: true}
    S-->>B: RoomStateUpdated {canStart: true}

    A->>S: StartGameRequest {}
    S->>S: Assign Roles (A=Scientist, B=Operator) & Init GameSessionEngine
    S-->>A: StartGameResponse {success: true}
    S-->>A: GameStarted {Snapshot lọc riêng cho Scientist}
    S-->>B: GameStarted {Snapshot lọc riêng cho Operator}
    S->>S: Spawn RoomTimerLoopAsync (Periodic TimerSync)
```

### 6.5. Luồng Tương Tác Vật Thể & Giải Câu Đố Liên Phòng
```mermaid
sequenceDiagram
    participant A as Client A (Scientist)
    participant S as Server (GameSessionEngine)
    participant B as Client B (Operator)

    A->>S: SubmitPuzzleRequest {puzzleId: "symbol_decoder", answer: "4179"}
    S->>S: Lock room.SyncRoot -> Check role, prerequisites, answer
    S->>S: Mark P1 solved -> Unlock sci_chemistry_bench & op_formula_manual
    S-->>A: SubmitPuzzleResponse {isCorrect: true, puzzleCompleted: true}
    S-->>A: PuzzleSolved + ObjectUnlocked + GameStateUpdated (Scientist)
    S-->>B: PuzzleSolved + ObjectUnlocked + GameStateUpdated (Operator)
```

### 6.6. Luồng Xử Lý Ngắt Kết Nối Đột Ngột Trong Trận
```mermaid
sequenceDiagram
    participant A as Client A (Scientist)
    participant S as Server
    participant B as Client B (Operator)
    participant DB as SQLite

    B--xS: TCP Socket Dropped (IOException / EOF)
    S->>S: HandleDisconnectAsync -> Lock room.SyncRoot -> Engine.TryAbort()
    S->>S: Cancel RoomTimer & Set MatchResultPersisted = true
    S->>DB: SaveMatchAsync (Result = Aborted)
    S-->>A: PlayerDisconnected {username: B, matchAborted: true}
    S-->>A: GameEnded {result: Aborted, reason: "..."}
    S-->>A: RoomStateUpdated {players: [A]}
```

---

## 7. Xác Thực & Bảo Mật Trên Server
- Mọi request sau đăng nhập đều lấy `UserId` và `Username` trực tiếp từ `ClientConnection` trên Server.
- Giới hạn tần suất `RateLimiter` theo cửa sổ trượt trên mỗi kết nối (`RATE_LIMITED`).
- Kiểm tra kích thước frame (≤ 64 KB), độ dài chuỗi, tư cách thành viên phòng, vai trò `Scientist`/`Operator`, quyền sở hữu vật phẩm và đồ thị tiên quyết câu đố.
- Mọi ngoại lệ trên một kết nối lỗi đều bị cô lập trong `ClientReadLoopAsync`, không làm gián đoạn các kết nối khác.
