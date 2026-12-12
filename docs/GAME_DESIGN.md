# GAME_DESIGN.md – Thiết Kế Trò Chơi Escape Together: The Forgotten Lab

## 1. Bối cảnh & Cốt truyện
Hai nhân viên của một cơ sở nghiên cứu ngầm tỉnh dậy sau một sự cố cộng hưởng bí ẩn trong **Thí nghiệm 09**. Hệ thống an ninh tự động kích hoạt chế độ **Phong tỏa khẩn cấp (Emergency Lockdown)**, đóng kín toàn bộ cửa chống nổ và tách biệt hai người ở hai phân khu khác nhau.

Nguồn điện dự phòng chỉ duy trì được **30 phút**. Nếu hết giờ, toàn bộ khu thí nghiệm sẽ mất điện vĩnh viễn. Cả hai phải liên lạc qua hệ thống nội bộ để giải mã từng lớp bảo vệ, khám phá sự thật đằng sau Thí nghiệm 09 và cùng lúc kích hoạt **Chốt Thoát Hiểm Kép**.

---

## 2. Nhân vật & Hai Căn Phòng Bất Đối Xứng

### 2.1. Player A – Scientist (Khu A: Phòng Thí Nghiệm Sinh Học)
- **Ảnh nền:** `assets/images/scientist_room.jpg`
- **Đặc điểm:** Giữ các sơ đồ kỹ thuật điện cho Khu B, chuỗi ký hiệu gốc, giá dung dịch có mã hóa màu, máy tổng hợp hóa chất, dao động ký đo sóng cứu hộ, máy tính bàn của Tiến sĩ Vance và két sắt âm tường.

### 2.2. Player B – Operator (Khu B: Phòng Điều Khiển An Ninh)
- **Ảnh nền:** `assets/images/operator_room.jpg`
- **Đặc điểm:** Giữ hộp dụng cụ, tủ cầu dao nguồn tổng, biển đồng lịch sử cơ sở, bảng quy đổi ký hiệu → chữ số, tài liệu công thức ổn định, thiết bị an ninh trung tâm, máy thu phát Radio khẩn cấp và máy lưu trữ hồ sơ sự cố mật.

---

## 3. Đồ Thị Phụ Thuộc 7 Câu Đố & Vòng Đời Trạng Thái

```mermaid
flowchart LR
    P1["Puzzle 1\nGiải Mã Ký Hiệu\n(Scientist: 4179)"]
    P2["Puzzle 2\nKhôi Phục Nguồn Điện\n(Operator: 1011)"]
    P3["Puzzle 3\nCông Thức Dung Dịch\n(Scientist: B3-R1-Y4)"]
    P4["Puzzle 4\nMật Khẩu An Ninh\n(Operator: HELIX-1984-X9)"]
    P5["Puzzle 5\nTín Hiệu Tần Số\n(Operator: 108.5-DELTA)"]
    P6["Puzzle 6\nThí Nghiệm Bí Mật\n(Scientist: NOVA-C09-0314)"]
    P7["Puzzle 7\nThoát Hiểm Kép\n(Sci: OMEGA-72 + Op: SIGMA-48)"]

    P1 --> P3 --> P5 --> P7
    P2 --> P4 --> P6 --> P7
```

```mermaid
stateDiagram-v2
    [*] --> Waiting : Tạo phòng
    Waiting --> Ready : Đủ 2 người & cả hai Sẵn sàng
    Ready --> Waiting : 1 người hủy Sẵn sàng hoặc rời phòng
    Ready --> Playing : Chủ phòng nhấn Bắt đầu
    Playing --> Won : Cả 2 xác nhận xong Puzzle 7
    Playing --> Lost : Hết 30 phút (UTC Deadline)
    Playing --> Aborted : 1 người rời trận / mất kết nối
    Won --> Waiting : ReturnToLobby
    Lost --> Waiting : ReturnToLobby
    Aborted --> Waiting : ReturnToLobby
```

---

## 4. Danh Mục 19 Đối Tượng Tương Tác (Server Catalog)

