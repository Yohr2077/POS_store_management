namespace Backend.DemoSeed;

/// <summary>Demand group used when generating sales (docs/demo/DEMO_DATA.md, section 7).</summary>
public enum DemandGroup
{
    /// <summary>Discontinued: never sold or purchased.</summary>
    None,
    /// <summary>Best seller: 1-6 units per line.</summary>
    A,
    /// <summary>Regular: 1-4 units per line.</summary>
    B,
    /// <summary>Slow: 1-2 units per line.</summary>
    C,
    /// <summary>Sold by weight: 0.5-5 kg per line, step 0.5.</summary>
    K
}

public enum PurchaseOutcome
{
    /// <summary>Receiving created and confirmed: purchase RECEIVED.</summary>
    Received,
    /// <summary>Receiving draft created by WAREHOUSE_STAFF and left unconfirmed.</summary>
    DraftReceiving,
    /// <summary>Purchase left as DRAFT without a receiving.</summary>
    Draft,
    /// <summary>Purchase cancelled by MANAGER before any receiving.</summary>
    Cancelled
}

public sealed record DemoAccount(string Email, string RoleCode, string FullName, string PhoneNumber);

public sealed record DemoCategory(int No, string Name, string Description, bool RequiresExpiryDate);

public sealed record DemoSupplier(
    int No,
    string Name,
    string ContactName,
    string PhoneNumber,
    string Email,
    string Address,
    bool IsActive);

public sealed record DemoProduct(
    int No,
    int CategoryNo,
    string Sku,
    string Barcode,
    string Name,
    string? Description,
    string UnitName,
    decimal SellingPrice,
    decimal UnitCost,
    DemandGroup Group)
{
    public bool IsActive => Group != DemandGroup.None;
}

/// <param name="ReceivedQuantity">Null means the full ordered quantity is received.</param>
public sealed record DemoPurchaseLine(int ProductNo, decimal OrderedQuantity, decimal? ReceivedQuantity = null);

/// <summary>
/// A purchase order of the demo timeline. Times are store-local (Asia/Ho_Chi_Minh) on day D + offset.
/// For <see cref="PurchaseOutcome.Received"/> the event time is the confirmation time and the receiving
/// draft is created 20 minutes earlier; for <see cref="PurchaseOutcome.DraftReceiving"/> it is the draft
/// time; for <see cref="PurchaseOutcome.Cancelled"/> it is the cancellation time.
/// </summary>
public sealed record DemoPurchase(
    int No,
    int SupplierNo,
    int CreatedDay,
    int CreatedHour,
    int CreatedMinute,
    PurchaseOutcome Outcome,
    int EventDay,
    int EventHour,
    int EventMinute,
    IReadOnlyList<DemoPurchaseLine> Lines);

/// <summary>Fixed demo data of docs/demo/DEMO_DATA.md (sections 4-9).</summary>
public static class DemoCatalog
{
    /// <summary>Public password of every demo account. Demo databases only.</summary>
    public const string DemoPassword = "BaoMart-Demo-2026!";

    /// <summary>Seed of the pseudo-random generator: the same day D always produces the same data.</summary>
    public const int RandomSeed = 20261202;

    /// <summary>Number of sales orders in the period D-30 .. D-1.</summary>
    public const int SalesOrderCount = 120;

    public const int SalesFirstDay = -30;
    public const int SalesLastDay = -1;

    public const string AdminEmail = "admin@demo.baomart.local";
    public const string ManagerEmail = "manager@demo.baomart.local";
    public const string Cashier1Email = "cashier1@demo.baomart.local";
    public const string Cashier2Email = "cashier2@demo.baomart.local";
    public const string WarehouseEmail = "warehouse@demo.baomart.local";

    public static readonly IReadOnlyList<DemoAccount> Accounts =
    [
        new(AdminEmail, "ADMIN", "Nguyễn Quản Trị", "0900000001"),
        new(ManagerEmail, "MANAGER", "Trần Thị Quản Lý", "0900000002"),
        new(Cashier1Email, "CASHIER", "Lê Văn Thu", "0900000003"),
        new(Cashier2Email, "CASHIER", "Phạm Thị Ngân", "0900000004"),
        new(WarehouseEmail, "WAREHOUSE_STAFF", "Võ Văn Kho", "0900000005")
    ];

