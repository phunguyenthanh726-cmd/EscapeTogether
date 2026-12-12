# ASSET_LICENSES.md – Danh Mục & Bản Quyền Tài Nguyên

Toàn bộ tài nguyên hình ảnh và âm thanh trong dự án **Escape Together – The Forgotten Lab** đều là tài nguyên gốc được tạo riêng cho dự án học thuật NT106, **không** sử dụng ảnh chụp màn hình hay tài sản có bản quyền từ bất kỳ trò chơi thương mại nào.

## 1. Tài nguyên Hình ảnh (`assets/images/`)

| Đường dẫn | Kích thước / Định dạng | Mô tả sử dụng | Phương thức tạo & Nguồn gốc | Giấy phép |
|---|---|---|---|---|
| `assets/images/scientist_room.jpg` | 16:9 JPEG | Phông nền tương tác Khu A – Phòng Thí Nghiệm Sinh Học | Tạo mới bằng AI Image Generation (Nano Banana) theo kịch bản gốc của dự án | Tài nguyên gốc của dự án (Educational / Non-commercial) |
| `assets/images/operator_room.jpg` | 16:9 JPEG | Phông nền tương tác Khu B – Phòng Điều Khiển An Ninh | Tạo mới bằng AI Image Generation (Nano Banana) theo kịch bản gốc của dự án | Tài nguyên gốc của dự án (Educational / Non-commercial) |
| `assets/images/menu_bg.jpg` | 16:9 JPEG | Ảnh nền Splash, Login, Register, Main Menu, Lobby | Tạo mới bằng AI Image Generation (Nano Banana) theo kịch bản gốc của dự án | Tài nguyên gốc của dự án (Educational / Non-commercial) |
| `assets/images/victory_bg.jpg` | 16:9 JPEG | Minh họa màn hình Chiến thắng (cửa hầm mở đón ánh sáng) | Tạo mới bằng AI Image Generation (Nano Banana) theo kịch bản gốc của dự án | Tài nguyên gốc của dự án (Educational / Non-commercial) |
| `assets/images/defeat_bg.jpg` | 16:9 JPEG | Minh họa màn hình Thất bại / Hết giờ (mất điện báo động đỏ) | Tạo mới bằng AI Image Generation (Nano Banana) theo kịch bản gốc của dự án | Tài nguyên gốc của dự án (Educational / Non-commercial) |
| `assets/images/logo.jpg` | 1:1 JPEG | Biểu trưng trò chơi (hai khung phòng lồng nhau + ổ khóa mạch điện) | Tạo mới bằng AI Image Generation (Nano Banana) | Tài nguyên gốc của dự án (Educational / Non-commercial) |
| `assets/images/icons/fuse.png` | 128×128 PNG | Icon vật phẩm Cầu chì gốm 30A | Sinh đồ họa vector/raster cục bộ bằng `.NET System.Drawing` | CC0 / Tài nguyên gốc của dự án |
| `assets/images/icons/vial.png` | 128×128 PNG | Icon vật phẩm Ống xúc tác Azure (B3) | Sinh đồ họa cục bộ bằng `.NET System.Drawing` | CC0 / Tài nguyên gốc của dự án |
| `assets/images/icons/keycard.png` | 128×128 PNG | Icon vật phẩm Thẻ giải mã Sự cố #09 | Sinh đồ họa cục bộ bằng `.NET System.Drawing` | CC0 / Tài nguyên gốc của dự án |
| `assets/images/icons/chip_alpha.png` | 128×128 PNG | Icon vật phẩm Chip Ghi Đè Alpha | Sinh đồ họa cục bộ bằng `.NET System.Drawing` | CC0 / Tài nguyên gốc của dự án |
| `assets/images/icons/chip_beta.png` | 128×128 PNG | Icon vật phẩm Mô-đun Khóa Sinh Học Beta | Sinh đồ họa cục bộ bằng `.NET System.Drawing` | CC0 / Tài nguyên gốc của dự án |

## 2. Tài nguyên Âm thanh (`assets/audio/`)

Tất cả 9 tệp âm thanh đều là tệp **PCM WAV 16-bit Mono 22.050 Hz** được tổng hợp sóng toán học cục bộ (sine/harmonic + envelope shaping) bằng script PowerShell nội bộ, dung lượng nhẹ và hoàn toàn không phụ thuộc bản quyền bên thứ ba:

| Đường dẫn | Mục đích | Phương thức tạo | Giấy phép |
|---|---|---|---|
| `assets/audio/ambient_lab.wav` | Nhạc nền không gian phòng thí nghiệm lặp 6 giây | Tổng hợp sóng hài trầm (55 Hz / 82.5 Hz / 110 Hz + LFO) | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/btn_click.wav` | Âm nhấn nút giao diện | Tổng hợp xung sine 760 Hz (55 ms) | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/obj_interact.wav` | Âm tương tác vật thể / mở hộp thoại | Tổng hợp hợp âm 440 → 587 Hz | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/item_collect.wav` | Âm thu thập / lắp vật phẩm | Arpeggio C5–E5–A5 | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/puzzle_success.wav` | Âm giải câu đố thành công | Arpeggio C5–E5–G5–C6 | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/puzzle_fail.wav` | Âm sai đáp án / báo lỗi | Tông giảm A3 → F3 | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/warning_beep.wav` | Cảnh báo còn dưới 1 phút | Hai tiếng bíp 880 Hz | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/victory.wav` | Âm thanh chiến thắng | Chuỗi hợp âm C5–E5–G5–C6–E6 | CC0 / Tài nguyên gốc của dự án |
| `assets/audio/defeat.wav` | Âm thanh thất bại / hết giờ | Chuỗi hợp âm giảm E4–D4–B3–G3 | CC0 / Tài nguyên gốc của dự án |
