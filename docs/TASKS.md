# TASKS.md – Danh sách công việc và Tiêu chí nghiệm thu

| ID | Giai đoạn | Hạng mục | Tiêu chí nghiệm thu | Trạng thái |
|---|---|---|---|---|
| T01 | Phase 0 | Kiểm tra môi trường & khởi tạo Solution | Có Git repo, `EscapeTogether.sln`, 4 project `.csproj`, `AGENTS.md`, `PROGRESS.md` | Hoàn thành |
| T02 | Phase 1 | Giao thức & Framing (`EscapeTogether.Shared`) | Đầy đủ DTOs, Enums, `MessageTypes`, `MessageEnvelope`, `MessageFramer` 4-byte Big-Endian | Hoàn thành |
| T03 | Phase 1 | Lõi TCP Server (`TcpGameServer`, `ClientConnection`) | Chấp nhận nhiều kết nối đồng thời, đọc khung phân mảnh/gộp, ghi đồng bộ hóa, xử lý ngắt kết nối | Hoàn thành |
| T04 | Phase 2 | SQLite & EF Core (`AppDbContext`, Repositories) | Bảng `Users`, `Matches`, `MatchParticipants`, khóa ngoại, unique username, index | Hoàn thành |
| T05 | Phase 2 | Hệ thống xác thực & Session | Register, Login, Logout, PBKDF2-SHA256, chống giả mạo danh tính, rate limiting | Hoàn thành |
| T06 | Phase 3 | Phòng chờ Multiplayer & Chat thời gian thực | Create/Join/Leave/Ready/Start, tối đa 2 người, cô lập phòng, dọn phòng trống, chat theo phòng | Hoàn thành |
| T07 | Phase 4 | Lõi Game Engine & Kho đồ & Gợi ý & Đếm ngược | Role Scientist/Operator, cô lập manh mối, Inventory collect/inspect/use/consume, Hint 3 cấp, UTC deadline | Hoàn thành |
| T08 | Phase 5 | Hoàn thiện 7 câu đố hợp tác & kết thúc trận | Đủ 7 puzzle theo đồ thị phụ thuộc (1→3→5, 2→4→6, 5+6→7), đồng thời 2 người ở P7, lưu Match 1 lần | Hoàn thành |
| T09 | Phase 6 | Tài nguyên hình ảnh & âm thanh gốc | Ảnh nền 2 phòng, menu, logo, victory/defeat, icon kho đồ, âm thanh WAV BGM + SFX, ghi `ASSET_LICENSES.md` | Hoàn thành |
| T10 | Phase 6 | Ứng dụng WPF Client (Simple MVVM) | Đủ 16 màn hình/hộp thoại, chủ đề Dark Mystery Industrial Lab, hotspot đồng bộ khi resize 1366×768 & 1920×1080 | Hoàn thành |
| T11 | Phase 7 | Kiểm thử tự động xUnit | 22/22 Passed: framing, auth, lobby, 7 puzzle, bảo mật, timer, disconnect, rate limiter, lịch sử qua TCP thật | Hoàn thành |
| T12 | Phase 7 | Kiểm chứng End-to-End 2 Client & Release | Đã kiểm chứng Server.exe + 2 Client.exe + ảnh chụp thực tế + Release EXE (LAN 2 PC vật lý ghi checklist thủ công) | Hoàn thành (cục bộ) |
| T13 | Phase 8 | Tài liệu kỹ thuật & sơ đồ Mermaid | `README.md`, `PRD.md`, `GAME_DESIGN.md`, `ARCHITECTURE.md`, `NETWORK_PROTOCOL.md`, `DATABASE.md`, `UI_DESIGN.md`, `TESTING.md`, `ASSET_LICENSES.md` | Hoàn thành |
| T14 | Phase 8 | Tài liệu học tập, vấn đáp, báo cáo & demo | `LEARNING_GUIDE.md` (9 cấp độ), `DEFENSE_GUIDE.md` (55 câu), `REPORT.md` (20 mục), `DEMO_SCRIPT.md` | Hoàn thành |
| T15 | Phase 9 | Scripts & Đóng gói Release | 6 script PowerShell, `dotnet publish`, kiểm chứng bản build release thực tế, hoàn tất `PROGRESS.md` | Hoàn thành |