    /// <summary>Employee without an account, for the ADMIN "create account" demo.</summary>
    public static readonly (string FullName, string PhoneNumber) EmployeeWithoutAccount =
        ("Đặng Minh Mới", "0900000006");

    public static readonly IReadOnlyList<DemoCategory> Categories =
    [
        new(1, "Đồ uống", "Nước suối, trà, nước ngọt, cà phê đóng chai/lon.", true),
        new(2, "Sữa và chế phẩm từ sữa", "Sữa tươi, sữa chua, sữa đặc, phô mai.", true),
        new(3, "Bánh kẹo và snack", "Bánh quy, snack, kẹo, bánh mì đóng gói.", true),
        new(4, "Gia vị và đồ khô", "Gạo, nước mắm, dầu ăn, mì gói, đường.", true),
        new(5, "Hóa mỹ phẩm", "Chăm sóc cá nhân và vệ sinh nhà cửa. Hạn sử dụng không bắt buộc.", false),
        new(6, "Đồ gia dụng", "Vật dụng gia đình. Hạn sử dụng không bắt buộc.", false)
    ];

    public static readonly IReadOnlyList<DemoSupplier> Suppliers =
    [
        new(1, "Công ty TNHH Đồ uống Phương Nam", "Nguyễn Văn Hải", "028 3812 4501", "donhang@phuongnam-douong.example", "12 Nguyễn Văn Linh, Quận 7, TP. Hồ Chí Minh", true),
        new(2, "Công ty CP Sữa Đồng Xanh", "Trần Thị Mai", "028 3765 2290", "banhang@dongxanh-sua.example", "45 Võ Văn Kiệt, Quận 6, TP. Hồ Chí Minh", true),
        new(3, "Công ty TNHH Thực phẩm Hương Việt", "Lê Quốc Bảo", "028 3954 7713", "kinhdoanh@huongviet-food.example", "88 Trường Chinh, Tân Bình, TP. Hồ Chí Minh", true),
        new(4, "Công ty TNHH Hóa mỹ phẩm Ánh Dương", "Phạm Ngọc Lan", "028 3620 1188", "lienhe@anhduong-hmp.example", "21 Kinh Dương Vương, Bình Tân, TP. Hồ Chí Minh", true),
        new(5, "Công ty TNHH Gia dụng Minh Phát", "Võ Minh Tuấn", "028 3710 5546", "info@minhphat-giadung.example", "7 Lũy Bán Bích, Tân Phú, TP. Hồ Chí Minh", false)
    ];

