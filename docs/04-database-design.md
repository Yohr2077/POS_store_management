# 04. Thiết kế Database

## 1. Quyết định DBMS
**Đã thống nhất:** SQL Server + Entity Framework Core.

- Dùng EF Core SQL Server provider.
- Quản lý thay đổi schema bằng EF Core Migrations.
- Dùng `decimal(18,2)` cho tiền và `decimal(18,3)` cho số lượng (đã xác nhận).
- Dùng `datetime2`/UTC cho thời điểm; hiển thị theo múi giờ cửa hàng.

Nếu chọn SQL Server:
- Dùng EF Core SQL Server provider.
- Quản lý thay đổi schema bằng EF Core Migrations.
- Dùng `decimal(18,2)` cho tiền và `decimal(18,3)` cho số lượng (đã xác nhận).
- Dùng `datetime2`/UTC cho thời điểm; hiển thị theo múi giờ cửa hàng.

## 2. Nguyên tắc dữ liệu
- Một cửa hàng và một kho cố định; không tạo bảng Stores/Warehouses.
- Mọi bảng nghiệp vụ có khóa chính ổn định.
- Dùng khóa ngoại để bảo đảm tham chiếu.
- Dùng unique constraint/index cho SKU, mã vạch và các mã định danh đã chốt chính sách. `Users.Email` là `nvarchar(254) NOT NULL`, có unique index và collation `SQL_Latin1_General_CP1_CI_AS` theo ADR-017/035/036.
- Dùng `IsActive`/`Status` thay vì xóa cứng dữ liệu đã được tham chiếu bởi giao dịch.
- Các bảng giao dịch lưu người tạo, thời điểm tạo; nghiệp vụ quan trọng lưu người xác nhận và thời điểm xác nhận.
- Không trả Entity trực tiếp ra API; sử dụng DTO.
- Chọn chính sách xóa `Restrict/NoAction` cho dữ liệu lịch sử.
- Không tự thêm bảng hoặc cột ngoài thiết kế đã được phê duyệt. Danh sách thực thể/cột được ghi là đề xuất chỉ dùng để thảo luận, không phải cho phép tạo schema; mọi thay đổi cần được duyệt trước.

## 3. Nhóm thực thể đề xuất
Tên dưới đây là danh sách thực thể khái niệm, chưa phải schema SQL đã chốt.

### Tài khoản và phân quyền
- `Users`: tài khoản đăng nhập, thông tin xác thực và trạng thái.
- `Employees`: hồ sơ nhân viên.
- `Roles`: danh mục đúng bốn vai trò hệ thống theo ADR-037.

Theo ADR-037, mỗi User thuộc đúng một Role và một Role có thể được gán cho nhiều User. Không có bảng `Permissions`, `UserRoles` hoặc `RolePermissions`; không hỗ trợ Role tùy chỉnh hay cấp quyền riêng cho từng User. Backend kiểm tra Role từ database, không dựa vào JWT claim.

### Khách hàng và nhà cung cấp
- `CustomerGroups`
- `Customers`
- `Suppliers`
- `ProductSuppliers`

Theo TECH-014, số điện thoại khách hàng không unique và không được tạo unique constraint/index. Kiểu dữ liệu, độ dài và tính nullable của trường phone trong Customer schema chưa được chốt.

### Danh mục hàng hóa
- `Categories`
- `Brands`
- `Products`
- `ProductVariants`
- `ProductImages`

Theo ADR-039, Product lưu trực tiếp một `UnitName nvarchar(50) NOT NULL`; không giả định có bảng Units hoặc UnitId trong schema MVP. Product variants (nếu được duyệt) dùng cùng đơn vị của Product. Không tạo `UnitConversions`.

### Kho và kiểm kê
- `Inventory`: số dư theo lô và khả năng tổng hợp tồn theo Product; schema vật lý mục tiêu được trình bày tại mục 10.
- `StockMovements`: sổ lịch sử nhập/xuất/điều chỉnh.
- `Stocktakes`/`StocktakeDetails`: DEFERRED khỏi MVP.

### Tiền mặt và ca
- `CashSessions`
- `CashTransactions`

### Khuyến mãi
- `Promotions`
- `PromotionProducts`
- `Coupons`

### Nhập hàng
- `PurchaseOrders`
- `PurchaseOrderDetails`

### Bán hàng, thanh toán và trả hàng
- `Orders`
- `OrderDetails`
- `Payments`
- `PaymentMethods`
- `Invoices`
- `Returns`
- `ReturnDetails`
- `ReturnEvidence`: tệp ảnh/bằng chứng gắn với phiếu trả, gồm đường dẫn/khóa lưu trữ, loại tệp, người tải lên và thời điểm tải lên.
- `Refunds` (hoặc `RefundTransactions`): các khoản hoàn tiền; mỗi bản ghi tham chiếu `ReturnId` và `PaymentId` gốc, lưu phương thức, số tiền, trạng thái và thời điểm thực hiện/ghi nhận.

### Nhật ký và báo cáo
- `AuditLogs` (đề xuất khái niệm, deferred khỏi MVP theo ADR-038; không tạo entity/bảng/migration trong Batch 2A)
- View báo cáo doanh thu theo ngày (tên đề xuất: `vw_DailySales`).

> Danh sách trên cần được rà soát khi thiết kế ERD vật lý. `SupplierPayments` không thuộc schema MVP theo TECH-015. Không coi số lượng bảng là đã chốt cho đến khi xác định đầy đủ các cột, quan hệ và nghiệp vụ.

## 3.1 Phạm vi migration đầu tiên (đã chốt)

Theo ADR-036, migration đầu tiên chỉ triển khai các bảng Authentication:
- `Users`
- `Employees`

Migration đầu tiên không bao gồm Roles, Permissions, Products, ProductVariants, Categories, Suppliers, Customers, PurchaseOrders, SalesOrders, Payments, Inventory/Batches, Returns/Refunds, AuditLogs hoặc các bảng nghiệp vụ khác. Các module còn lại sẽ có migration riêng sau khi Entity, quan hệ và quy tắc nghiệp vụ tương ứng được phê duyệt. Việc giới hạn phạm vi migration không thay đổi danh sách thực thể khái niệm ở trên.

Role hệ thống được triển khai bằng migration riêng `AddRoleBasedAuthorization` theo ADR-037; việc này không mở rộng migration đầu tiên và không tạo bảng Permissions, UserRoles hoặc RolePermissions. Chỉ các bảng/cột đã được duyệt mới được đưa vào migration.

Employee profile được bổ sung bằng migration riêng theo ADR-038. Vì Employee hiện hữu chưa có `FullName` đã được cung cấp, migration đầu tiên thêm `FullName` nullable để bảo toàn dữ liệu; sau khi operator bổ sung tên thật, migration tiếp theo mới đổi cột thành NOT NULL. Không đặt tên giả và không áp dụng migration trong Batch 2A.

