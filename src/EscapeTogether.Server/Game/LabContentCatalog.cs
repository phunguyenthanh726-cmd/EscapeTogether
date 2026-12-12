using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Server.Game;

/// <summary>
/// Complete server-side catalog of rooms, objects, items, private clues, and 7 cooperative puzzles
/// for "Escape Together – The Forgotten Lab".
///
/// Puzzle Dependency Graph:
///   Puzzle 1 (symbol_decoder)    -> Puzzle 3 (chemical_formula) -> Puzzle 5 (frequency_signal)
///   Puzzle 2 (power_restoration) -> Puzzle 4 (security_password) -> Puzzle 6 (secret_experiment)
///   Puzzle 5 + Puzzle 6          -> Puzzle 7 (final_escape - dual cooperative confirmation)
/// </summary>
public static class LabContentCatalog
{
    // Puzzle IDs
    public const string Puzzle1SymbolDecoder = "symbol_decoder";
    public const string Puzzle2PowerRestoration = "power_restoration";
    public const string Puzzle3ChemicalFormula = "chemical_formula";
    public const string Puzzle4SecurityPassword = "security_password";
    public const string Puzzle5FrequencySignal = "frequency_signal";
    public const string Puzzle6SecretExperiment = "secret_experiment";
    public const string Puzzle7FinalEscape = "final_escape";

    // Item IDs
    public const string ItemSpareFuse = "item_spare_fuse";
    public const string ItemCatalystVial = "item_catalyst_vial";
    public const string ItemIncidentKeycard = "item_incident_keycard";
    public const string ItemOverrideAlpha = "item_override_key_alpha";
    public const string ItemOverrideBeta = "item_override_key_beta";

    // Scientist Object IDs (Sector A)
    public const string ObjSciCircuitDiagram = "sci_circuit_diagram";
    public const string ObjSciSymbolBoard = "sci_symbol_board";
    public const string ObjSciSpecimenCabinet = "sci_specimen_cabinet";
    public const string ObjSciReagentRack = "sci_reagent_rack";
    public const string ObjSciChemistryBench = "sci_chemistry_bench";
    public const string ObjSciSignalScope = "sci_signal_scope";
    public const string ObjSciLabMonitor = "sci_lab_monitor";
    public const string ObjSciHiddenSafe = "sci_hidden_safe";
    public const string ObjSciExitPanel = "sci_exit_panel";

    // Operator Object IDs (Sector B)
    public const string ObjOpFuseDrawer = "op_fuse_drawer";
    public const string ObjOpBreakerPanel = "op_breaker_panel";
    public const string ObjOpVaultPlaque = "op_vault_plaque";
    public const string ObjOpDecodingLedger = "op_decoding_ledger";
    public const string ObjOpFormulaManual = "op_formula_manual";
    public const string ObjOpSecurityTerminal = "op_security_terminal";
    public const string ObjOpRadioConsole = "op_radio_console";
    public const string ObjOpClassifiedDrawer = "op_classified_drawer";
    public const string ObjOpIncidentArchive = "op_incident_archive";
    public const string ObjOpExitPanel = "op_exit_panel";