### 4.1. Phòng Scientist – Khu A (`9 đối tượng`)
| ObjectId | Tên hiển thị | Tọa độ chuẩn hóa `(X, Y, W, H)` | Mở từ đầu | Vai trò trong gameplay |
|---|---|---|---|---|
| `sci_circuit_diagram` | Sơ đồ Điện Dự Phòng | `0.055, 0.165, 0.175, 0.255` | Có | Chứa quy tắc 4 cầu dao `ON-OFF-ON-ON` (1011) cho Puzzle 2 |
| `sci_symbol_board` | Bảng Ký Hiệu Mẫu Vật | `0.060, 0.470, 0.108, 0.410` | Có | Hiển thị chuỗi 4 ký hiệu `▲ ◆ ● ★` cho Puzzle 1 |
| `sci_specimen_cabinet` | Tủ Mẫu Sinh Học | `0.172, 0.470, 0.076, 0.410` | Có | Bàn phím số nhập đáp án **Puzzle 1**; mở xong cho nhặt `item_catalyst_vial` |
| `sci_reagent_rack` | Giá Ống Dung Dịch Mẫu | `0.338, 0.528, 0.085, 0.110` | Có | Hiển thị mã màu giả tưởng `R1, G2, B3, Y4` cho Puzzle 3 |
| `sci_chemistry_bench` | Bàn Tổng Hợp Hóa Chất | `0.265, 0.295, 0.175, 0.230` | Mở sau P1 | Lắp `item_catalyst_vial`, sau đó pha chế giải **Puzzle 3** |
| `sci_signal_scope` | Dao Động Ký Tín Hiệu | `0.448, 0.450, 0.112, 0.165` | Mở sau P3 | Hiển thị `104.0 MHz + 4.5 MHz` và băng `DELTA` cho Puzzle 5 |
| `sci_lab_monitor` | Màn Hình Bàn Thí Nghiệm | `0.602, 0.448, 0.145, 0.200` | Mở sau P2 | Hiển thị Phần 1 (`HELIX`), Phần 3 (`X9`) và cấu trúc mật khẩu Puzzle 4 |
| `sci_hidden_safe` | Két Bí Mật Tiến Sĩ Vance | `0.665, 0.200, 0.120, 0.220` | Mở sau P4 | Hiển thị giờ sự cố `0314` và nhập xác thực **Puzzle 6** |
| `sci_exit_panel` | Bảng Khóa Cửa Khí Khu A | `0.785, 0.445, 0.195, 0.390` | Mở sau P5+P6 | Scientist nhập Mã Alpha (`OMEGA-72`) của Operator cho **Puzzle 7** |

### 4.2. Phòng Operator – Khu B (`10 đối tượng`)
| ObjectId | Tên hiển thị | Tọa độ chuẩn hóa `(X, Y, W, H)` | Mở từ đầu | Vai trò trong gameplay |
|---|---|---|---|---|
| `op_fuse_drawer` | Hộp Dụng Cụ Khẩn Cấp | `0.048, 0.725, 0.168, 0.245` | Có | Chứa vật phẩm `item_spare_fuse` (Cầu chì gốm 30A) |
| `op_breaker_panel` | Tủ Cầu Dao Điện | `0.042, 0.285, 0.125, 0.345` | Có | Lắp `item_spare_fuse`, sau đó gạt 4 công tắc A–D giải **Puzzle 2** |
| `op_vault_plaque` | Biển Đồng Khu B | `0.412, 0.268, 0.178, 0.152` | Có | Khắc năm thành lập `1984` (Phần 2 mật khẩu Puzzle 4) |
| `op_decoding_ledger` | Bảng Quy Đổi Ký Hiệu | `0.425, 0.630, 0.095, 0.115` | Có | Bảng dịch `●=7, ■=2, ▲=4, ★=9, ◆=1, ✚=6` cho Puzzle 1 |
| `op_formula_manual` | Tài Liệu Công Thức Ổn Định | `0.218, 0.620, 0.110, 0.090` | Mở sau P1 | Thứ tự màu giả tưởng: `Azure → Crimson → Amber` cho Puzzle 3 |
| `op_security_terminal` | Thiết Bị An Ninh Chính | `0.242, 0.435, 0.285, 0.195` | Mở sau P2 | Màn hình đăng nhập nhập đáp án **Puzzle 4** |
| `op_radio_console` | Máy Thu Phát Radio | `0.542, 0.540, 0.120, 0.130` | Mở sau P3 | Chỉnh tần số + băng tần giải **Puzzle 5** |
| `op_classified_drawer` | Ngăn Kéo Hồ Sơ Mật | `0.665, 0.615, 0.132, 0.235` | Mở sau P4 | Chứa vật phẩm `item_incident_keycard` |
| `op_incident_archive` | Máy Lưu Trữ Hồ Sơ Sự Cố | `0.672, 0.445, 0.115, 0.165` | Mở sau P4 | Dùng `item_incident_keycard` để giải mã ra `NOVA` & `C09` (điều kiện Puzzle 6) |
| `op_exit_panel` | Bảng Điều Khiển Thoát Hiểm | `0.815, 0.330, 0.172, 0.520` | Mở sau P5+P6 | Operator nhập Mã Beta (`SIGMA-48`) của Scientist cho **Puzzle 7** |

