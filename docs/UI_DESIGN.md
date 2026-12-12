# UI_DESIGN.md – Thiết Kế Giao Diện Người Dùng (WPF / XAML)

## 1. Định Hướng Thẩm Mỹ (Design System)
- **Phong cách:** *Dark Mystery – Industrial Laboratory* (Phòng thí nghiệm ngầm u tối, tương phản cao, điểm nhấn đèn LED công nghiệp).
- **Tệp chủ đề tập trung:** `src/EscapeTogether.Client/Themes/LabTheme.xaml`.

| Vai trò màu | Mã Hex | Ứng dụng trong giao diện |
|---|---|---|
| Nền sâu (Background) | `#0D1117` | Nền cửa sổ chính, khung tối phía sau hình phòng |
| Bề mặt (Surface) | `#161B22` | Thẻ giao diện (`LabCard`), thanh HUD, hộp thoại overlay |
| Bề mặt nổi (Elevated) | `#1E2631` | Nút phụ (`SecondaryGameButton`), ô kho đồ |
| Viền tinh tế (Border) | `#30363D` | Đường viền card, TextBox, khung chat |
| Màu chủ đạo (Primary) | `#00D084` | Nút chính (`PrimaryGameButton`), chỉ báo kết nối, câu đố hoàn thành, đồng hồ bình thường |
| Màu nhấn phụ (Cyan) | `#38BDF8` | Khung manh mối, tên đồng đội, câu đố đang mở |
| Văn bản phụ (Secondary) | `#94A3B8` | Nhãn phụ, chú thích định dạng, timestamp |
| Cảnh báo (Warning) | `#F59E0B` | Nút gợi ý, đồng hồ dưới 5 phút, yêu cầu lắp vật phẩm |
| Nguy hiểm (Danger) | `#EF4444` | Nút thoát/rời trận, thông báo lỗi, đồng hồ dưới 1 phút, màn hình thất bại |

- **Kiểu chữ (Typography):** `Segoe UI` / `Segoe UI Semibold` cho giao diện tiếng Việt rõ nét; `Consolas` cho mã phòng, đồng hồ đếm ngược, bàn phím số, tần số Radio và khung manh mối kỹ thuật.
- **Điều khiển tùy biến:** Toàn bộ nút bấm, ô nhập liệu (`LabTextBox`, `LabPasswordBox`) và thẻ thông tin đều có `ControlTemplate` bo góc và phản hồi hover/pressed riêng, tránh hoàn toàn giao diện mặc định thô cứng của WPF.

---

## 2. Sơ Đồ Luồng Điều Hướng 16 Màn Hình & Hộp Thoại

```mermaid
flowchart TD
    S1["1. Splash / Loading"] --> S2["2. Login"]
    S2 <--> S3["3. Register"]
    S2 <--> S15["15. Settings"]
    S2 -->|"Đăng nhập thành công"| S4["4. Main Menu"]

    S4 --> S5["5. Create Room"]
    S4 --> S6["6. Join Room"]
    S4 --> S14["14. Game History"]
    S4 --> S16["16. How to Play"]
    S4 --> S15
    S4 -->|"Đăng xuất"| S2

    S5 --> S7["7. Lobby (+ Lobby Chat)"]
    S6 --> S7
    S7 -->|"StartGame"| S89["8. Scientist Gameplay\n9. Operator Gameplay"]

    S89 <--> S10["10. Object & Puzzle Dialog\n(Keypad / Breakers / Mixer / Radio / Text)"]
    S89 <--> S11["11. Inventory Inspection Dialog"]
    S89 -->|"Puzzle 7 Hoàn tất"| S12["12. Victory Screen"]
    S89 -->|"Hết giờ / Ngắt kết nối"| S13["13. Defeat / Aborted Screen"]
    S12 --> S7
    S12 --> S4
    S13 --> S7
    S13 --> S4
```

---

## 3. Kỹ Thuật Căn Chỉnh Hotspot Theo Mọi Độ Phân Giải

Một lỗi phổ biến của game 2D Point & Click trên WPF là vùng nhấn (*hotspot*) bị lệch khỏi đồ vật khi thay đổi kích thước cửa sổ (`1366×768` so với `1920×1080` hoặc DPI 125%).

`GameplayView.xaml` và `HotspotItemViewModel.cs` giải quyết dứt điểm bằng cách:
1. Server gửi tọa độ chuẩn hóa trong đoạn `[0.0 .. 1.0]` (`X`, `Y`, `Width`, `Height`) khớp chính xác với từng thiết bị trên ảnh nền `16:9`.
2. Client đặt ảnh nền `1600×900` và `ItemsControl` các hotspot vào **cùng một `Canvas Width="1600" Height="900"`** nằm bên trong **`<Viewbox Stretch="Uniform">`**.
3. Khi người dùng kéo giãn cửa sổ hay bật Fullscreen trên `1366×768` hoặc `1920×1080`, `Viewbox` tự co giãn đồng nhất cả ảnh lẫn tọa độ Canvas, giữ hotspot bám khít 100% lên từng đồ vật.

---

## 4. Các Bộ Điều Khiển Giải Đố Chuyên Biệt (Overlay Dialog)
Thay vì chỉ hiển thị một ô nhập văn bản đơn điệu, hộp thoại tương tác trong `GameplayView.xaml` tự thích ứng theo `PuzzleInteractionKind`:
- **Puzzle 1 (`Keypad`):** Bàn phím số điện tử 0–9 kèm màn hình LED xanh ngọc và nút `C` / `⌫`.
- **Puzzle 2 (`BreakerSwitches`):** 4 công tắc cầu dao công nghiệp `A`, `B`, `C`, `D` đổi màu Xanh (`ON`) / Đỏ (`OFF`).
- **Puzzle 3 (`ChemicalMixer`):** 4 nút chọn ống dung dịch theo màu (`R1 Đỏ`, `G2 Ngọc`, `B3 Xanh Lam`, `Y4 Hổ Phách`) kèm nút pha lại.
- **Puzzle 5 (`RadioFrequency`):** Bộ dò tần số `±0.5 / ±1.0 MHz` kèm màn hình MHz và 4 nút chọn băng tần (`ALPHA`, `BETA`, `DELTA`, `OMEGA`).
- **Puzzle 4, 6, 7 (`TextPassword`, `DocumentDecrypt`, `DualOverride`):** Ô nhập terminal `Consolas` tự viết hoa kèm hiển thị trạng thái Chốt A / Chốt B trực tiếp cho Puzzle 7.

---

## 5. Ảnh Chụp Thực Tế Giao Diện Đã Kiểm Chứng

- **Màn hình Splash (`1280×720` DIP / `1600×900` ở DPI 125%):** `docs/screenshots/client_splash.png`
- **Màn hình Đăng nhập (`1280×720` DIP / `1600×900` ở DPI 125%):** `docs/screenshots/client_login.png`