    public static readonly IReadOnlyList<DemoProduct> Products =
    [
        new(1, 1, "DEMO-DU-001", "2008600000015", "Nước suối đóng chai 500ml", null, "chai", 5000m, 3500m, DemandGroup.A),
        new(2, 1, "DEMO-DU-002", "2008600000022", "Nước suối đóng chai 1,5L", null, "chai", 10000m, 7000m, DemandGroup.B),
        new(3, 1, "DEMO-DU-003", "2008600000039", "Trà xanh đóng chai 455ml", null, "chai", 10000m, 7500m, DemandGroup.B),
        new(4, 1, "DEMO-DU-004", "2008600000046", "Nước ngọt có ga lon 330ml", null, "lon", 10000m, 7600m, DemandGroup.A),
        new(5, 1, "DEMO-DU-005", "2008600000053", "Cà phê sữa đóng lon 180ml", null, "lon", 14000m, 10500m, DemandGroup.B),
        new(6, 2, "DEMO-SU-001", "2008600000060", "Sữa tươi tiệt trùng có đường 180ml", null, "hộp", 8000m, 6200m, DemandGroup.A),
        new(7, 2, "DEMO-SU-002", "2008600000077", "Sữa tươi tiệt trùng không đường 1L", null, "hộp", 36000m, 28500m, DemandGroup.B),
        new(8, 2, "DEMO-SU-003", "2008600000084", "Sữa chua ăn có đường 100g", null, "hộp", 7000m, 5200m, DemandGroup.A),
        new(9, 2, "DEMO-SU-004", "2008600000091", "Sữa đặc có đường 380g", null, "lon", 26000m, 20500m, DemandGroup.B),
        new(10, 2, "DEMO-SU-005", "2008600000107", "Phô mai miếng 120g (8 miếng)", null, "hộp", 38000m, 30000m, DemandGroup.C),
        new(11, 3, "DEMO-BK-001", "2008600000114", "Bánh quy bơ hộp 300g", null, "hộp", 55000m, 42000m, DemandGroup.C),
        new(12, 3, "DEMO-BK-002", "2008600000121", "Snack khoai tây vị tự nhiên 52g", null, "gói", 12000m, 8800m, DemandGroup.B),
        new(13, 3, "DEMO-BK-003", "2008600000138", "Kẹo dẻo trái cây 70g", null, "gói", 15000m, 11000m, DemandGroup.B),
        new(14, 3, "DEMO-BK-004", "2008600000145", "Bánh mì sandwich 280g", "Hạn sử dụng ngắn.", "túi", 22000m, 16500m, DemandGroup.C),
        new(15, 3, "DEMO-BK-005", "2008600000152", "Sô-cô-la sữa thanh 40g", "Ngừng kinh doanh (dữ liệu mẫu sản phẩm ngừng hoạt động).", "thanh", 18000m, 13500m, DemandGroup.None),
        new(16, 4, "DEMO-GV-001", "2008600000169", "Gạo thơm ST25 (bán theo kg)", "Bán theo cân, số lượng có phần thập phân.", "kg", 32000m, 25000m, DemandGroup.K),
        new(17, 4, "DEMO-GV-002", "2008600000176", "Nước mắm cá cơm 500ml", null, "chai", 42000m, 33000m, DemandGroup.C),
        new(18, 4, "DEMO-GV-003", "2008600000183", "Dầu ăn đậu nành 1L", null, "chai", 58000m, 47000m, DemandGroup.C),
        new(19, 4, "DEMO-GV-004", "2008600000190", "Mì gói tôm chua cay 75g", null, "gói", 4500m, 3300m, DemandGroup.A),
        new(20, 4, "DEMO-GV-005", "2008600000206", "Đường cát trắng 1kg", null, "gói", 25000m, 19500m, DemandGroup.C),
        new(21, 5, "DEMO-HM-001", "2008600000213", "Kem đánh răng 180g", null, "tuýp", 35000m, 26500m, DemandGroup.B),
        new(22, 5, "DEMO-HM-002", "2008600000220", "Dầu gội 650ml", null, "chai", 115000m, 89000m, DemandGroup.C),
        new(23, 5, "DEMO-HM-003", "2008600000237", "Nước rửa chén 750g", null, "chai", 32000m, 24000m, DemandGroup.C),
        new(24, 5, "DEMO-HM-004", "2008600000244", "Bột giặt 3kg", null, "túi", 165000m, 129000m, DemandGroup.C),
        new(25, 5, "DEMO-HM-005", "2008600000251", "Giấy vệ sinh 10 cuộn", null, "lốc", 75000m, 58000m, DemandGroup.C),
        new(26, 6, "DEMO-GD-001", "2008600000268", "Túi đựng rác 3 cuộn", null, "gói", 25000m, 18000m, DemandGroup.C),
        new(27, 6, "DEMO-GD-002", "2008600000275", "Khăn giấy rút 180 tờ", null, "gói", 18000m, 13000m, DemandGroup.B),
        new(28, 6, "DEMO-GD-003", "2008600000282", "Pin AA (vỉ 4 viên)", null, "vỉ", 32000m, 23500m, DemandGroup.C),
        new(29, 6, "DEMO-GD-004", "2008600000299", "Hộp nhựa đựng thực phẩm 1L", null, "cái", 45000m, 32000m, DemandGroup.C),
        new(30, 6, "DEMO-GD-005", "2008600000305", "Bóng đèn LED 9W", "Ngừng kinh doanh (dữ liệu mẫu sản phẩm ngừng hoạt động).", "cái", 39000m, 28000m, DemandGroup.None)
    ];