## 4. Quan hệ cốt lõi
- **Đã xác nhận:** Employee–User là quan hệ 1:1 bắt buộc theo ADR-016/035: mỗi User thuộc đúng một Employee và mỗi Employee có đúng một User. Tạo Employee và User cùng một database transaction; lỗi ở một thao tác phải rollback cả hai. Không có Employee không có User hoặc User không thuộc Employee.
- Dùng `Users.EmployeeId` kiểu `uniqueidentifier` làm required FK tới `Employees.EmployeeId` và đặt unique constraint/index trên `Users.EmployeeId`. FK bảo đảm mỗi User tham chiếu Employee tồn tại và unique ngăn nhiều User tham chiếu cùng Employee; application logic/transaction bảo đảm không tạo Employee riêng lẻ. Không tạo database trigger.
- **Đã xác nhận theo ADR-037:** mỗi User có đúng một Role qua `Users.RoleId` (required FK, có index, không unique); mỗi Role có thể liên kết nhiều User. RoleCode chỉ thuộc `ADMIN`, `MANAGER`, `CASHIER` hoặc `WAREHOUSE_STAFF`. Không cascade delete Role khi đang được User tham chiếu.
- Qua API quản lý, `Employees.IsActive` và `Users.IsActive` phải được kích hoạt/vô hiệu hóa trong cùng transaction; chỉ ADMIN được thay đổi trạng thái.
- Không có Permission Entity, bảng Permissions, UserRoles hoặc RolePermissions; không hỗ trợ Role tùy chỉnh hay quyền riêng theo User.
- Category 1-n Products.
- Product 1-n ProductVariants (nếu có).
- Product có một UnitName dùng cho mọi số lượng nhập/tồn/bán.
- Product có thể có nhiều lot; tồn truy vấn theo lot và tổng Product; StockMovement liên kết/truy xuất lot. Schema vật lý mục tiêu tại mục 10.
- Supplier 1-n PurchaseOrders.
- PurchaseOrder 1-n PurchaseOrderDetails.
- Customer 1-n Orders (Customer có thể null cho khách lẻ nếu được duyệt).
- Order 1-n OrderDetails.
- Order 1-n Payments; mỗi Payment đại diện một phương thức/khoản thanh toán thành công hoặc đang chờ xác minh.
- Với QR, Payment cần lưu trạng thái xác minh, `VerifiedBy` và `VerifiedAt`; chỉ thu ngân xác nhận sau khi tự kiểm tra giao dịch ngân hàng.
- Order 1-n Returns; Return 1-n ReturnDetails; Return 1-n ReturnEvidence.
- Return 1-n Refunds; mỗi Refund tham chiếu Payment gốc để bảo đảm hoàn đúng phương thức và tỷ lệ ban đầu.
- CashSession 1-n CashTransactions.

## 5. Các cột quan trọng đề xuất
### Users (các trường nghiệp vụ đã xác nhận)
`UserId` (GUID/SQL Server `uniqueidentifier`, PK), `EmployeeId` (GUID/SQL Server `uniqueidentifier`, required FK tới `Employees.EmployeeId`, unique), `RoleId` (GUID/SQL Server `uniqueidentifier`, required FK tới `Roles.RoleId`, indexed, not unique), `Email` (`nvarchar(254) NOT NULL`, Email đăng nhập, unique toàn hệ thống, collation CI_AS), `PasswordHash` (`nvarchar(512) NOT NULL`, chỉ lưu chuỗi hash từ ASP.NET Core Identity PasswordHasher, không index), `IsActive` (tài khoản có thể bị vô hiệu hóa).

### Roles (đã xác nhận theo ADR-037)
`RoleId` (GUID/SQL Server `uniqueidentifier`, PK), `RoleCode` (`nvarchar(50) NOT NULL`, unique), `RoleName` (`nvarchar(100) NOT NULL`), `Description` (`nvarchar(500) NULL`), `IsSystemRole` (`bit NOT NULL`), `IsActive` (`bit NOT NULL`). Bốn mã vai trò cố định: `ADMIN`, `MANAGER`, `CASHIER`, `WAREHOUSE_STAFF`. Không hardcode RoleId GUID trong Entity.

### Employees (đã duyệt theo ADR-038)
`EmployeeId` (`uniqueidentifier`, PK), `FullName` (`nvarchar(150) NOT NULL` ở schema cuối), `PhoneNumber` (`nvarchar(20) NULL`, không unique), `IsActive` (`bit NOT NULL`, mặc định true). Không thêm Address, DateOfBirth, Gender, Position, Department, HireDate hoặc trường hồ sơ khác.

**Chuyển tiếp an toàn:** migration Batch 2A chỉ thêm `FullName` nullable để không xóa hoặc gán tên giả cho Employee hiện hữu. Sau khi tên thật được bổ sung, một migration riêng mới đổi `FullName` thành NOT NULL. Trong giai đoạn chuyển tiếp, entity/response phải biểu diễn được `FullName` null của bản ghi cũ; request tạo/cập nhật vẫn bắt buộc có tên hợp lệ.

- Không dùng `Username`.
- Theo ADR-017/035/036, Backend trim Email và chuyển thành lowercase invariant trước khi lưu/cập nhật, seed và đăng nhập; lưu trực tiếp giá trị đã chuẩn hóa trong `Users.Email`. Cột có kiểu `nvarchar(254) NOT NULL`, unique index và collation tường minh `SQL_Latin1_General_CP1_CI_AS`. CI không phân biệt hoa/thường; AS phân biệt dấu. Không đổi collation toàn database.
- Email không phân biệt hoa/thường; ví dụ `Admin@example.com` và `admin@example.com` là cùng một giá trị.
- Không thêm cột `NormalizedEmail` trong MVP.
- Không yêu cầu xác minh quyền sở hữu Email trong MVP.
- Theo ADR-018, dùng `Microsoft.AspNetCore.Identity.PasswordHasher<TUser>` để băm và xác minh mật khẩu; không dùng Argon2id hoặc tự xây dựng thuật toán trong MVP.
- PasswordHasher tự tạo salt ngẫu nhiên và lưu salt cùng metadata trong chuỗi hash. Chỉ lưu `PasswordHash` kiểu `nvarchar(512) NOT NULL`, không tạo cột `Salt` riêng; không index PasswordHash và không giả định chuỗi hash có độ dài cố định; không cần triển khai toàn bộ ASP.NET Core Identity User Store.
- Theo ADR-019, mật khẩu dài từ 15 đến 128 ký tự, chỉ gồm chữ cái tiếng Anh, chữ số và ký tự đặc biệt ASCII; không chấp nhận khoảng trắng hoặc ký tự whitespace.
- Không trim, lowercase hoặc biến đổi mật khẩu; xác minh theo đúng nội dung người dùng đã nhập.
- Theo ADR-021, khi Admin vô hiệu hóa tài khoản, Backend cập nhật `Users.IsActive = false` và từ chối các lần đăng nhập mới. Access Token đã cấp vẫn có hiệu lực đến khi hết hạn; MVP không thu hồi JWT ngay lập tức. Khi token hết hạn, token đó không thể tiếp tục gọi API; khi tài khoản được kích hoạt lại, nhân viên có thể đăng nhập bình thường.
- Theo ADR-038, thay đổi trạng thái qua Employee/Account API phải đồng bộ `Employees.IsActive` và `Users.IsActive` nguyên tử; không thay đổi RoleAuthorizationHandler hoặc quy tắc hiệu lực JWT của ADR-021.
- Theo ADR-038, chỉ ADMIN được đổi Email đăng nhập, đổi Role hoặc reset mật khẩu cho nhân viên khác. Reset tuân thủ ADR-019, không buộc đổi mật khẩu lần đăng nhập tiếp theo; ADMIN không thể reset mật khẩu chính mình qua endpoint quản lý.
- Bảo vệ ADMIN cuối cùng khi vô hiệu hóa tài khoản hoặc hạ Role phải dùng transaction và locking an toàn cho SQL Server, không chỉ đếm bằng một SELECT không khóa.
- AuditLog được hoãn trong MVP: không tạo entity, bảng, migration hoặc logging thay thế trong Batch 2A.
- Mỗi User phải liên kết đúng một Employee và mỗi Employee có một tài khoản. Required FK và unique constraint trên `Users.EmployeeId` bảo đảm chiều User→Employee và không cho nhiều User tham chiếu cùng Employee. Theo ADR-035, chiều Employee→User được duy trì bằng transaction/application logic; không tạo database trigger.
- Theo ADR-035, User mới được tạo bằng seed có `IsActive = true`; không tự động ghi đè User hoặc trạng thái đã tồn tại.
- Theo ADR-015, AuthUser response chỉ chứa `Email`.
- Bộ trường Employee đã được chốt theo ADR-038; không thêm trường khác. Chính sách tái tuyển dụng sau khi hồ sơ bị vô hiệu hóa vẫn TBD.