---

## 5. Danh Mục 5 Vật Phẩm Kho Đồ (Inventory)

| ItemId | Tên vật phẩm | Chủ sở hữu | Nguồn nhận | Công dụng & Tiêu hao |
|---|---|---|---|---|
| `item_spare_fuse` | Cầu chì gốm 30A | Operator | Nhặt từ `op_fuse_drawer` | Lắp vào `op_breaker_panel` để mở khóa công tắc Puzzle 2 (Tiêu hao) |
| `item_catalyst_vial` | Ống xúc tác Azure (B3) | Scientist | Nhặt từ `sci_specimen_cabinet` sau P1 | Lắp vào `sci_chemistry_bench` để mở khóa pha chế Puzzle 3 (Tiêu hao) |
| `item_incident_keycard` | Thẻ giải mã Sự cố #09 | Operator | Nhặt từ `op_classified_drawer` sau P4 | Quẹt lên `op_incident_archive` để giải mã báo cáo #09 (Tiêu hao) |
| `item_override_key_alpha` | Chip Ghi Đè Alpha (Mảnh 1) | Operator | Thưởng tự động sau khi giải P5 | Kiểm tra để đọc mã **`OMEGA-72`** gửi cho Scientist (Không tiêu hao) |
| `item_override_key_beta` | Mô-đun Khóa Sinh Học Beta (Mảnh 2) | Scientist | Thưởng tự động sau khi giải P6 | Kiểm tra để đọc mã **`SIGMA-48`** gửi cho Operator (Không tiêu hao) |

---

## 6. Chi Tiết 7 Câu Đố Hợp Tác & Hệ Thống Gợi Ý 3 Cấp

### Puzzle 1 – Giải Mã Ký Hiệu (`symbol_decoder`)
- **Tiên quyết:** Không (mở sẵn từ đầu).
- **Manh mối Scientist (`sci_symbol_board`):** `▲ ◆ ● ★`.
- **Manh mối Operator (`op_decoding_ledger`):** `●=7, ■=2, ▲=4, ★=9, ◆=1, ✚=6`.
- **Đáp án chính xác (Scientist nhập tại `sci_specimen_cabinet`):** **`4179`**.
- **Hiệu ứng liên phòng:** Mở Tủ Mẫu (cho nhặt `item_catalyst_vial`), mở `sci_chemistry_bench` (Khu A) và mở `op_formula_manual` (Khu B).
- **Gợi ý 3 cấp:** (1) Đối chiếu Bảng Ký Hiệu Khu A với Bảng Quy Đổi Khu B → (2) Đọc đúng thứ tự `▲ ◆ ● ★` → (3) `▲=4, ◆=1, ●=7, ★=9` ⇒ nhập `4179`.