    public static readonly IReadOnlyList<DemoPurchase> Purchases =
    [
        new(1, 1, -35, 9, 0, PurchaseOutcome.Received, -34, 8, 0,
            [new(1, 96), new(2, 48), new(3, 48), new(4, 48), new(5, 48)]),
        new(2, 2, -35, 9, 30, PurchaseOutcome.Received, -34, 8, 30,
            [new(6, 96), new(7, 24), new(8, 80), new(9, 24), new(10, 20)]),
        new(3, 3, -34, 10, 0, PurchaseOutcome.Received, -33, 8, 0,
            [new(11, 24), new(12, 60), new(13, 40), new(14, 30), new(16, 100), new(17, 30), new(18, 30), new(19, 120), new(20, 40)]),
        new(4, 4, -34, 14, 0, PurchaseOutcome.Received, -33, 9, 0,
            [new(21, 36), new(22, 20), new(23, 36), new(24, 15), new(25, 30), new(26, 40), new(27, 60), new(28, 30), new(29, 20)]),
        new(5, 2, -20, 9, 0, PurchaseOutcome.Received, -20, 15, 0,
            [new(6, 48), new(7, 24), new(8, 60)]),
        new(6, 3, -19, 9, 0, PurchaseOutcome.Received, -19, 15, 0,
            [new(12, 60), new(14, 40), new(16, 100), new(19, 120, 80)]),
        new(7, 1, -12, 10, 0, PurchaseOutcome.Received, -12, 15, 0,
            [new(1, 96), new(3, 48), new(4, 48)]),
        new(8, 4, -4, 15, 0, PurchaseOutcome.DraftReceiving, -4, 16, 0,
            [new(23, 24), new(25, 30)]),
        new(9, 2, -1, 10, 0, PurchaseOutcome.Draft, -1, 10, 0,
            [new(9, 24), new(10, 20)]),
        new(10, 5, -37, 10, 0, PurchaseOutcome.Cancelled, -36, 9, 0,
            [new(26, 50), new(29, 30)])
    ];

    /// <summary>Lots with a fixed expiry (day offset from D) that carry a demo situation (section 9).</summary>
    public static readonly IReadOnlyDictionary<(int PurchaseNo, int ProductNo), int> FixedExpiryOffsets =
        new Dictionary<(int, int), int>
        {
            [(2, 6)] = -5,   // fresh milk: expired, still in stock
            [(5, 8)] = 6,    // yogurt: expires soon
            [(6, 14)] = 3,   // sandwich bread: expires soon
            [(2, 9)] = 120,  // condensed milk: sold out
            [(6, 19)] = 150  // instant noodles: short receipt
        };

    /// <summary>A lot must keep at least <c>Minimum</c> units on hand through day <c>UntilDay</c>.</summary>
    public sealed record ReserveRule(int PurchaseNo, int ProductNo, decimal Minimum, int UntilDay);

    /// <summary>The first order of each day from <c>FromDay</c> to <c>ByDay</c> sells the lot down to <c>Target</c>.</summary>
    public sealed record DrainRule(int PurchaseNo, int ProductNo, decimal Target, int FromDay, int ByDay);

    public static readonly IReadOnlyList<ReserveRule> ReserveRules =
    [
        new(2, 6, 15m, -5),  // expired fresh-milk lot keeps 15 units
        new(5, 8, 12m, -1),  // soon-expiring yogurt lot keeps stock
        new(6, 14, 8m, -1)   // soon-expiring bread lot keeps stock
    ];

    public static readonly IReadOnlyList<DrainRule> DrainRules =
    [
        new(2, 6, 15m, -9, -5), // fresh milk lot reaches exactly 15 units before it expires
        new(2, 9, 0m, -6, -1)   // condensed milk sells out
    ];

    public static DemoProduct Product(int no) => Products[no - 1];

    public static string LotCode(int purchaseNo, int productNo) =>
        $"L{Product(productNo).Sku}-{purchaseNo:00}";
}
