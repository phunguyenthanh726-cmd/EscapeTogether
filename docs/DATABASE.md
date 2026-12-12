# DATABASE.md – Thiết Kế Cơ Sở Dữ Liệu SQLite & EF Core

## 1. Chiến Lược Lưu Trữ
Dự án phân tách rõ giữa **dữ liệu bền vững** và **trạng thái tạm thời**:
- **SQLite (`escapetogether.db`):** Lưu tài khoản người dùng (`Users`), lịch sử trận đấu (`Matches`) và danh sách người tham gia từng trận kèm vai trò (`MatchParticipants`).
- **Bộ nhớ RAM trên Server (`RoomManager` / `GameRoom`):** Lưu các phòng chờ đang mở, trạng thái sẵn sàng, tiến độ 7 câu đố, kho đồ và đồng hồ trận đấu đang diễn ra để đạt độ trễ cực thấp và tránh ghi/đọc đĩa không cần thiết.

---

## 2. Sơ Đồ Thực Thể Quan Hệ (ER Diagram)

```mermaid
erDiagram
    Users ||--o{ MatchParticipants : "tham gia"
    Matches ||--|{ MatchParticipants : "gồm 2 người chơi"

    Users {
        INTEGER Id PK
        TEXT Username "NOT NULL, max 32"
        TEXT NormalizedUsername "NOT NULL, UNIQUE, max 32"
        TEXT PasswordHash "NOT NULL, PBKDF2-SHA256, max 256"
        TEXT CreatedAtUtc "NOT NULL"
    }

    Matches {
        INTEGER Id PK
        TEXT RoomCode "NOT NULL, max 16"
        TEXT StartedAtUtc "NOT NULL"
        TEXT EndedAtUtc "NOT NULL, INDEX"
        TEXT Result "NOT NULL (Won | Lost | Aborted)"
        INTEGER DurationSeconds "NOT NULL"
        INTEGER SolvedPuzzleCount "NOT NULL"
        INTEGER HintCount "NOT NULL"
    }

    MatchParticipants {
        INTEGER Id PK
        INTEGER MatchId FK "NOT NULL, CASCADE DELETE"
        INTEGER UserId FK "NOT NULL, RESTRICT DELETE"
        TEXT PlayerRole "NOT NULL (Scientist | Operator)"
    }
```

---

## 3. Chi Tiết Ràng Buộc & Chỉ Mục (`AppDbContext.cs`)

| Bảng | Khóa chính | Khóa ngoại | Chỉ mục (Index) & Ràng buộc |
|---|---|---|---|
| `Users` | `Id` (Auto-increment) | — | `UNIQUE INDEX` trên `NormalizedUsername` giúp chống đăng ký trùng bất kể chữ hoa/thường (`DrVance` == `drvance`) |
| `Matches` | `Id` (Auto-increment) | — | `INDEX` trên `EndedAtUtc` tối ưu sắp xếp lịch sử trận gần nhất trước |
| `MatchParticipants` | `Id` (Auto-increment) | `MatchId → Matches(Id)` (`CASCADE`)<br>`UserId → Users(Id)` (`RESTRICT`) | `UNIQUE INDEX` trên `(MatchId, UserId)` đảm bảo 1 user không xuất hiện 2 lần trong cùng 1 trận; `INDEX` trên `UserId` tối ưu truy vấn lịch sử theo tài khoản |

---

## 4. Chiến Lược Khởi Tạo & An Toàn Đa Luồng (`AppDbContextFactory.cs`)

1. **Khởi tạo tự động không cần cài đặt ngoài:** Khi `TcpGameServer.StartAsync` chạy, `AppDbContextFactory.InitializeAsync` thực thi:
   - `EnsureCreatedAsync()` để tự động tạo file SQLite và toàn bộ bảng/chỉ mục/khóa ngoại nếu chưa tồn tại.
   - `PRAGMA journal_mode=WAL;` bật chế độ Write-Ahead Logging giúp đọc/ghi đồng thời ổn định trên SQLite.
   - `PRAGMA foreign_keys=ON;` ép kiểm tra toàn vẹn khóa ngoại.
   - Nếu `ServerOptions.SeedDemoAccounts == true`, tạo sẵn 2 tài khoản thử nghiệm cục bộ (`scientist_demo`, `operator_demo`) với mật khẩu đã băm PBKDF2-SHA256.
2. **Tạo mới `AppDbContext` theo từng thao tác:** `UserRepository` và `MatchRepository` luôn dùng `await using AppDbContext db = _dbFactory.CreateDbContext();` và dùng `.AsNoTracking()` cho truy vấn chỉ đọc.

---

## 5. Luồng Ghi & Đọc Lịch Sử Trận Đấu

- **Ghi đúng 1 lần:** Trong `MessageRouter`, ngay khi trạng thái phòng chuyển từ `Playing` sang `Won`, `Lost` hoặc `Aborted` dưới khóa `lock (room.SyncRoot)`, cờ `room.MatchResultPersisted` được kiểm tra và gán `true` nguyên tử trước khi gọi `MatchRepository.SaveMatchAsync(...)`.
- **Truy vấn theo tài khoản:** Khi Client gửi `GetMatchHistoryRequest`, Server lấy `conn.UserId` từ phiên đã đăng nhập (không tin ID từ Client), truy vấn `Matches` kết hợp `Include(m => m.Participants).ThenInclude(p => p.User)` và trả về danh sách `MatchHistoryEntryDto` chứa vai trò của người dùng cùng tên đồng đội tương ứng.