### Customers
Schema Customer chưa được chốt. Theo TECH-014, nếu có trường số điện thoại thì không đặt unique constraint/index trên trường đó; quyết định này không quy định kiểu dữ liệu hoặc độ dài.

### CashSessions
Theo TECH-020, một Employee chỉ được có tối đa một ca mở tại một thời điểm và phải ngăn race khi mở đồng thời. Field schema và cách vật lý hóa ràng buộc (unique filtered index, locking hoặc cơ chế phù hợp khác) chưa được quyết định; không tự chọn phương án trước khi thiết kế module.

### Products
`ProductId`, `CategoryId`, `BrandId` (nếu được duyệt), `SKU`, `Barcode`, `Name`, `Description`, `SellingPrice`, `UnitName` (`nvarchar(50) NOT NULL`), `IsActive`, `CreatedAt`, `UpdatedAt`.

Theo ADR-039, mỗi Product có một UnitName; nhập hàng, tồn kho và bán hàng cùng dùng đơn vị đó. Không hỗ trợ quy đổi và không có `UnitConversions`.

### Schema vật lý được thêm trong Batch 2B và quyết định ADR-039
Các trường dưới đây đã được chủ dự án xác nhận theo ADR-039. Migration hiện tại là scaffold cũ; không sửa migration cũ hoặc áp dụng trong lần cập nhật tài liệu này.

- `Categories`: `CategoryId` (GUID PK), `Name` (`nvarchar(100)` NOT NULL, unique), `Description` (`nvarchar(500)` NULL), `RequiresExpiryDate` (`bit` NOT NULL, default false), `IsActive` (`bit` NOT NULL, default true).
- `Products`: `ProductId` (GUID PK), `CategoryId` (required FK, NoAction), `SKU` (`nvarchar(50)` NOT NULL, unique), `Barcode` (`nvarchar(100)` NULL, filtered unique khi khác NULL), `Name` (`nvarchar(200)` NOT NULL), `Description` (`nvarchar(500)` NULL), `SellingPrice` (`decimal(18,2)` NOT NULL), `UnitName` (`nvarchar(50)` NOT NULL), `IsActive` (`bit` NOT NULL, default true). Không lưu tồn kho trong Product.
- `Suppliers`: `SupplierId` (GUID PK), `Name` (`nvarchar(150)` NOT NULL, unique), `ContactName` (`nvarchar(150)` NULL), `PhoneNumber` (`nvarchar(20)` NULL), `Email` (`nvarchar(254)` NULL), `Address` (`nvarchar(300)` NULL), `IsActive` (`bit` NOT NULL, default true).
- Trim khoảng trắng đầu/cuối ở dữ liệu chuỗi Catalog trước khi lưu. Unique comparisons không phân biệt hoa/thường; không tự động uppercase SKU/Barcode. Service kiểm tra duplicate để trả lỗi phù hợp, database unique indexes vẫn là lớp bảo vệ cuối cùng.
- Barcode uniqueness chỉ áp dụng khi có giá trị bằng filtered unique index nếu được hỗ trợ theo thiết kế SQL Server. Supplier PhoneNumber/Email không unique.
- Không có DELETE API cho Category; không xóa vật lý Category, đặc biệt khi Product tham chiếu; chỉ chuyển inactive.
- `Category.RequiresExpiryDate` là nguồn quy tắc expiry đã CONFIRMED; không có `Product.TrackExpiry`. Backend phải kiểm tra Receiving và các thay đổi flag/Category cùng tồn kho theo các transition rules đã duyệt.
- `Products.UnitName nvarchar(50) NOT NULL` đã được thêm bởi `AddLotBasedInventorySchema` (nullable) và `RequireProductUnitName` (NOT NULL có guard) ở Task 2C-01; không sửa migration Batch 2B.
- Migration chỉ tạo ba bảng mới, FK và index; không sửa các migration cũ hoặc dữ liệu Employee hiện có. Chưa áp dụng migration.

### Hiện trạng schema Batch 2B/2C (chỉ đọc, không phải schema mục tiêu)
Migrations `20261130072816_AddCatalogAndSupplierManagement` và `20261130074738_AddPurchasingReceivingInventory` đã scaffold. Migration 2C phụ thuộc các bảng Product/Supplier và Users.

**Kết quả preflight chỉ đọc trên database BaoMart (2026-11-30, 16:08 +07):** `__EFMigrationsHistory` có đúng `20261130050124_InitialAuthentication` và `20261130053147_AddRoleBasedAuthorization`; ba migration `AddEmployeeProfileFields`, `AddCatalogAndSupplierManagement`, `AddPurchasingReceivingInventory` chưa được áp dụng. Trong danh sách bảng preflight, chỉ `dbo.Employees` và `dbo.Users` tồn tại; mỗi bảng có 1 bản ghi. `Employees` hiện chỉ có `EmployeeId`; Users có các cột UserId, EmployeeId, Email, PasswordHash, IsActive, RoleId. Không có các bảng Categories, Products, PurchaseOrders, PurchaseOrderDetails, Receivings, ReceivingDetails, Inventory, StockMovements, SupplierPayments hoặc InventoryLots. Do đó database hiện không có bảng/dữ liệu tồn kho hoặc SupplierPayments để đếm; không diễn giải việc bảng vắng mặt thành bảng có 0 dòng. Collation database thực tế là `SQL_Latin1_General_CP1_CI_AS`. Đây là kết quả đọc từ database hiện tại, không suy luận từ source migration; mọi môi trường khác phải preflight riêng.

**Preflight lại chỉ đọc cho Task 2C-03 (2026-11-30):** EF xác nhận BaoMart hiện có hai migration auth đã áp dụng; `AddEmployeeProfileFields`, `AddCatalogAndSupplierManagement`, `AddPurchasingReceivingInventory` và hai migration Task 2C-01 chưa được áp dụng. Preflight diễn ra trước khi scaffold migration loại SupplierPayments. Truy vấn trực tiếp xác nhận `dbo.SupplierPayments` không tồn tại và không có incoming foreign key; vì bảng vắng mặt, không diễn giải thành bảng tồn tại với 0 dòng. Không có DDL/DML được chạy. Mỗi môi trường khác vẫn phải preflight riêng.

> Các gạch đầu dòng dưới đây mô tả **schema đã triển khai sau Batch 2C (Task 2C-00 → 2C-06F)**, đối chiếu với model snapshot và với catalog của database kiểm thử `BaoMart_IntegrationTest` (đọc chỉ đọc ở Task 2C-06D/2C-06F). Database `BaoMart` **chưa** được áp dụng các migration này. Mô tả "hiện trạng" cũ trước Batch 2C (Inventory theo Product, không có LotId, unique `Receivings(PurchaseId)` không filter, SupplierPayments) đã lỗi thời và được thay bằng nội dung này.