    public static readonly IReadOnlyDictionary<string, ServerItemDefinition> Items =
        new Dictionary<string, ServerItemDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            [ItemSpareFuse] = new ServerItemDefinition
            {
                Id = ItemSpareFuse,
                OwnerRole = PlayerRole.Operator,
                Name = "Cầu chì gốm 30A",
                IconKey = "fuse",
                Description = "Cầu chì dự phòng chịu tải cao dành cho tủ điện khu B.",
                InspectionText = "Nhãn kỹ thuật: 'CERAMIC FUSE 30A – Lắp vào Khe 1 của Tủ Cầu Dao (Electrical Breaker Panel) để khôi phục mạch cấp nguồn.'",
                TargetObjectId = ObjOpBreakerPanel,
                ConsumedOnUse = true
            },
            [ItemCatalystVial] = new ServerItemDefinition
            {
                Id = ItemCatalystVial,
                OwnerRole = PlayerRole.Scientist,
                Name = "Ống xúc tác Azure (B3)",
                IconKey = "vial",
                Description = "Mẫu dung dịch giả tưởng màu xanh lam (Azure-Gamma), mã B3.",
                InspectionText = "Nhãn mẫu thí nghiệm: 'COMPOUND B3 – AZURE-GAMMA (Xúc tác nền). Cần lắp vào Bàn Tổng Hợp Hóa Chất (Synthesizer Bench) trước khi pha chế.'",
                TargetObjectId = ObjSciChemistryBench,
                ConsumedOnUse = true
            },
            [ItemIncidentKeycard] = new ServerItemDefinition
            {
                Id = ItemIncidentKeycard,
                OwnerRole = PlayerRole.Operator,
                Name = "Thẻ giải mã Sự cố #09",
                IconKey = "keycard",
                Description = "Thẻ truy cập bảo mật cấp cao lấy từ Ngăn kéo Hồ sơ Mật.",
                InspectionText = "Thẻ từ màu hổ phách ghi: 'CLEARANCE LVL-4 – Dùng trên Máy lưu trữ Hồ sơ Sự cố (Classified Incident Archive) để giải mã báo cáo Thí nghiệm 09.'",
                TargetObjectId = ObjOpIncidentArchive,
                ConsumedOnUse = true
            },
            [ItemOverrideAlpha] = new ServerItemDefinition
            {
                Id = ItemOverrideAlpha,
                OwnerRole = PlayerRole.Operator,
                Name = "Chip Ghi Đè Alpha (Mảnh 1)",
                IconKey = "chip_alpha",
                Description = "Mảnh khóa thoát hiểm thứ nhất thu được từ tín hiệu Radio khẩn cấp.",
                InspectionText = "MÃ GHI ĐÈ ALPHA (CHIA SẺ CHO SCIENTIST):  OMEGA-72\nGhi chú: Scientist cần nhập mã này tại Bảng Khóa Cửa Khí Khu A (Airlock Override).",
                TargetObjectId = null,
                ConsumedOnUse = false
            },
            [ItemOverrideBeta] = new ServerItemDefinition
            {
                Id = ItemOverrideBeta,
                OwnerRole = PlayerRole.Scientist,
                Name = "Mô-đun Khóa Sinh Học Beta (Mảnh 2)",
                IconKey = "chip_beta",
                Description = "Mảnh khóa thoát hiểm thứ hai thu được từ Két Bí Mật của Tiến sĩ Vance.",
                InspectionText = "MÃ GHI ĐÈ BETA (CHIA SẺ CHO OPERATOR):  SIGMA-48\nGhi chú: Operator cần nhập mã này tại Bảng Điều Khiển Thoát Hiểm Khu B (Master Exit Console).",
                TargetObjectId = null,
                ConsumedOnUse = false
            }
        };

    public static readonly IReadOnlyList<ServerObjectDefinition> Objects =
    [
        // ==================== SECTOR A – SCIENTIST ROOM ====================
        new ServerObjectDefinition
        {
            Id = ObjSciCircuitDiagram,
            OwnerRole = PlayerRole.Scientist,
            Name = "Sơ đồ Điện Dự Phòng",
            ShortLabel = "Sơ đồ điện",
            X = 0.055, Y = 0.165, Width = 0.175, Height = 0.255,
            StartsUnlocked = true,
            LockedDescription = "Không thể đọc sơ đồ.",
            AvailableDescription = "Bản vẽ kỹ thuật phát sáng trên tường phòng thí nghiệm, ghi rõ quy tắc đóng cầu dao cấp điện dự phòng cho phòng điều khiển Khu B.",
            ClueText =
                "=== SƠ ĐỒ CẦU DAO DỰ PHÒNG KHU B (A - B - C - D) ===\n" +
                "• Quy tắc 1: Cầu dao A (Main Bus)      → BẬT (ON / 1)\n" +
                "• Quy tắc 2: Cầu dao B (Cooling Pump)  → TẮT (OFF / 0) [quá tải]\n" +
                "• Quy tắc 3: Cầu dao C (Terminal Feed) → BẬT (ON / 1)\n" +
                "• Quy tắc 4: Cầu dao D (Aux Relay)     → BẬT (ON / 1)\n" +
                "Chuỗi mục tiêu: ON - OFF - ON - ON (1011). Hãy báo cho Operator!"
        },
        new ServerObjectDefinition
        {
            Id = ObjSciSymbolBoard,
            OwnerRole = PlayerRole.Scientist,
            Name = "Bảng Ký Hiệu Mẫu Vật",
            ShortLabel = "Bảng ký hiệu",
            X = 0.060, Y = 0.470, Width = 0.108, Height = 0.410,
            StartsUnlocked = true,
            LockedDescription = "Tấm bảng bị khóa.",
            AvailableDescription = "Trên cánh trái Tủ Mẫu Sinh Học có khắc 4 ký hiệu phát sáng xếp theo thứ tự từ trái sang phải.",
            ClueText =
                "=== CHUỖI KÝ HIỆU KHẮC TRÊN TỦ MẪU ===\n" +
                "Thứ tự trái → phải:   ▲   ◆   ●   ★\n" +
                "(Tam giác  →  Hình thoi  →  Hình tròn  →  Ngôi sao)\n\n" +
                "Ghi chú dán kèm: 'Tra bảng quy đổi ký hiệu ở Phòng Điều Khiển (Operator) để lấy mã 4 chữ số mở khóa tủ.'"
        },
        new ServerObjectDefinition
        {
            Id = ObjSciSpecimenCabinet,
            OwnerRole = PlayerRole.Scientist,
            Name = "Tủ Mẫu Sinh Học (Khóa Số)",
            ShortLabel = "Tủ mẫu (P1)",
            X = 0.172, Y = 0.470, Width = 0.076, Height = 0.410,
            StartsUnlocked = true,
            LockedDescription = "Tủ đang khóa chặt bằng bàn phím 4 chữ số.",
            AvailableDescription = "Bàn phím điện tử 4 chữ số bảo vệ mẫu xúc tác Azure-Gamma (B3). Hãy phối hợp với Operator để giải mã 4 ký hiệu.",
            SolvedDescription = "Tủ Mẫu Sinh Học đã mở khóa! Bên trong chứa Ống xúc tác Azure (B3).",
            PuzzleId = Puzzle1SymbolDecoder,
            InteractionKind = PuzzleInteractionKind.Keypad,
            InputPrompt = "Nhập mã 4 chữ số giải mã từ chuỗi ký hiệu (▲ ◆ ● ★):",
            InputFormatHint = "Ví dụ: 1234",
            CollectableItemId = ItemCatalystVial,
            CollectRequiresPuzzleSolved = true
        },
        new ServerObjectDefinition
        {
            Id = ObjSciReagentRack,
            OwnerRole = PlayerRole.Scientist,
            Name = "Giá Ống Dung Dịch Mẫu",
            ShortLabel = "Giá ống mẫu",
            X = 0.338, Y = 0.528, Width = 0.085, Height = 0.110,
            StartsUnlocked = true,
            LockedDescription = "Giá ống nghiệm đang khóa.",
            AvailableDescription = "Giá đựng 4 loại dung dịch giả tưởng phát quang với mã nhãn thí nghiệm riêng biệt.",
            ClueText =
                "=== DANH MỤC MÃ DUNG DỊCH PHÒNG THÍ NGHIỆM ===\n" +
                "• R1 = Đỏ Thẫm (Crimson-Alpha)\n" +
                "• G2 = Xanh Ngọc (Emerald-Beta)\n" +
                "• B3 = Xanh Lam (Azure-Gamma) [cần lắp ống từ Tủ Mẫu]\n" +
                "• Y4 = Vàng Hổ Phách (Amber-Delta)\n\n" +
                "Ghi chú: Hãy hỏi Operator thứ tự màu trong Tài liệu Công thức Ổn định."
        },
        new ServerObjectDefinition
        {
            Id = ObjSciChemistryBench,
            OwnerRole = PlayerRole.Scientist,
            Name = "Bàn Tổng Hợp Hóa Chất",
            ShortLabel = "Bàn hóa chất (P3)",
            X = 0.265, Y = 0.295, Width = 0.175, Height = 0.230,
            StartsUnlocked = false,
            LockedDescription = "Hệ thống tổng hợp đang khóa an toàn. Cần mở khóa Tủ Mẫu Sinh Học (Câu đố 1) trước.",
            AvailableDescription = "Thiết bị pha chế dung dịch ổn định giả tưởng (dùng để hiện sóng UV trên Dao động ký). Cần lắp Ống xúc tác Azure (B3) trước khi chọn thứ tự pha.",
            SolvedDescription = "Dung dịch ổn định đã được tổng hợp thành công! Sóng hiệu chuẩn đã xuất hiện trên Dao động ký.",
            PuzzleId = Puzzle3ChemicalFormula,
            InteractionKind = PuzzleInteractionKind.ChemicalMixer,
            InputPrompt = "Nhập chuỗi 3 mã dung dịch theo đúng thứ tự công thức của Operator:",
            InputFormatHint = "Định dạng: XX-XX-XX (chọn từ R1, G2, B3, Y4)",
            RequiredItemId = ItemCatalystVial
        },
        new ServerObjectDefinition
        {
            Id = ObjSciSignalScope,
            OwnerRole = PlayerRole.Scientist,
            Name = "Dao Động Ký Tín Hiệu",
            ShortLabel = "Dao động ký",
            X = 0.448, Y = 0.450, Width = 0.112, Height = 0.165,
            StartsUnlocked = false,
            LockedDescription = "Màn hình dao động ký bị nhiễu nặng. Cần dung dịch ổn định từ Bàn Tổng Hợp Hóa Chất (Câu đố 3) để hiệu chuẩn.",
            AvailableDescription = "Dao động ký đã hiển thị tín hiệu đèn hiệu cứu hộ rõ nét sau khi hiệu chuẩn quang phổ.",
            ClueText =
                "=== THÔNG SỐ TÍN HIỆU PHÁT SÓNG KHẨN CẤP ===\n" +
                "• Tần số cơ sở (Carrier Baseline):  104.0 MHz\n" +
                "• Độ lệch hài (Harmonic Offset):    +4.5 MHz\n" +
                "• Băng tần yêu cầu (Required Band): DELTA\n\n" +
                "Gửi kết quả tần số tổng (MHz) và tên băng tần cho Operator chỉnh Radio!"
        },
        new ServerObjectDefinition
        {
            Id = ObjSciLabMonitor,
            OwnerRole = PlayerRole.Scientist,
            Name = "Màn Hình Bàn Thí Nghiệm",
            ShortLabel = "Màn hình Lab",
            X = 0.602, Y = 0.448, Width = 0.145, Height = 0.200,
            StartsUnlocked = false,
            LockedDescription = "Màn hình mất điện hoàn toàn. Cần Operator khôi phục nguồn điện dự phòng (Câu đố 2).",
            AvailableDescription = "Nguồn điện đã trở lại! Màn hình hiển thị ghi chú mật khẩu nội bộ của Tiến sĩ Vance.",
            ClueText =
                "=== GHI CHÚ BẢO MẬT CỦA TIẾN SĨ VANCE ===\n" +
                "Cấu trúc mật khẩu Thiết bị An ninh Khu B:\n" +
                "    [TÊN_DỰ_ÁN]-[NĂM_THÀNH_LẬP]-[MÃ_THẺ]\n\n" +
                "• Phần 1 (Tên dự án):  HELIX\n" +
                "• Phần 2 (Năm thành lập): Xem tấm biển đồng treo trên tường phòng Operator.\n" +
                "• Phần 3 (Đuôi mã thẻ): X9\n\n" +
                "Hãy gửi thông tin này cho Operator nhập vào Thiết bị An ninh!"
        },
        new ServerObjectDefinition
        {
            Id = ObjSciHiddenSafe,
            OwnerRole = PlayerRole.Scientist,
            Name = "Két Bí Mật Tiến Sĩ Vance",
            ShortLabel = "Két bí mật (P6)",
            X = 0.665, Y = 0.200, Width = 0.120, Height = 0.220,
            StartsUnlocked = false,
            LockedDescription = "Chốt từ trường của két đang khóa. Cần Operator mở khóa Thiết bị An ninh (Câu đố 4).",
            AvailableDescription = "Két âm tường đã hé mở màn hình xác thực sự thật Thí nghiệm 09. Hãy kết hợp nhật ký tại đây với Hồ sơ Sự cố mà Operator giải mã.",
            ClueText =
                "=== NHẬT KÝ RIÊNG CỦA TIẾN SĨ VANCE (PHẦN BỊ THIẾU) ===\n" +
                "'Vụ phong tỏa không phải phá hoại. Lỗi dao động xảy ra chính xác vào lúc 03:14.\n" +
                "Hãy nhập mã xác nhận sự thật theo cấu trúc: [MÃ_ĐỐI_TƯỢNG]-[BUỒNG_THÍ_NGHIỆM]-[GIỜ_4_SỐ]'\n\n" +
                "• Thời điểm sự cố (4 chữ số): 0314\n" +
                "• Mã đối tượng & Buồng thí nghiệm: Đã bị ẩn sang Máy Hồ sơ Sự cố bên phòng Operator.",
            SolvedDescription = "Sự thật về Thí nghiệm 09 đã được phơi bày! Bạn đã nhận được Mô-đun Khóa Sinh Học Beta (mã SIGMA-48) trong kho đồ.",
            PuzzleId = Puzzle6SecretExperiment,
            InteractionKind = PuzzleInteractionKind.DocumentDecrypt,
            InputPrompt = "Nhập chuỗi xác thực sự thật Thí nghiệm 09 ([ĐỐI_TƯỢNG]-[BUỒNG]-[GIỜ]):",
            InputFormatHint = "Định dạng: XXXX-XXX-XXXX"
        },
        new ServerObjectDefinition
        {
            Id = ObjSciExitPanel,
            OwnerRole = PlayerRole.Scientist,
            Name = "Bảng Khóa Cửa Khí Khu A",
            ShortLabel = "Cửa thoát (P7)",
            X = 0.785, Y = 0.445, Width = 0.195, Height = 0.390,
            StartsUnlocked = false,
            LockedDescription = "Cửa thoát hiểm đang khóa kép. Cần hoàn thành cả Tín hiệu Radio (Câu đố 5) và Bí mật Thí nghiệm (Câu đố 6).",
            AvailableDescription = "Cả hai mảnh khóa ghi đè đã sẵn sàng! Để mở khóa chốt A, Scientist phải nhập MÃ ALPHA thu được từ kho đồ của Operator, đồng thời Operator phải nhập MÃ BETA từ kho đồ của Scientist.",
            SolvedDescription = "Chốt khóa khí Khu A đã được kích hoạt thành công!",
            PuzzleId = Puzzle7FinalEscape,
            InteractionKind = PuzzleInteractionKind.DualOverride,
            InputPrompt = "Nhập Mã Ghi Đè ALPHA (lấy từ Chip Alpha của Operator):",
            InputFormatHint = "Định dạng: XXXXX-00"
        },

        // ==================== SECTOR B – OPERATOR ROOM ====================
        new ServerObjectDefinition
        {
            Id = ObjOpFuseDrawer,
            OwnerRole = PlayerRole.Operator,
            Name = "Hộp Dụng Cụ Khẩn Cấp",
            ShortLabel = "Hộp dụng cụ",
            X = 0.048, Y = 0.725, Width = 0.168, Height = 0.245,
            StartsUnlocked = true,
            LockedDescription = "Hộp dụng cụ bị kẹt.",
            AvailableDescription = "Hộp đồ nghề bằng thép nằm dưới tủ điện. Bên trong có một Cầu chì gốm 30A dự phòng còn nguyên vẹn.",
            SolvedDescription = "Hộp dụng cụ đã trống (bạn đã lấy Cầu chì gốm 30A).",
            CollectableItemId = ItemSpareFuse,
            CollectRequiresPuzzleSolved = false
        },
        new ServerObjectDefinition
        {
            Id = ObjOpBreakerPanel,
            OwnerRole = PlayerRole.Operator,
            Name = "Tủ Cầu Dao Điện",
            ShortLabel = "Tủ điện (P2)",
            X = 0.042, Y = 0.285, Width = 0.125, Height = 0.345,
            StartsUnlocked = true,
            LockedDescription = "Tủ điện bị khóa.",
            AvailableDescription = "Tủ điện phụ trách nguồn cho Thiết bị An ninh và phòng thí nghiệm. Gồm 1 khe cầu chì 30A và 4 công tắc A, B, C, D. Hãy hỏi Scientist sơ đồ đóng ngắt.",
            SolvedDescription = "Nguồn điện dự phòng đã được khôi phục ổn định! Thiết bị An ninh đã hoạt động.",
            PuzzleId = Puzzle2PowerRestoration,
            InteractionKind = PuzzleInteractionKind.BreakerSwitches,
            InputPrompt = "Thiết lập trạng thái 4 cầu dao A-B-C-D theo Sơ đồ Điện của Scientist:",
            InputFormatHint = "Bật/Tắt các công tắc A, B, C, D (hoặc nhập dạng 1011 / ON-OFF-ON-ON)",
            RequiredItemId = ItemSpareFuse
        },
        new ServerObjectDefinition
        {
            Id = ObjOpVaultPlaque,
            OwnerRole = PlayerRole.Operator,
            Name = "Biển Đồng Khu B",
            ShortLabel = "Biển đồng",
            X = 0.412, Y = 0.268, Width = 0.178, Height = 0.152,
            StartsUnlocked = true,
            LockedDescription = "Không thể đọc biển đồng.",
            AvailableDescription = "Tấm biển đồng cổ khắc thông tin thành lập khu phòng thí nghiệm ngầm, treo ngay phía trên cụm màn hình trung tâm.",
            ClueText =
                "=== BIỂN ĐỒNG LỊCH SỬ CƠ SỞ ===\n" +
                "UNDERGROUND RESEARCH FACILITY — SECTOR B\n" +
                "ESTABLISHED:  1984\n" +
                "AUTHORIZED SECURITY PERSONNEL ONLY"
        },
        new ServerObjectDefinition
        {
            Id = ObjOpDecodingLedger,
            OwnerRole = PlayerRole.Operator,
            Name = "Bảng Quy Đổi Ký Hiệu",
            ShortLabel = "Bảng giải mã",
            X = 0.425, Y = 0.630, Width = 0.095, Height = 0.115,
            StartsUnlocked = true,
            LockedDescription = "Bảng giải mã không đọc được.",
            AvailableDescription = "Tờ bảng ép nhựa đặt cạnh bàn phím chính, liệt kê quy ước chuyển đổi ký hiệu phòng thí nghiệm sang chữ số.",
            ClueText =
                "=== BẢNG QUY ĐỔI KÝ HIỆU → CHỮ SỐ ===\n" +
                "• ● (Hình tròn)  = 7\n" +
                "• ■ (Hình vuông) = 2\n" +
                "• ▲ (Tam giác)   = 4\n" +
                "• ★ (Ngôi sao)   = 9\n" +
                "• ◆ (Hình thoi)  = 1\n" +
                "• ✚ (Chữ thập)   = 6\n\n" +
                "Hãy hỏi Scientist thứ tự 4 ký hiệu trên Tủ Mẫu Sinh Học để dịch ra mã 4 số!"
        },
        new ServerObjectDefinition
        {
            Id = ObjOpFormulaManual,
            OwnerRole = PlayerRole.Operator,
            Name = "Tài Liệu Công Thức Ổn Định",
            ShortLabel = "Công thức",
            X = 0.218, Y = 0.620, Width = 0.110, Height = 0.090,
            StartsUnlocked = false,
            LockedDescription = "Tài liệu đồng bộ chưa kích hoạt. Cần Scientist mở khóa Tủ Mẫu Sinh Học (Câu đố 1) trước.",
            AvailableDescription = "Dữ liệu đo từ xa từ Khu A vừa mở khóa tài liệu hướng dẫn pha chế dung dịch ổn định giả tưởng.",
            ClueText =
                "=== HƯỚNG DẪN PHA CHẾ DUNG DỊCH ỔN ĐỊNH ===\n" +
                "• Bước 1: Cho dung dịch nền màu Xanh Lam (Azure) vào trước.\n" +
                "• Bước 2: Thêm chất trung hòa màu Đỏ Thẫm (Crimson) thứ hai.\n" +
                "• Bước 3: Kết thúc bằng chất kết dính màu Vàng Hổ Phách (Amber).\n" +
                "CẢNH BÁO: Tuyệt đối KHÔNG dùng màu Xanh Ngọc (Emerald)!\n\n" +
                "Báo thứ tự màu (Xanh Lam → Đỏ Thẫm → Vàng Hổ Phách) để Scientist quy đổi sang mã ống XX-XX-XX."
        },
        new ServerObjectDefinition
        {
            Id = ObjOpSecurityTerminal,
            OwnerRole = PlayerRole.Operator,
            Name = "Thiết Bị An Ninh Chính",
            ShortLabel = "An ninh (P4)",
            X = 0.242, Y = 0.435, Width = 0.285, Height = 0.195,
            StartsUnlocked = false,
            LockedDescription = "Cụm màn hình trung tâm đang tắt nguồn. Hãy khôi phục điện ở Tủ Cầu Dao (Câu đố 2).",
            AvailableDescription = "Hệ điều hành An ninh yêu cầu Mật khẩu Chủ 3 phần của Tiến sĩ Vance để mở khóa Ngăn kéo Hồ sơ Mật và Két Bí Mật Khu A.",
            SolvedDescription = "Đăng nhập An ninh thành công! Ngăn kéo Hồ sơ Mật và Két Bí Mật ở phòng Scientist đã được mở khóa.",
            PuzzleId = Puzzle4SecurityPassword,
            InteractionKind = PuzzleInteractionKind.TextPassword,
            InputPrompt = "Nhập Mật khẩu Chủ 3 phần (kết hợp ghi chú của Scientist và Biển Đồng Khu B):",
            InputFormatHint = "Định dạng: PHẦN1-PHẦN2-PHẦN3"
        },
        new ServerObjectDefinition
        {
            Id = ObjOpRadioConsole,
            OwnerRole = PlayerRole.Operator,
            Name = "Máy Thu Phát Radio Khẩn Cấp",
            ShortLabel = "Radio (P5)",
            X = 0.542, Y = 0.540, Width = 0.120, Height = 0.130,
            StartsUnlocked = false,
            LockedDescription = "Tín hiệu Radio đang bị nhiễu trắng. Cần Scientist hoàn thành Dung dịch Ổn định (Câu đố 3) để hiệu chuẩn quang phổ.",
            AvailableDescription = "Bộ thu phát sóng đã sẵn sàng dò tần số cứu hộ. Hãy hỏi Scientist thông số tần số (MHz) và băng tần trên Dao động ký.",
            SolvedDescription = "Đã khóa sóng cứu hộ! Bạn đã nhận được Chip Ghi Đè Alpha (mã OMEGA-72) trong kho đồ.",
            PuzzleId = Puzzle5FrequencySignal,
            InteractionKind = PuzzleInteractionKind.RadioFrequency,
            InputPrompt = "Chỉnh đúng Tần số (MHz) và Băng tần theo Dao động ký của Scientist:",
            InputFormatHint = "Định dạng: 000.0-BAND (ví dụ: 105.0-ALPHA)"
        },
        new ServerObjectDefinition
        {
            Id = ObjOpClassifiedDrawer,
            OwnerRole = PlayerRole.Operator,
            Name = "Ngăn Kéo Hồ Sơ Mật",
            ShortLabel = "Ngăn hồ sơ",
            X = 0.665, Y = 0.615, Width = 0.132, Height = 0.235,
            StartsUnlocked = false,
            LockedDescription = "Ngăn kéo thép đang bị khóa điện từ. Cần vượt qua Thiết bị An ninh Chính (Câu đố 4).",
            AvailableDescription = "Ngăn kéo hồ sơ mật đã mở! Bên trong có Thẻ giải mã Sự cố #09 dùng cho Máy Lưu Trữ Hồ Sơ ngay phía trên.",
            SolvedDescription = "Ngăn kéo đã trống (bạn đã lấy Thẻ giải mã Sự cố #09).",
            CollectableItemId = ItemIncidentKeycard,
            CollectRequiresPuzzleSolved = false
        },
        new ServerObjectDefinition
        {
            Id = ObjOpIncidentArchive,
            OwnerRole = PlayerRole.Operator,
            Name = "Máy Lưu Trữ Hồ Sơ Sự Cố",
            ShortLabel = "Hồ sơ sự cố",
            X = 0.672, Y = 0.445, Width = 0.115, Height = 0.165,
            StartsUnlocked = false,
            LockedDescription = "Máy lưu trữ bị phong tỏa. Cần mở khóa Thiết bị An ninh Chính (Câu đố 4).",
            AvailableDescription = "Màn hình báo 'DỮ LIỆU MÃ HÓA CẤP 4'. Hãy lấy Thẻ giải mã Sự cố #09 từ Ngăn kéo bên dưới và sử dụng lên máy này.",
            ClueTextAfterItemUsed =
                "=== BÁO CÁO SỰ CỐ MẬT #09 (ĐÃ GIẢI MÃ) ===\n" +
                "• Đối tượng nghiên cứu (Subject Codename): NOVA\n" +
                "• Buồng xảy ra cộng hưởng (Chamber ID):    C09\n" +
                "• Thời điểm sự cố: [ĐÃ CHUYỂN SANG KÉT BÍ MẬT CỦA TIẾN SĨ VANCE – KHU A]\n\n" +
                "Hãy gửi mã Đối tượng (NOVA) và Buồng (C09) cho Scientist để mở khóa Két Bí Mật!",
            RequiredItemId = ItemIncidentKeycard
        },
        new ServerObjectDefinition
        {
            Id = ObjOpExitPanel,
            OwnerRole = PlayerRole.Operator,
            Name = "Bảng Điều Khiển Thoát Hiểm",
            ShortLabel = "Cửa thoát (P7)",
            X = 0.815, Y = 0.330, Width = 0.172, Height = 0.520,
            StartsUnlocked = false,
            LockedDescription = "Hệ thống mở cửa thoát hiểm đang khóa kép. Cần thu đủ cả Mảnh Alpha (Câu đố 5) và Mảnh Beta (Câu đố 6).",
            AvailableDescription = "Cả hai mảnh khóa đã sẵn sàng! Operator phải nhập MÃ BETA thu được từ kho đồ của Scientist để kích hoạt chốt B, đồng thời Scientist phải nhập MÃ ALPHA của Operator.",
            SolvedDescription = "Chốt thoát hiểm Khu B đã được kích hoạt thành công!",
            PuzzleId = Puzzle7FinalEscape,
            InteractionKind = PuzzleInteractionKind.DualOverride,
            InputPrompt = "Nhập Mã Ghi Đè BETA (lấy từ Mô-đun Beta của Scientist):",
            InputFormatHint = "Định dạng: XXXXX-00"
        }
    ];

    public static readonly IReadOnlyList<ServerPuzzleDefinition> Puzzles =
    [
        new ServerPuzzleDefinition
        {
            Id = Puzzle1SymbolDecoder,
            OrderIndex = 1,
            Title = "1. Giải Mã Ký Hiệu",
            SolverRole = PlayerRole.Scientist,
            Prerequisites = [],
            Hints =
            [
                "Scientist hãy kiểm tra Bảng Ký Hiệu ở cánh trái Tủ Mẫu, còn Operator hãy tìm Bảng Quy Đổi Ký Hiệu đặt trên bàn điều khiển.",
                "Đọc đúng thứ tự 4 ký hiệu từ trái sang phải (▲, ◆, ●, ★) cho Operator tra ra 4 chữ số tương ứng.",
                "Theo bảng quy đổi: ▲ = 4, ◆ = 1, ● = 7, ★ = 9. Scientist hãy nhập 4179 vào Tủ Mẫu Sinh Học."
            ],
            SolvedNarrative = "Tủ Mẫu Sinh Học đã mở! Scientist có thể lấy Ống xúc tác Azure (B3) và Bàn Hóa Chất cùng Tài liệu Công thức bên Operator đã mở khóa."
        },
        new ServerPuzzleDefinition
        {
            Id = Puzzle2PowerRestoration,
            OrderIndex = 2,
            Title = "2. Khôi Phục Nguồn Điện",
            SolverRole = PlayerRole.Operator,
            Prerequisites = [],
            RequiredInstalledObjectId = ObjOpBreakerPanel,
            Hints =
            [
                "Operator cần lấy Cầu chì gốm 30A trong Hộp Dụng Cụ và lắp vào Tủ Cầu Dao trước; đồng thời hỏi Scientist đọc Sơ đồ Điện trên tường.",
                "Sau khi lắp cầu chì 30A vào Tủ Cầu Dao, đối chiếu 4 quy tắc A, B, C, D từ Sơ đồ Điện Dự Phòng của Scientist.",
                "Thiết lập cầu dao A=ON, B=OFF, C=ON, D=ON (mã 1011) trên Tủ Cầu Dao Điện của Operator."
            ],
            SolvedNarrative = "Nguồn điện dự phòng đã phục hồi! Thiết bị An ninh của Operator và Màn hình bàn thí nghiệm của Scientist đều đã sáng đèn."
        },
        new ServerPuzzleDefinition
        {
            Id = Puzzle3ChemicalFormula,
            OrderIndex = 3,
            Title = "3. Công Thức Dung Dịch",
            SolverRole = PlayerRole.Scientist,
            Prerequisites = [Puzzle1SymbolDecoder],
            RequiredInstalledObjectId = ObjSciChemistryBench,
            Hints =
            [
                "Scientist cần lấy Ống xúc tác Azure (B3) từ Tủ Mẫu đã mở và lắp vào Bàn Tổng Hợp Hóa Chất, sau đó hỏi Operator đọc Tài liệu Công thức Ổn định.",
                "Quy đổi thứ tự màu từ Operator (Xanh Lam → Đỏ Thẫm → Vàng Hổ Phách) sang mã ống 2 ký tự trên Giá Ống Dung Dịch (R1, G2, B3, Y4).",
                "Azure = B3, Crimson = R1, Amber = Y4. Scientist hãy gửi công thức B3-R1-Y4 tại Bàn Tổng Hợp Hóa Chất."
            ],
            SolvedNarrative = "Dung dịch ổn định hoàn tất! Dao động ký bên Scientist đã hiển thị sóng cứu hộ và Máy Radio bên Operator đã sẵn sàng dò tần số."
        },
        new ServerPuzzleDefinition
        {
            Id = Puzzle4SecurityPassword,
            OrderIndex = 4,
            Title = "4. Mật Khẩu An Ninh",
            SolverRole = PlayerRole.Operator,
            Prerequisites = [Puzzle2PowerRestoration],
            Hints =
            [
                "Scientist hãy đọc Màn Hình Bàn Thí Nghiệm vừa có điện, còn Operator hãy quan sát Biển Đồng treo trên tường phòng điều khiển.",
                "Ghép 3 phần mật khẩu theo cấu trúc [TÊN_DỰ_ÁN]-[NĂM_THÀNH_LẬP]-[MÃ_THẺ]: Scientist giữ Phần 1 và Phần 3, Operator giữ năm trên Biển Đồng.",
                "Mật khẩu đầy đủ là HELIX-1984-X9. Operator hãy nhập vào Thiết Bị An Ninh Chính."
            ],
            SolvedNarrative = "Thiết bị An ninh đã mở khóa! Ngăn kéo Hồ sơ Mật, Máy Lưu Trữ bên Operator và Két Bí Mật bên Scientist đã được kích hoạt."
        },
        new ServerPuzzleDefinition
        {
            Id = Puzzle5FrequencySignal,
            OrderIndex = 5,
            Title = "5. Tín Hiệu Tần Số",
            SolverRole = PlayerRole.Operator,
            Prerequisites = [Puzzle3ChemicalFormula],
            Hints =
            [
                "Scientist hãy xem thông số tần số trên Dao Động Ký vừa hiệu chuẩn và truyền sang cho Operator chỉnh Máy Radio Khẩn Cấp.",
                "Cộng Tần số cơ sở (104.0 MHz) với Độ lệch hài (+4.5 MHz) và giữ nguyên tên băng tần DELTA.",
                "Tần số chính xác là 108.5 MHz băng tần DELTA. Operator hãy gửi 108.5-DELTA tại Máy Radio Khẩn Cấp."
            ],
            SolvedNarrative = "Radio đã khóa tín hiệu cứu hộ! Operator nhận được Chip Ghi Đè Alpha (Mảnh thoát hiểm 1) trong kho đồ."
        },
        new ServerPuzzleDefinition
        {
            Id = Puzzle6SecretExperiment,
            OrderIndex = 6,
            Title = "6. Thí Nghiệm Bí Mật",
            SolverRole = PlayerRole.Scientist,
            Prerequisites = [Puzzle4SecurityPassword],
            RequiredInstalledObjectId = ObjOpIncidentArchive,
            Hints =
            [
                "Operator cần lấy Thẻ giải mã Sự cố #09 trong Ngăn Kéo Hồ Sơ Mật và dùng lên Máy Lưu Trữ Hồ Sơ Sự Cố; Scientist đọc Nhật ký trong Két Bí Mật.",
                "Ghép [MÃ_ĐỐI_TƯỢNG]-[BUỒNG_THÍ_NGHIỆM] (từ báo cáo Operator giải mã) với [GIỜ_4_SỐ] (từ nhật ký Scientist).",
                "Đối tượng là NOVA, Buồng là C09, Thời điểm là 0314. Scientist hãy gửi NOVA-C09-0314 tại Két Bí Mật Tiến sĩ Vance."
            ],
            SolvedNarrative = "Bí mật Thí nghiệm 09 đã được làm sáng tỏ! Scientist nhận được Mô-đun Khóa Sinh Học Beta (Mảnh thoát hiểm 2) trong kho đồ."
        },
        new ServerPuzzleDefinition
        {
            Id = Puzzle7FinalEscape,
            OrderIndex = 7,
            Title = "7. Thoát Hiểm Kép",
            SolverRole = PlayerRole.None, // Requires BOTH players
            Prerequisites = [Puzzle5FrequencySignal, Puzzle6SecretExperiment],
            Hints =
            [
                "Cả hai người chơi hãy kiểm tra vật phẩm mảnh khóa trong kho đồ của mình rồi trao đổi mã ghi đè cho đối phương qua chat.",
                "Scientist cần nhập Mã ALPHA (từ kho đồ của Operator) vào Bảng Khóa Cửa Khí Khu A; Operator cần nhập Mã BETA (từ kho đồ của Scientist) vào Bảng Thoát Hiểm Khu B.",
                "Scientist nhập OMEGA-72 tại Cửa Khu A; Operator nhập SIGMA-48 tại Cửa Khu B để mở khóa kép và chiến thắng!"
            ],
            SolvedNarrative = "CẢ HAI CHỐT KHÓA KÉP ĐÃ MỞ! Cửa thoát hiểm khẩn cấp mở toang — Hai bạn đã thoát khỏi The Forgotten Lab thành công!"
        }
    ];

    public static readonly IReadOnlyDictionary<string, ServerObjectDefinition> ObjectsById =
        Objects.ToDictionary(o => o.Id, StringComparer.OrdinalIgnoreCase);

    public static readonly IReadOnlyDictionary<string, ServerPuzzleDefinition> PuzzlesById =
        Puzzles.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Server-only authoritative answer verification.
    /// Normalizes harmless casing/spacing variations while enforcing exact puzzle answers.
    /// </summary>
    public static bool ValidateAnswer(string puzzleId, PlayerRole submitterRole, string rawAnswer)
    {
        string normalized = rawAnswer.Trim().ToUpperInvariant();
        string compact = normalized.Replace(" ", string.Empty);

        return puzzleId switch
        {
            Puzzle1SymbolDecoder => submitterRole == PlayerRole.Scientist &&
                compact.Replace("-", string.Empty) == "4179",

            Puzzle2PowerRestoration => submitterRole == PlayerRole.Operator &&
                (compact == "1011" ||
                 compact == "ON-OFF-ON-ON" ||
                 compact == "ONOFFONON"),

            Puzzle3ChemicalFormula => submitterRole == PlayerRole.Scientist &&
                (compact == "B3-R1-Y4" || compact == "B3R1Y4"),

            Puzzle4SecurityPassword => submitterRole == PlayerRole.Operator &&
                compact == "HELIX-1984-X9",

            Puzzle5FrequencySignal => submitterRole == PlayerRole.Operator &&
                (compact == "108.5-DELTA" ||
                 compact == "108.5MHZ-DELTA" ||
                 compact == "108.5DELTA"),

            Puzzle6SecretExperiment => submitterRole == PlayerRole.Scientist &&
                (compact == "NOVA-C09-0314" ||
                 compact == "NOVA-C-09-0314" ||
                 compact == "NOVA-C09-03:14"),

            Puzzle7FinalEscape => submitterRole switch
            {
                PlayerRole.Scientist => compact == "OMEGA-72" || compact == "OMEGA72",
                PlayerRole.Operator => compact == "SIGMA-48" || compact == "SIGMA48",
                _ => false
            },

            _ => false
        };
    }
}