### Puzzle 2 – Khôi Phục Nguồn Điện (`power_restoration`)
- **Tiên quyết:** Không (mở sẵn từ đầu), yêu cầu lắp `item_spare_fuse` vào `op_breaker_panel`.
- **Manh mối Scientist (`sci_circuit_diagram`):** A=ON, B=OFF, C=ON, D=ON (`1011`).
- **Thao tác Operator:** Nhặt `item_spare_fuse` ở `op_fuse_drawer` → lắp vào `op_breaker_panel` → gạt công tắc.
- **Đáp án chính xác (Operator gửi tại `op_breaker_panel`):** **`1011`** (chấp nhận cả `ON-OFF-ON-ON`).
- **Hiệu ứng liên phòng:** Cấp điện cho `op_security_terminal` (Khu B) và bật sáng `sci_lab_monitor` (Khu A).
- **Gợi ý 3 cấp:** (1) Lấy cầu chì 30A và hỏi Sơ đồ Điện của Scientist → (2) Lắp cầu chì, đối chiếu 4 quy tắc A–D → (3) A=ON, B=OFF, C=ON, D=ON (`1011`).

### Puzzle 3 – Công Thức Dung Dịch (`chemical_formula`)
- **Tiên quyết:** Đã giải Puzzle 1 + Đã lắp `item_catalyst_vial` vào `sci_chemistry_bench`.
- **Manh mối Operator (`op_formula_manual`):** Thứ tự màu giả tưởng `Azure (Xanh Lam) → Crimson (Đỏ Thẫm) → Amber (Vàng Hổ Phách)`, không dùng Emerald.
- **Manh mối Scientist (`sci_reagent_rack`):** `R1=Crimson`, `G2=Emerald`, `B3=Azure`, `Y4=Amber`.
- **Đáp án chính xác (Scientist gửi tại `sci_chemistry_bench`):** **`B3-R1-Y4`**.
- **Hiệu ứng liên phòng:** Mở `sci_signal_scope` (Khu A) và mở `op_radio_console` (Khu B).
- **Gợi ý 3 cấp:** (1) Lắp ống B3 và hỏi công thức màu bên Operator → (2) Map Azure/Crimson/Amber sang mã R1/G2/B3/Y4 → (3) Gửi `B3-R1-Y4`.

### Puzzle 4 – Mật Khẩu An Ninh (`security_password`)
- **Tiên quyết:** Đã giải Puzzle 2.
- **Manh mối Scientist (`sci_lab_monitor`):** Cấu trúc `[TÊN_DỰ_ÁN]-[NĂM]-[MÃ_THẺ]`, Phần 1 = `HELIX`, Phần 3 = `X9`.
- **Manh mối Operator (`op_vault_plaque`):** Năm thành lập = `1984`.
- **Đáp án chính xác (Operator gửi tại `op_security_terminal`):** **`HELIX-1984-X9`**.
- **Hiệu ứng liên phòng:** Mở `op_classified_drawer` & `op_incident_archive` (Khu B) và mở chốt từ trường `sci_hidden_safe` (Khu A).
- **Gợi ý 3 cấp:** (1) Đọc Màn hình Khu A và Biển đồng Khu B → (2) Ghép 3 phần bằng dấu gạch ngang → (3) Nhập `HELIX-1984-X9`.

### Puzzle 5 – Tín Hiệu Tần Số (`frequency_signal`)
- **Tiên quyết:** Đã giải Puzzle 3.
- **Manh mối Scientist (`sci_signal_scope`):** Carrier `104.0 MHz`, Harmonic Offset `+4.5 MHz`, Band `DELTA`.
- **Tính toán hợp tác:** `104.0 + 4.5 = 108.5 MHz`, băng `DELTA`.
- **Đáp án chính xác (Operator gửi tại `op_radio_console`):** **`108.5-DELTA`**.
- **Phần thưởng:** Operator nhận `item_override_key_alpha` chứa mã **`OMEGA-72`**. Nếu P6 đã xong, mở khóa ngay Cửa thoát hiểm ở cả 2 phòng!