- **Migration source (10):** `InitialAuthentication`, `AddRoleBasedAuthorization`, `AddEmployeeProfileFields`, `AddCatalogAndSupplierManagement`, `AddPurchasingReceivingInventory`, `AddLotBasedInventorySchema`, `RequireProductUnitName`, `RemoveSupplierPayments`, `AddReceivingLifecycle`, `AddReceivingLookupIndexes`. Trên `BaoMart_IntegrationTest`: 10/10 đã áp dụng. Trên `BaoMart`: theo preflight gần nhất chỉ có hai migration auth.
- **Categories:** `RequiresExpiryDate bit NOT NULL DEFAULT 0`; `IX_Categories_Name` unique.
- **Products:** `UnitName nvarchar(50) NOT NULL`; `SKU nvarchar(50)` unique (`IX_Products_SKU`); Barcode filtered unique `WHERE [Barcode] IS NOT NULL`; `SellingPrice decimal(18,2)`; FK CategoryId → Categories NO ACTION.
- **PurchaseOrders:** Status CHECK `DRAFT/RECEIVED/CANCELLED`; `TotalAmount decimal(18,2)`; Version GUID concurrency token; IX(SupplierId), IX(Status, CreatedAt), IX(CreatedBy).
- **PurchaseOrderDetails:** `OrderedQuantity decimal(18,3)` CHECK > 0; `UnitCost`, `LineTotal decimal(18,2)`; CHECK UnitCost >= 0; unique (PurchaseId, ProductId).
- **InventoryLots:** LotId PK; ProductId, SupplierId NOT NULL (FK NO ACTION); `LotCode nvarchar(100) NOT NULL COLLATE SQL_Latin1_General_CP1_CI_AS`; `ExpiryDate date NULL`; CreatedAt. Unique `IX_InventoryLots_ProductId_SupplierId_LotCode` (so sánh không phân biệt hoa/thường nhờ collation cột); alternate key `AK_InventoryLots_ProductId_LotId` làm principal cho FK ghép; IX(ProductId), IX(SupplierId), IX(ExpiryDate).
- **Receivings:** Status CHECK `DRAFT/CONFIRMED/CANCELLED`; filtered unique `IX_Receivings_PurchaseId (PurchaseId) WHERE [Status] <> 'CANCELLED'`; lookup không-filter `IX_Receivings_PurchaseId_AllStatuses (PurchaseId)`; IX(Status, CreatedAt), IX(CreatedBy), IX(ConfirmedBy); Version GUID concurrency token.
- **ReceivingDetails:** `ReceivedQuantity decimal(18,3)` CHECK >= 0; `LotId` FK → InventoryLots; unique `(ReceivingId, PurchaseLineId, LotId) WHERE [LotId] IS NOT NULL`; unique legacy `(ReceivingId, PurchaseLineId) WHERE [LotId] IS NULL`; IX(LotId), IX(PurchaseLineId), lookup `IX_ReceivingDetails_ReceivingId`.
- **Inventory:** một dòng cho mỗi Lot. `QuantityOnHand decimal(18,3)` CHECK >= 0; Version GUID concurrency token; FK đơn ProductId → Products; FK ghép `(ProductId, LotId)` → `InventoryLots(ProductId, LotId)`; unique `IX_Inventory_LotId WHERE [LotId] IS NOT NULL`; unique legacy `IX_Inventory_ProductId_Legacy (ProductId) WHERE [LotId] IS NULL`; IX(ProductId, LotId) `WHERE [LotId] IS NOT NULL`. Tổng tồn Product = tổng các dòng Inventory của Product (tính khi đọc; không có dòng tổng riêng).
- **StockMovements:** `QuantityChange decimal(18,3)` CHECK > 0 (hiện chỉ có movement nhập kho; ReceivingId NOT NULL); FK ProductId, ReceivingId, CreatedBy; FK ghép `(ProductId, LotId)` → `InventoryLots(ProductId, LotId)`; unique `(ReceivingId, LotId) WHERE [LotId] IS NOT NULL`; unique legacy `(ReceivingId, ProductId) WHERE [LotId] IS NULL`; IX(ProductId, CreatedAt), IX(ProductId, LotId) `WHERE [LotId] IS NOT NULL`, lookup `IX_StockMovements_ReceivingId`.
- **LotId nullable (chuyển tiếp):** `Inventory.LotId`, `ReceivingDetails.LotId`, `StockMovements.LotId` vẫn `NULL` được, theo kế hoạch rollout Task 2C-01; các filtered index `..._Legacy` chỉ phục vụ dòng lịch sử chưa có Lot. Luồng Receiving/Confirm hiện tại luôn ghi LotId; không backfill LotCode/ExpiryDate giả cho dòng legacy. Đây là chênh lệch đã biết so với schema mục tiêu ở mục 10 (LotId NOT NULL), không phải quyết định mới.
- **SupplierPayments:** không còn trong model/API; migration `RemoveSupplierPayments` xóa bảng khi guard an toàn đạt (xem mục 11.6).
- **FK:** 21 FK, tất cả NO ACTION, trusted, không disabled (đọc trên `BaoMart_IntegrationTest`).
- Inventory Adjustment và stocktake không có trong schema MVP (DEFERRED).

### Giao thức khóa SQL Server cho Purchase/Receiving/Inventory (bắt buộc)

Đây là chi tiết triển khai của BR-INV-013/BR-INV-020 và ADR-040 (Task 2C-06A/2C-06E), đã kiểm chứng trên SQL Server ở Task 2C-06F. Không phải thay đổi nghiệp vụ. Mọi transaction dưới đây dùng `IsolationLevel.Serializable`.

1. Mọi writer của `PurchaseOrderDetails`, `Receivings`, `ReceivingDetails` và `StockMovements` phải khóa dòng `PurchaseOrders` cha bằng `UPDLOCK, HOLDLOCK` trước khi ghi (`LockPurchaseForUpdateAsync`).
2. Khi thao tác trên một Receiving cụ thể (Update, Cancel draft, Cancel zero-receipt, Confirm), khóa thêm dòng `Receivings` bằng `UPDLOCK, HOLDLOCK` ngay sau khóa Purchase.
3. Create, Update và Confirm Receiving khóa mọi Category liên quan (`UPDLOCK, HOLDLOCK`, GUID tăng dần) ngay sau khóa Purchase/Receiving và **trước** mọi truy vấn đọc bảng con. Danh sách Category lấy từ lần đọc Product → Category ngoài transaction (`AsNoTracking`), chỉ để biết cần khóa gì.
4. Sau khi khóa, đọc lại Product → Category trong transaction; mapping khác lần đọc trước, hoặc có Product không nằm trong lần đọc trước, trả 409 Conflict. Lần đọc trước không bao giờ là dữ liệu có thẩm quyền cuối cùng.
5. Trên SQL Server, bốn truy vấn đọc bảng con dùng `WITH (READCOMMITTEDLOCK)` (`ReceivingChildReadQueries`): PurchaseOrderDetails theo PurchaseId, Receivings theo PurchaseId, ReceivingDetails theo ReceivingId, và kiểm tra tồn tại StockMovements theo ReceivingId. Các truy vấn này không giữ range lock; tính đúng đắn dựa vào điều kiện 1–2 (không writer nào sửa bảng con khi người gọi đang giữ khóa cha). Unique filtered `IX_Receivings_PurchaseId` là lớp chặn cuối.
6. Không dùng `READCOMMITTEDLOCK` cho `Inventory`, `InventoryLots`, `Categories` hoặc `Products`. Inventory giữ khóa dải `UPDLOCK, HOLDLOCK` theo ProductId tăng dần trong Confirm; tra cứu Lot dùng `UPDLOCK, HOLDLOCK` trên `IX_InventoryLots_ProductId_SupplierId_LotCode`; InventoryLots đọc theo PK trong Confirm không có hint (Lot bất biến sau khi tạo).
7. Thứ tự khóa đầy đủ: Purchase → Receiving → Category (GUID tăng dần) → đọc bảng con → đọc lại Product → Lot → Inventory (ProductId tăng dần). CategoryService/ProductService dùng Category → Product → Inventory và không khóa Purchase/Receiving nên không đảo thứ tự; ProductService khóa cả Category hiện tại và Category đích theo GUID tăng dần.
8. **Writer mới phải tuân thủ cùng giao thức.** Một writer bảng con không khóa Purchase (và Receiving nếu áp dụng) trước sẽ phá giả định an toàn của bước 5.
9. Lỗi 1205 không bị nuốt và không có retry tự động (trả 500). Lỗi unique 2601/2627 chỉ được coi là race tạo Lot khi khớp `IX_InventoryLots_ProductId_SupplierId_LotCode`.

Bằng chứng: 8 deadlock graph trong `system_health` (2026-12-01 05:54:33–05:54:48 UTC) ghi chu trình "giữ RangeS-S trên bảng con → chờ khóa Category" trước khi sửa; sau 2C-06E không có deadlock mới trong các kịch bản đã chạy (xem `08-test-cases.md` mục kết quả SQL Server).

Không chỉnh sửa migration scaffold trong công việc tài liệu này. Xem schema mục tiêu, chênh lệch và kế hoạch migration ở các mục 10–11.

### Inventory
Yêu cầu CONFIRMED: tồn tra cứu theo lot và tổng hợp theo Product, không âm. Schema mục tiêu đề xuất lưu số dư Inventory theo LotId; tổng Product được tổng hợp từ số dư các lot. FIFO/FEFO, cảnh báo expiry nâng cao, Inventory Adjustment và stocktake DEFERRED khỏi MVP. Chi tiết cột mục tiêu tại mục 10.

### StockMovements
StockMovement phải truy xuất LotId. Schema mục tiêu ở mục 10 giữ ProductId, ReceivingId, LotId, QuantityChange, CreatedBy và CreatedAt; movement nhập dương và duy nhất theo ReceivingId + LotId để hỗ trợ nhiều lô cho một Product/Receiving.

### Orders
`OrderId`, `OrderCode`, `CustomerId` (nullable nếu cho khách lẻ), `CashSessionId`, `Subtotal`, `DiscountAmount`, `TotalAmount`, `PaidAmount`, `Status`, `CreatedBy`, `CreatedAt`, `CompletedAt`, `IdempotencyKey`.

### OrderDetails
`OrderDetailId`, `OrderId`, `ProductId`, `VariantId`, `ProductNameSnapshot`, `SKUSnapshot`, `UnitPrice`, `CostPriceSnapshot`, `Quantity`, `DiscountAmount`, `LineTotal`.

### Payments
`PaymentId`, `OrderId`, `PaymentMethodId`, `Amount`, `ReferenceCode`, `Status`, `PaidAt`, `VerifiedBy` (nullable), `VerifiedAt` (nullable). Với `BANK_TRANSFER_QR`, lưu trạng thái chờ xác minh/xác nhận và người xác nhận thủ công; không thiết kế tích hợp API ngân hàng trong phạm vi đã chốt.

### Returns và bằng chứng
`Returns`: bổ sung `ReasonGroup` (STORE_FAULT / CHANGE_OF_MIND), `ReasonCode`, `RequestedAt`, `ApprovedBy`, `ApprovedAt`, `Status`.
`ReturnEvidence`: `EvidenceId`, `ReturnId`, `FileKey`/`FileUrl`, `OriginalFileName`, `ContentType`, `FileSize`, `UploadedBy`, `UploadedAt`. Ít nhất một bằng chứng là bắt buộc với `STORE_FAULT`.

### Refunds
`RefundId`, `ReturnId`, `OriginalPaymentId`, `PaymentMethodId`, `Amount`, `Status`, `ProcessedBy`, `ProcessedAt`, `ReferenceCode`. Mỗi dòng hoàn gắn với một Payment gốc; tổng các dòng hoàn phải bằng số tiền hoàn được duyệt và không vượt số tiền còn có thể hoàn của Payment gốc..

## 6. Tồn kho và concurrency
- `Inventory` giữ số dư hiện tại.
- `StockMovements` giữ lịch sử bất biến.
- Tạo unique index cho một dòng tồn theo Product + Variant.
- Với SQL Server, cân nhắc filtered unique indexes cho `VariantId IS NULL` và `VariantId IS NOT NULL`, hoặc thiết kế khóa thay thế bảo đảm duy nhất.
- Dùng `rowversion` hoặc câu lệnh cập nhật có điều kiện để tránh bán vượt tồn.
- Cập nhật số dư và thêm StockMovement trong cùng transaction.

## 7. Snapshot dữ liệu giao dịch
OrderDetails phải lưu snapshot tên sản phẩm, SKU, đơn giá và giá vốn tại thời điểm bán. Không phụ thuộc vào dữ liệu Product hiện tại để hiển thị lại lịch sử đơn.

## 8. Index đề xuất
- Unique đã chốt: `Users.Email` (`nvarchar(254)`, canonical lowercase sau trim, collation `SQL_Latin1_General_CP1_CI_AS`); `Users.EmployeeId`; OrderCode; IdempotencyKey.
- Unique đã CONFIRMED theo ADR-039: Category.Name, Supplier.Name, Product.SKU, Product.Barcode khi không NULL; chuỗi được trim và so sánh không phân biệt hoa/thường. Không unique Supplier.PhoneNumber/Email hoặc Customer.PhoneNumber theo TECH-014.
- Lookup: Orders.CreatedAt, Orders.CustomerId, StockMovements.ProductId + CreatedAt, PurchaseOrders.SupplierId, PurchaseOrders.Status + CreatedAt.
- Các index cần xác nhận bằng truy vấn thực tế và execution plan.