### Puzzle 6 – Thí Nghiệm Bí Mật (`secret_experiment`)
- **Tiên quyết:** Đã giải Puzzle 4 + Operator đã dùng `item_incident_keycard` giải mã `op_incident_archive`.
- **Manh mối Operator (`op_incident_archive` sau giải mã):** Đối tượng `NOVA`, Buồng `C09`.
- **Manh mối Scientist (`sci_hidden_safe`):** Thời điểm sự cố `0314`, cấu trúc `[ĐỐI_TƯỢNG]-[BUỒNG]-[GIỜ]`.
- **Đáp án chính xác (Scientist gửi tại `sci_hidden_safe`):** **`NOVA-C09-0314`**.
- **Phần thưởng:** Scientist nhận `item_override_key_beta` chứa mã **`SIGMA-48`**. Nếu P5 đã xong, mở khóa ngay Cửa thoát hiểm ở cả 2 phòng!

### Puzzle 7 – Thoát Hiểm Kép (`final_escape`)
- **Tiên quyết:** Đã giải **cả Puzzle 5 và Puzzle 6**.
- **Cơ chế bất đối xứng bắt buộc 2 người cùng tham gia:**
  1. Operator mở kho đồ → kiểm tra `Chip Ghi Đè Alpha` → đọc **`OMEGA-72`** cho Scientist → Scientist nhập **`OMEGA-72`** tại `sci_exit_panel` (Chốt A kích hoạt).
  2. Scientist mở kho đồ → kiểm tra `Mô-đun Khóa Beta` → đọc **`SIGMA-48`** cho Operator → Operator nhập **`SIGMA-48`** tại `op_exit_panel` (Chốt B kích hoạt).
- **Kết quả:** Khi cả Chốt A và Chốt B đều được kích hoạt ⇒ **CHIẾN THẮNG (`MatchResult.Won`)**, dừng đồng hồ và lưu thành tích vào SQLite!

---

## 7. Hướng Dẫn Phá Đảo Nhanh (Complete Walkthrough)
1. **Operator** nhấn `Hộp Dụng Cụ` → nhặt `Cầu chì gốm 30A` → nhấn `Tủ Cầu Dao` → lắp cầu chì.
2. **Scientist** xem `Sơ đồ Điện` (nhắn Operator: `1011`) và xem `Bảng Ký Hiệu` (nhắn Operator: `▲ ◆ ● ★`).
3. **Operator** xem `Bảng Quy Đổi` (nhắn Scientist: `4179`) và gạt cầu dao `A=ON, B=OFF, C=ON, D=ON` (`1011`) tại `Tủ Cầu Dao` (**Xong P2**).
4. **Scientist** nhập `4179` tại `Tủ Mẫu Sinh Học` (**Xong P1**), nhặt `Ống xúc tác Azure (B3)` từ Tủ Mẫu, lắp vào `Bàn Tổng Hợp Hóa Chất`.
5. **Operator** đọc `Tài Liệu Công Thức` (nhắn Scientist: `Xanh Lam - Đỏ Thẫm - Hổ Phách`) và xem `Biển Đồng` (`1984`).
6. **Scientist** xem `Giá Ống Mẫu` (`B3-R1-Y4`), nhập `B3-R1-Y4` tại `Bàn Hóa Chất` (**Xong P3**); đồng thời xem `Màn Hình Lab` nhắn Operator `HELIX` và `X9`.
7. **Operator** nhập `HELIX-1984-X9` tại `Thiết Bị An Ninh` (**Xong P4**).
8. **Scientist** xem `Dao Động Ký` (`104.0 + 4.5 = 108.5`, băng `DELTA`) nhắn Operator.
9. **Operator** chỉnh `Máy Radio` sang `108.5-DELTA` (**Xong P5**, nhận Chip Alpha `OMEGA-72`); mở `Ngăn Kéo Hồ Sơ` nhặt `Thẻ giải mã #09` → dùng lên `Máy Hồ Sơ Sự Cố` → nhắn Scientist `NOVA` và `C09`.
10. **Scientist** nhập `NOVA-C09-0314` tại `Két Bí Mật` (**Xong P6**, nhận Mô-đun Beta `SIGMA-48`).
11. Hai người trao đổi mã trong kho đồ: **Scientist** nhập `OMEGA-72` tại `Bảng Khóa Khu A`, **Operator** nhập `SIGMA-48` tại `Bảng Thoát Hiểm Khu B` (**Xong P7 → CHIẾN THẮNG!**).