## 9. Các quyết định còn TBD và điểm cần triển khai
- Phạm vi hỗ trợ địa chỉ Email quốc tế hóa/SMTPUTF8 (nếu cần).
- Chính sách tái tuyển dụng Employee sau khi hồ sơ đã vô hiệu hóa.
- Work factor/cấu hình PasswordHasher chính thức và việc benchmark/điều chỉnh cấu hình.
- Có sử dụng pepper hay không.
- Có cho phép khách lẻ không gắn Customer.
- Implementation gap sau ADR-039: cần code/migration riêng cho `UnitName`, trim và case-insensitive uniqueness vì migration/code hiện tại chưa đồng bộ.
- ADR-040: CONFIRMED; Supplier Payment, Inventory Adjustment và stocktake DEFERRED; Product.TrackExpiry không dùng; expiry lấy từ Category.RequiresExpiryDate; LotCode identity/casing lưu trữ, nhiều lot/Receiving, statuses, quantity cap và tiền/làm tròn đã chốt.
- Quy tắc nhận hàng một lần đã chốt: phiếu nháp được chỉnh số lượng theo thực nhận trước khi xác nhận; mỗi phiếu chỉ xác nhận một lần.
- Một đơn có nhiều Payment đã chốt; mỗi khoản thanh toán được lưu riêng.
- ExpiryDate của allocation mới thuộc Category yêu cầu expiry phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`; Receiving không được ghi đè ExpiryDate của Lot đã tồn tại. Không còn PENDING_CLARIFICATION về quy tắc ngày này.
- Purchase statuses đã xác nhận là DRAFT/RECEIVED/CANCELLED; không có PARTIALLY_RECEIVED. Receiving statuses là DRAFT/CONFIRMED/CANCELLED; zero receipt hủy cả Receiving và Purchase, còn cancel draft để làm lại chỉ hủy Receiving và giữ Purchase DRAFT.
- Concurrency Receiving phải kiểm thử trên SQL Server; SQLite không đủ làm bằng chứng.
- Có hỗ trợ tồn âm hoặc giữ chỗ hàng không.
- AuditLog và chính sách lưu giữ được hoãn khỏi MVP; cần quyết định riêng trước khi triển khai.
- Quy định kỹ thuật về loại tệp, giới hạn dung lượng, thời gian lưu bằng chứng; và cách thực thi chuyển khoản hoàn QR (chỉ ghi nhận hay có tích hợp nhà cung cấp thanh toán) cần đặc tả trước khi triển khai.

## 10. ERD logic và schema mục tiêu Batch 2C

Business rules trong bảng này là quyết định CONFIRMED theo ADR-039/040, bao gồm các amendments ngày 2026-11-30. Các cột phụ trợ không được quyết định trực tiếp được ghi là đề xuất kỹ thuật; không tự chuyển PENDING_CLARIFICATION thành quyết định.

### ERD logic

```text
Category 1 ── * Product 1 ── * InventoryLot * ── 1 Supplier
Product 1 ── * PurchaseOrderDetail * ── 1 PurchaseOrder * ── 1 Supplier
PurchaseOrder 1 ── * Receiving (chỉ một status != CANCELLED tại một thời điểm)
Receiving 1 ── * ReceivingDetail * ── 1 InventoryLot
PurchaseOrderDetail 1 ── * ReceivingDetail
InventoryLot 1 ── 0..1 Inventory
InventoryLot 1 ── * StockMovement * ── 1 Receiving
```

Inventory là số dư theo LotId; tổng tồn Product được tính bằng SUM số dư các lot của Product. Không lưu thêm tổng Product có thể lệch với tổng theo lot.

### Category, Product, Supplier

| Bảng | Cột (SQL type; NULL/NOT NULL) | PK/FK | Unique / Check / Index |
|---|---|---|---|
| Categories | CategoryId `uniqueidentifier` NOT NULL; Name `nvarchar(100)` NOT NULL; Description `nvarchar(500)` NULL; RequiresExpiryDate `bit` NOT NULL DEFAULT 0; IsActive `bit` NOT NULL DEFAULT 1 | PK(CategoryId) | UQ/IX(Name); không xóa vật lý; Product FK NO ACTION |
| Products | ProductId `uniqueidentifier` NOT NULL; SKU `nvarchar(50)` NOT NULL; Barcode `nvarchar(100)` NULL; Name `nvarchar(200)` NOT NULL; Description `nvarchar(500)` NULL; CategoryId `uniqueidentifier` NOT NULL; SellingPrice `decimal(18,2)` NOT NULL; UnitName `nvarchar(50)` NOT NULL; IsActive `bit` NOT NULL DEFAULT 1 | PK(ProductId); FK(CategoryId) → Categories | UQ/IX(SKU); filtered UQ/IX(Barcode) WHERE Barcode IS NOT NULL; IX(CategoryId); CK(SellingPrice >= 0); Category FK NO ACTION |
| Suppliers | SupplierId `uniqueidentifier` NOT NULL; Name `nvarchar(150)` NOT NULL; ContactName `nvarchar(150)` NULL; PhoneNumber `nvarchar(20)` NULL; Email `nvarchar(254)` NULL; Address `nvarchar(300)` NULL; IsActive `bit` NOT NULL DEFAULT 1 | PK(SupplierId) | UQ/IX(Name); PhoneNumber/Email không unique |

Catalog strings trim đầu/cuối; unique comparison không phân biệt hoa/thường; không uppercase SKU/Barcode. Service kiểm tra duplicate và database unique index là lớp bảo vệ cuối. Barcode nullable dùng filtered unique index. Catalog uniqueness phải tương thích semantics CI; không đổi collation toàn database.

### PurchaseOrder, PurchaseOrderDetail, Receiving, ReceivingDetail

| Bảng | Cột (SQL type; NULL/NOT NULL) | PK/FK | Unique / Check / Index |
|---|---|---|---|
| PurchaseOrders | PurchaseId `uniqueidentifier` NOT NULL; SupplierId `uniqueidentifier` NOT NULL; SupplierNameSnapshot `nvarchar(150)` NOT NULL; Status `nvarchar(20)` NOT NULL; TotalAmount `decimal(18,2)` NOT NULL; CreatedBy `uniqueidentifier` NOT NULL; CreatedAt `datetime2` NOT NULL; Version `uniqueidentifier` NOT NULL | PK(PurchaseId); FK(SupplierId) → Suppliers, FK(CreatedBy) → Users; NO ACTION | CK Status IN (`DRAFT`,`RECEIVED`,`CANCELLED`); IX(SupplierId), IX(Status, CreatedAt) |
| PurchaseOrderDetails | PurchaseLineId `uniqueidentifier` NOT NULL; PurchaseId `uniqueidentifier` NOT NULL; ProductId `uniqueidentifier` NOT NULL; ProductNameSnapshot `nvarchar(200)` NOT NULL; SKUSnapshot `nvarchar(50)` NOT NULL; OrderedQuantity `decimal(18,3)` NOT NULL; UnitCost `decimal(18,2)` NOT NULL; LineTotal `decimal(18,2)` NOT NULL | PK(PurchaseLineId); FK(PurchaseId) → PurchaseOrders, FK(ProductId) → Products; NO ACTION | UQ(PurchaseId, ProductId); IX(ProductId); CK(OrderedQuantity > 0), CK(UnitCost >= 0); Service calculates rounded line/total |
| Receivings | ReceivingId `uniqueidentifier` NOT NULL; PurchaseId `uniqueidentifier` NOT NULL; Status `nvarchar(20)` NOT NULL; CreatedBy `uniqueidentifier` NOT NULL; CreatedAt `datetime2` NOT NULL; ConfirmedBy `uniqueidentifier` NULL; ConfirmedAt `datetime2` NULL; Version `uniqueidentifier` NOT NULL | PK(ReceivingId); FK(PurchaseId) → PurchaseOrders; FK(CreatedBy/ConfirmedBy) → Users; NO ACTION | Filtered UQ(PurchaseId) WHERE Status <> `CANCELLED`; CK Status IN (`DRAFT`,`CONFIRMED`,`CANCELLED`); IX(Status, CreatedAt) |
| ReceivingDetails | ReceivingLineId `uniqueidentifier` NOT NULL; ReceivingId `uniqueidentifier` NOT NULL; PurchaseLineId `uniqueidentifier` NOT NULL; LotId `uniqueidentifier` NOT NULL; ActualReceivedQuantity `decimal(18,3)` NOT NULL | PK(ReceivingLineId); FK(ReceivingId) → Receivings, FK(PurchaseLineId) → PurchaseOrderDetails, FK(LotId) → InventoryLots; NO ACTION | UQ(ReceivingId, PurchaseLineId, LotId); IX(PurchaseLineId), IX(LotId); CK(ActualReceivedQuantity >= 0); aggregate <= OrderedQuantity validated by Service in transaction |

Purchase statuses: DRAFT → RECEIVED after confirm, or DRAFT → CANCELLED; no PARTIALLY_RECEIVED. Receiving statuses: DRAFT/CONFIRMED/CANCELLED. If total actual receipt is zero and full receipt is abandoned, cancel both Receiving and Purchase with no inventory/movement. Canceling a draft only to recreate it cancels Receiving but keeps Purchase DRAFT.

The filtered unique index on non-CANCELLED Receiving is the target recommendation: it allows replacement after cancellation, prevents parallel active drafts, and ensures no second active/confirmed Receiving after confirmation. A filtered index only on CONFIRMED would allow multiple open drafts; an unfiltered unique PurchaseId would prevent replacement. Service must serialize create/cancel/confirm transitions and use SQL Server concurrency controls; the index is the final integrity barrier. Receiving draft cancellation is authorized for ADMIN/MANAGER/WAREHOUSE_STAFF; zero-receipt cancellation for ADMIN/MANAGER only.

One PurchaseOrderDetail may be allocated across multiple ReceivingDetails/Lots. Service validates the sum of all ActualReceivedQuantity allocations for a line is within `[0, OrderedQuantity]` at update and confirm; a normal row CHECK cannot enforce this aggregate. Service also verifies that Lot.ProductId matches PurchaseOrderDetail.ProductId (or a future composite FK is explicitly designed).

For StockMovements, Service (or a future composite FK) must also ensure `StockMovement.ProductId = InventoryLot.ProductId`; separate single-column foreign keys alone do not guarantee this cross-reference consistency.

### InventoryLots, Inventory, StockMovements

| Bảng | Cột (SQL type; NULL/NOT NULL) | PK/FK | Unique / Check / Index |
|---|---|---|---|
| InventoryLots | LotId `uniqueidentifier` NOT NULL; ProductId `uniqueidentifier` NOT NULL; SupplierId `uniqueidentifier` NOT NULL; LotCode `nvarchar(100) COLLATE SQL_Latin1_General_CP1_CI_AS` NOT NULL (proposed column-level collation); ExpiryDate `date` NULL; CreatedAt `datetime2` NOT NULL | PK(LotId); FK(ProductId) → Products, FK(SupplierId) → Suppliers; NO ACTION | UQ(ProductId, SupplierId, LotCode) with case-insensitive comparison; IX(ProductId), IX(SupplierId), IX(ExpiryDate). Service checks expiry against Product's current Category.RequiresExpiryDate |
| Inventory | InventoryId `uniqueidentifier` NOT NULL; LotId `uniqueidentifier` NOT NULL; QuantityOnHand `decimal(18,3)` NOT NULL; UpdatedAt `datetime2` NOT NULL; Version `uniqueidentifier` NOT NULL | PK(InventoryId); FK(LotId) → InventoryLots; NO ACTION | UQ(LotId); CK(QuantityOnHand >= 0); index on LotId |
| StockMovements | StockMovementId `uniqueidentifier` NOT NULL; ProductId `uniqueidentifier` NOT NULL; LotId `uniqueidentifier` NOT NULL; ReceivingId `uniqueidentifier` NOT NULL; QuantityChange `decimal(18,3)` NOT NULL; CreatedBy `uniqueidentifier` NOT NULL; CreatedAt `datetime2` NOT NULL | PK(StockMovementId); FK(ProductId) → Products, FK(LotId) → InventoryLots, FK(ReceivingId) → Receivings, FK(CreatedBy) → Users; NO ACTION | UQ(ReceivingId, LotId); CK(QuantityChange > 0); IX(ProductId, CreatedAt), IX(LotId, CreatedAt) |

ExpiryDate is required and must be greater than or equal to the current date in `Asia/Ho_Chi_Minh` for each allocation whose Product's current Category has RequiresExpiryDate=true; when false it may be NULL. The same rule is checked by Backend on create/update and confirm, not by Frontend alone. A static CHECK cannot enforce it reliably because it depends on a related Category row. Receiving cannot change ExpiryDate on an existing Lot; it may reuse that Lot only when the request date equals the stored value. No `Product.TrackExpiry` or replacement flag is added.

> **Chênh lệch implementation đang chờ quyết định (ghi nhận ở Task 2C-07):** code hiện tại áp quy tắc `ExpiryDate >= ngày hiện tại (Asia/Ho_Chi_Minh)` cho **mọi** ExpiryDate khác NULL, không chỉ khi Category yêu cầu expiry: tạo/sửa draft trả 400 cho ngày đã qua (kể cả khi tái sử dụng Lot đã có), Confirm trả 409 `LotExpiryDatePassed` nếu Lot đã quá hạn. Quy tắc đã duyệt chỉ nói tới Category yêu cầu expiry và Lot mới; trường hợp Category không yêu cầu expiry hoặc Lot cũ đã quá hạn chưa được quyết định. Tài liệu không thay đổi quy tắc đã duyệt; cần chủ dự án quyết định trước khi sửa code hoặc tài liệu nghiệp vụ.

**Chuyển tiếp rollout Task 2C-01:** Schema đích vẫn yêu cầu `Products.UnitName NOT NULL` và các FK Lot bắt buộc khi workflow theo Lot được triển khai đầy đủ. Migration source đầu tiên thêm UnitName và LotId dạng nullable để không gán giá trị giả cho dữ liệu cũ và giữ tương thích với Receiving hiện tại. Chỉ chuyển UnitName sang NOT NULL bằng migration có guard riêng sau khi backfill từ nguồn được chủ dự án duyệt; migration sẽ dừng nếu còn NULL, rỗng hoặc có khoảng trắng biên. LotId vẫn nullable ở giai đoạn này và không được chuyển thành bắt buộc trước khi workflow nhập/tồn theo Lot có thể ghi và đối soát đầy đủ.

**Category/Product transitions (CONFIRMED):** Category.RequiresExpiryDate false→true is allowed only if every InventoryLot with on-hand stock belonging to a Product in that Category has a non-NULL ExpiryDate; never infer or backfill missing historical dates. true→false is allowed and preserves stored ExpiryDate. Moving a Product into an expiry-required Category is blocked when that Product has an in-stock lot with ExpiryDate NULL; moving it into a non-expiry Category is allowed and preserves saved dates. Backend validates these changes in a transaction/concurrency protocol coordinated with receiving and stock-changing operations, so a concurrent receipt/issue cannot bypass the check. The >= local-date rule applies to receiving allocations under a Category that currently requires expiry; no new date is inferred for historical Lots.

LotCode is trimmed before save while retaining original case; uniqueness is case-insensitive for `(ProductId, SupplierId, LotCode)`, so `LOT001`, `Lot001`, and `lot001` collide for the same Product/Supplier. Read-only preflight confirmed the current BaoMart database collation is `SQL_Latin1_General_CP1_CI_AS`; the target should still explicitly guarantee semantics independent of database-wide collation. Proposed SQL Server implementation: apply `SQL_Latin1_General_CP1_CI_AS` as a column-level LotCode collation and create the unique index on the three columns; Service duplicate lookup must use matching comparison semantics. CI_AS affects comparison, not stored characters, so original casing is retained. Do not change database-wide collation.

## 11. Migration impact plan (chỉ lập kế hoạch)

Preflight database BaoMart đã được thực hiện bằng các truy vấn SELECT chỉ đọc ngày 2026-11-30. Không sửa migration cũ, tạo migration hoặc chạy database update trong lần preflight này.

1. **Baseline đã xác minh tại preflight ngày 2026-11-30:** source ban đầu có năm migration authentication-to-purchasing. Preflight trực tiếp Task 2C-03 xác nhận BaoMart có đúng hai migration auth đã áp dụng; năm migration nghiệp vụ/schema khi đó chưa được áp dụng. Sau preflight, migration `20261130100519_RemoveSupplierPayments` được scaffold thêm và cũng chưa áp dụng. `dbo.SupplierPayments` không tồn tại; không có dòng nào để đếm trong bảng không tồn tại và không có incoming FK. Không chạy migration. Môi trường khác phải preflight lại migration history, schema, backup/rollback và dữ liệu trước rollout.
   **Trình tự forward-only dự kiến:** mỗi môi trường cần preflight mới. Với môi trường cùng baseline, áp dụng các source migration còn pending theo thứ tự EmployeeProfile → Catalog → PurchasingReceivingInventory → `20261130092904_AddLotBasedInventorySchema` → `20261130092938_RequireProductUnitName` → `20261130100519_RemoveSupplierPayments`. Migration removal yêu cầu bảng đã được tạo bởi migration Purchasing trước đó và dừng nếu phát hiện rows/dependency. Không áp dụng các migration mới này cho tới khi generated SQL được duyệt và dữ liệu từng môi trường được kiểm tra. Không sửa migration cũ; nếu lịch sử khác baseline thì thiết kế migration tương thích riêng.
2. **Catalog/UnitName staged rollout:** `AddLotBasedInventorySchema` thêm `Categories.RequiresExpiryDate bit NOT NULL DEFAULT 0`, `Products.UnitName nvarchar(50) NULL`, và lot schema. Không backfill UnitName. Nếu Product rows đã tồn tại, cung cấp UnitName từ nguồn chính xác được chủ dự án duyệt; sau đó `RequireProductUnitName` kiểm tra không còn NULL/rỗng/space-padded trước khi `ALTER COLUMN ... NOT NULL`. Migration guard không gán default hoặc cập nhật dữ liệu; nếu thiếu mapping thì migration dừng và rollout phải chờ. Khi chạy app giữa hai giai đoạn, clients mới phải gửi UnitName; response trên Product lịch sử có thể còn NULL. Không đổi collation database-wide.
3. **Lot schema:** tạo InventoryLots với LotCode nvarchar(100), ExpiryDate và CreatedAt; thêm LotId vào ReceivingDetails, Inventory, StockMovements; tạo FK/index/check/unique mục tiêu. Bảo đảm CI uniqueness bằng collation riêng cho cột LotCode hoặc giải pháp SQL Server tương đương; Service check phải khớp database. Không bịa LotCode hoặc ExpiryDate cho lịch sử.
4. **Tồn lịch sử:** database BaoMart hiện không có Inventory/Receiving/Movement nên không có dữ liệu từ các bảng đó để backfill. Với môi trường có dữ liệu lịch sử, chỉ backfill từ nguồn tin cậy; nếu không khôi phục được Lot thật thì dừng và xin quyết định, không chia tồn thành Lot giả. Đối soát tổng Product = tổng Lot trước/sau cutover.
5. **Receiving changes:** đổi Receiving Status CHECK để thêm CANCELLED; thay unfiltered unique `Receivings(PurchaseId)` bằng filtered unique index `WHERE Status <> 'CANCELLED'`; kiểm tra có thể có nhiều/duplicate drafts cũ. Cho phép nhiều Lot allocation trên ReceivingDetail với unique `(ReceivingId, PurchaseLineId, LotId)`, ActualReceivedQuantity >= 0, Service aggregate <= OrderedQuantity. Cập nhật StockMovement unique key thành `(ReceivingId, LotId)` và duy trì source Receiving.
6. **SupplierPayments:** migration cũ `AddPurchasingReceivingInventory` vẫn tạo bảng và không được sửa. Migration `20261130100519_RemoveSupplierPayments` đặt guard giữ khóa bảng, đếm dữ liệu và chặn nếu có rows (51001), incoming FK (51002) hoặc dependency từ SQL module (51003) trước khi drop; 51000 nếu bảng không tồn tại. Task 2C-06C (được chủ dự án duyệt) sửa guard 51003: trước đó guard chặn cả check constraint của chính bảng (`CK_SupplierPayments_Amount_Positive`) nên luôn thất bại trên chuỗi migration chuẩn; nay loại trừ check constraint, default constraint và computed column thuộc chính `SupplierPayments`, còn view/procedure/function/trigger (kể cả trigger trên chính bảng) vẫn chặn. Bản sửa đã chạy thành công trên `BaoMart_IntegrationTest`. BaoMart hiện có migration đó pending và bảng không tồn tại; khi chạy chain, migration cũ tạo bảng rỗng rồi migration mới có thể bỏ bảng. Môi trường khác cần preflight; nếu guard báo dữ liệu/dependency, dừng rollout và giữ nguyên dữ liệu để chủ dự án quyết định.
7. **Triển khai/rollback:** thử trên bản sao dữ liệu; xác nhận FK, unique/check, expiry transition rules, cancellation roles/statuses, totals, LotId traceability, và concurrency race tests giữa cập nhật Category/Product với thay đổi tồn bằng SQL Server; chạy đối soát sau migration và diễn tập rollback trước rollout. Không chạy migration trong Batch tài liệu này.

**Kết quả trên database kiểm thử (Task 2C-06B → 2C-06D):** `BaoMart_IntegrationTest` (login hạn chế `BaoMartTestRunner`, không sysadmin, không truy cập `BaoMart`) được áp dụng đủ 10 migration qua test harness. Bảy migration đầu chạy ở 2C-06B; lần đầu `RemoveSupplierPayments` dừng ở guard 51003 và rollback trọn vẹn. Ba migration còn lại (`RemoveSupplierPayments` đã sửa, `AddReceivingLifecycle`, `AddReceivingLookupIndexes`) được áp dụng ngoài ý muốn trong Task 2C-06C do biến môi trường còn sót lại trong shell; trạng thái sau đó được kiểm tra chỉ đọc ở 2C-06D và khớp model snapshot. `BaoMart` không bị ảnh hưởng.

Rủi ro cho BaoMart theo preflight Task 2C-03: SupplierPayments không tồn tại và migration tạo bảng còn pending; khi triển khai chuỗi đầy đủ, migration tạo rồi drop bảng rỗng trong cùng tiến trình rollout. Các môi trường khác có thể có bảng, dữ liệu hoặc dependency riêng; migration guard sẽ dừng khi phát hiện dữ liệu/FK/module reference. Không xóa hoặc archive dữ liệu tự động.

Không còn `PENDING_CLARIFICATION` về quy tắc ngày cho Lot mới. Chi tiết migration vẫn phải review DDL collation riêng của LotCode và xác nhận dữ liệu ở từng môi trường trước khi áp dụng; không đổi collation database-wide.
