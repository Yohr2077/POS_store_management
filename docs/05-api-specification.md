# 05. Đặc tả API

## 1. Quy ước chung
- Base path đề xuất: `/api/v1`.
- JSON request/response dùng camelCase.
- Ngày giờ trao đổi theo ISO 8601; lưu UTC và hiển thị theo múi giờ cấu hình.
- API danh sách hỗ trợ `page`, `pageSize`, `search`, `sortBy`, `sortDirection`.
- Không nhận Entity Database trực tiếp; dùng Request/Response DTO.
- BaoMart là hệ thống nội bộ. Theo ADR-025, chỉ `POST /api/v1/auth/login` và `GET /api/v1/health` công khai, không cần JWT; tất cả API nghiệp vụ khác yêu cầu JWT hợp lệ. Không có API công khai dành cho khách hàng trong MVP.

## 2. Cấu trúc response đề xuất
Thành công:
```json
{
  "success": true,
  "data": {},
  "message": "Thành công"
}
```

Danh sách:
```json
{
  "success": true,
  "data": [],
  "pagination": {
    "page": 1,
    "pageSize": 20,
    "totalItems": 0,
    "totalPages": 0
  }
}
```

Lỗi:
```json
{
  "success": false,
  "message": "Dữ liệu không hợp lệ",
  "errors": {
    "fieldName": ["Thông báo lỗi"]
  },
  "traceId": "..."
}
```

Cấu trúc trên là đề xuất; cần thống nhất một response envelope xuyên suốt.

## 3. Nhóm endpoint đề xuất
| Module | Method | Endpoint | Mục đích |
|---|---|---|---|
| Auth | POST | `/auth/login` | Đăng nhập (public, không cần JWT) |
| Auth | POST | `/auth/refresh` | Không triển khai trong MVP; không sử dụng Refresh Token theo ADR-015 |
| Auth | GET | `/auth/me` | Thông tin tài khoản hiện tại |
| Health | GET | `/health` | Health check công khai mọi môi trường; chỉ trả trạng thái đơn giản, không tiết lộ thông tin nội bộ |
| Users | — | — | Không triển khai CRUD User chung; dùng các endpoint Employee/Account đã phân quyền bên dưới |
| Roles | — | — | Không có API tạo/sửa Role; chỉ gán bốn Role hệ thống cố định |
| Products | GET/POST | `/products` | Danh sách/tạo sản phẩm |
| Products | GET/PUT | `/products/{id}` | Chi tiết/cập nhật |
| Categories | GET/POST | `/categories` | Danh mục |
| Brands | GET/POST | `/brands` | Thương hiệu |
| Units | — | — | Product lưu trực tiếp `UnitName`; không có API quy đổi đơn vị |
| Customers | GET/POST | `/customers` | Khách hàng |
| Suppliers | GET/POST | `/suppliers` | Nhà cung cấp |
| Purchases | GET/POST | `/purchase-orders` | Danh sách/tạo đơn nhập |
| Purchases | POST | `/purchase-orders/{id}/receive` | Xác nhận nhận hàng |
| Inventory | GET | `/inventory` | Tồn hiện tại |
| Inventory | GET | `/inventory/movements` | Lịch sử biến động |
| Stocktakes | — | — | DEFERRED khỏi MVP; không có API hoặc bảng điều chỉnh/kiểm kê |
| POS | POST | `/orders/checkout` | Thanh toán/tạo đơn |
| Orders | GET | `/orders` | Danh sách đơn |
| Orders | GET | `/orders/{id}` | Chi tiết đơn |
| Orders | POST | `/orders/{id}/cancel` | Hủy đơn nếu đủ điều kiện |
| Payments | GET | `/orders/{id}/payments` | Thanh toán của đơn |
| Payments | POST | `/payments/{id}/verify` | Thu ngân xác nhận QR sau khi tự kiểm tra giao dịch ngân hàng |
| Returns | POST | `/returns` | Tạo yêu cầu trả hàng |
| Returns | POST | `/returns/{id}/approve` | Duyệt trả hàng |
| Returns | POST | `/returns/{id}/evidence` | Tải lên ảnh/bằng chứng trả hàng |
| Returns | POST | `/returns/{id}/refund` | Ghi nhận thực hiện hoàn tiền theo phân bổ đã tính |
| Cash | POST | `/cash-sessions/open` | Mở ca |
| Cash | POST | `/cash-sessions/{id}/close` | Đóng ca |
| Cash | POST | `/cash-sessions/{id}/transactions` | Thu/chi |
| Promotions | GET/POST | `/promotions` | Khuyến mãi |
| Reports | GET | `/reports/sales` | Báo cáo doanh thu |
| Reports | GET | `/reports/inventory` | Báo cáo tồn |
| Audit | — | — | AuditLog được hoãn trong MVP theo ADR-038 |

In hóa đơn dùng chức năng browser print trong MVP; không có API in riêng và không tích hợp SDK máy in nhiệt (ADR-013).

Các endpoint là hợp đồng dự thảo. Agent không được tạo toàn bộ endpoint nếu nghiệp vụ tương ứng còn TBD.

Theo TECH-020, API mở ca khi được triển khai phải bảo đảm tối đa một ca mở trên mỗi nhân viên kể cả khi có request đồng thời; phương thức concurrency cụ thể chưa được chốt. Theo TECH-021, đối soát chỉ trừ refund thực chi từ quỹ tiền mặt, không trừ refund QR/chuyển khoản bên ngoài.

### Employee và Account Management (Batch 2A)

Các endpoint nội bộ dưới đây dùng JWT và giữ error response `ProblemDetails` hiện tại. Chúng không thay đổi Login response, JWT claims hoặc fallback authorization.

| Method | Endpoint | Policy | Phạm vi |
|---|---|---|---|
| GET | `/api/v1/employees?page=&pageSize=` | `ManageEmployees` | Danh sách hồ sơ Employee, phân trang |
| GET | `/api/v1/employees/{id}` | `ManageEmployees` | Chi tiết hồ sơ Employee |
| POST | `/api/v1/employees` | `AdminOnly` | Tạo Employee và User cùng transaction |
| PUT | `/api/v1/employees/{id}` | `ManageEmployees` | Cập nhật `FullName`, `PhoneNumber` |
| PATCH | `/api/v1/employees/{id}/status` | `AdminOnly` | Kích hoạt/vô hiệu hóa Employee và User nguyên tử |
| GET | `/api/v1/accounts/{userId}` | `ManageAccounts` | Xem thông tin account gắn với Employee |
| PUT | `/api/v1/accounts/{userId}/email` | `ManageAccounts` | Đổi login Email theo ADR-017 |
| PUT | `/api/v1/accounts/{userId}/role` | `ManageAccounts` | Đổi một trong bốn Role cố định |
| PATCH | `/api/v1/accounts/{userId}/status` | `ManageAccounts` | Đổi trạng thái account và Employee nguyên tử |
| POST | `/api/v1/accounts/{userId}/password-reset` | `ManageAccounts` | ADMIN reset mật khẩu nhân viên khác |

Tạo Employee nhận `FullName`, `PhoneNumber`, `Email`, `Password`, `RoleCode`; không nhận `RoleId`. Role phải tồn tại, active và là system role. Employee response chỉ gồm `EmployeeId`, hồ sơ và trạng thái; account response không bao gồm PasswordHash. MANAGER chỉ sửa `FullName` và `PhoneNumber`. API reset không cho ADMIN reset tài khoản của chính mình và không yêu cầu đổi mật khẩu lần kế tiếp. Mọi thay đổi trạng thái đồng bộ `Employees.IsActive`/`Users.IsActive`. Không cho vô hiệu hóa hoặc hạ Role ADMIN cuối cùng còn hoạt động.

AuditLog bị hoãn trong MVP; các endpoint này không tạo AuditLogs hoặc logging thay thế.

### Category, Product và Supplier (Batch 2B)
Các endpoint dưới đây đã được triển khai với response DTO và `ProblemDetails`; schema nghiệp vụ được CONFIRMED theo ADR-039. Cần migration/implementation riêng cho các khác biệt hiện hữu đã ghi trong Database Design.

| Method | Endpoint | Policy | Phạm vi |
|---|---|---|---|
| GET | `/api/v1/categories?page=&pageSize=&search=&isActive=` | `ManageProducts` | Danh sách có tìm kiếm/phân trang |
| GET | `/api/v1/categories/{id}` | `ManageProducts` | Chi tiết, gồm Category inactive |
| POST | `/api/v1/categories` | `ManageProducts` | Tạo Category |
| PUT | `/api/v1/categories/{id}` | `ManageProducts` | Sửa tên/mô tả/RequiresExpiryDate; validate tồn kho khi đổi flag |
| PATCH | `/api/v1/categories/{id}/status` | `ManageProducts` | Kích hoạt/ngừng hoạt động |
| GET | `/api/v1/products?page=&pageSize=&search=&categoryId=&isActive=` | `ViewProducts` | Tìm SKU/tên, lọc Category, phân trang |
| GET | `/api/v1/products/{id}` | `ViewProducts` | Chi tiết Product |
| POST | `/api/v1/products` | `ManageProducts` | Tạo Product; Category phải active |
| PUT | `/api/v1/products/{id}` | `ManageProducts` | Cập nhật Product; validate lot khi đổi CategoryId |
| PATCH | `/api/v1/products/{id}/status` | `ManageProducts` | Kích hoạt/ngừng kinh doanh |
| GET | `/api/v1/suppliers?page=&pageSize=&search=&isActive=` | `ManagePurchasing` | Danh sách có tìm kiếm/phân trang |
| GET | `/api/v1/suppliers/{id}` | `ManagePurchasing` | Chi tiết Supplier |
| POST | `/api/v1/suppliers` | `ManageProducts` | Tạo Supplier |
| PUT | `/api/v1/suppliers/{id}` | `ManageProducts` | Cập nhật Supplier |
| PATCH | `/api/v1/suppliers/{id}/status` | `ManageProducts` | Kích hoạt/ngừng hợp tác |

List response dùng `{ items, page, pageSize, totalItems, totalPages }`. Contract Product yêu cầu `sku`, `barcode`, `name`, `description`, `categoryId`, `sellingPrice`, `unitName`; `unitName` required, tối đa 50 ký tự. Category dùng `name`, `description`, `requiresExpiryDate`; Supplier dùng `name`, `contactName`, `phoneNumber`, `email`, `address`. Theo contract, Backend phải trim khoảng trắng đầu/cuối; unique values so sánh không phân biệt hoa/thường; không uppercase SKU/Barcode. Service pre-check duplicate và database unique index đều bắt buộc. Barcode nullable/unique khi có giá trị bằng filtered unique index nếu được SQL Server hỗ trợ. Không có DELETE route; Category không được xóa vật lý và FK phải chặn xóa khi còn Product tham chiếu. Product read cho bốn Role theo policy `ViewProducts`; Category read/write chỉ ADMIN/MANAGER; Supplier read ADMIN/MANAGER/WAREHOUSE_STAFF, write ADMIN/MANAGER. Supplier không có công nợ hoặc thanh toán API.

Khi Category.RequiresExpiryDate false→true, Backend chỉ chấp nhận nếu mọi InventoryLot đang có tồn của Product trong Category có ExpiryDate không NULL; không tự suy đoán ngày cũ. true→false được phép, giữ ExpiryDate. Khi Product đổi CategoryId sang Category yêu cầu expiry, từ chối nếu Product có lot còn tồn với ExpiryDate NULL; đổi sang Category không yêu cầu expiry được phép, không xóa ngày cũ. Cả hai thao tác phải transactionally coordinate/serialize với receipt, sale, return hoặc thao tác khác làm đổi tồn để ngăn race; lỗi do lot không hợp lệ trả validation/conflict và không thay đổi Category/Product. Khi nhận Lot mới hoặc tái sử dụng Lot cho Category hiện yêu cầu expiry, ExpiryDate phải >= ngày hiện tại `Asia/Ho_Chi_Minh`; không còn pending clarification về quy tắc ngày này.

`PUT /api/v1/categories/{id}` phải nhận `requiresExpiryDate` kiểu boolean tường minh cùng `name`; nếu thay đổi chính sách làm xung đột với tồn hiện tại, Backend trả HTTP 409 `ProblemDetails`. Product PUT chỉ kiểm tra tồn khi `categoryId` thực sự thay đổi.

**UnitName implementation note (Task 2C-01):** Product POST và PUT yêu cầu `unitName`; Backend trim hai đầu, từ chối giá trị rỗng sau trim hoặc dài hơn 50 ký tự sau trim, và giữ nguyên casing. Response có trường `unitName`. Trong rollout nhiều giai đoạn, dữ liệu Product lịch sử có thể còn NULL sau migration nullable đầu tiên; phải hoàn tất backfill từ nguồn được chủ dự án duyệt trước migration chuyển NOT NULL.

Product inactive và Supplier inactive cần bị từ chối tại API checkout/nhập hàng tương ứng; các API giao dịch đó chưa thuộc Batch 2B.

Trong các endpoint được triển khai ở MVP, trừ hai endpoint công khai được nêu rõ ở mục 1 và trong bảng trên, mọi endpoint khác yêu cầu JWT hợp lệ. Endpoint quản lý hồ sơ khách hàng (nếu được triển khai theo nghiệp vụ) là API nội bộ và yêu cầu JWT; không xây dựng API công khai dành cho khách hàng.

Đăng xuất trong MVP chỉ xử lý phía Frontend theo ADR-023: xóa Access Token và trạng thái người dùng, sau đó điều hướng về Login. Không gọi API logout/thu hồi Token; Access Token đã cấp vẫn hợp lệ đến khi hết hạn (tối đa 30 phút). Không triển khai token blacklist hoặc cơ chế thu hồi Token.

Theo ADR-024, Frontend lưu Access Token trong `sessionStorage`, không dùng `localStorage`. Token tồn tại khi tải lại trong cùng tab; khi đóng tab/cửa sổ, dữ liệu phiên được xóa. Frontend không tự động gia hạn Token.

### Purchase, Receiving và Inventory (Batch 2C)
Các routes dưới đây là hợp đồng Batch 2C; chúng thay thế các routes Purchase dự thảo `/purchase-orders` và `/purchase-orders/{id}/receive` ở bảng tổng quát phía trên. Mọi route yêu cầu JWT và dùng `ProblemDetails`.

| Method | Endpoint | Policy | Phạm vi |
|---|---|---|---|
| GET | `/api/v1/purchases?page=&pageSize=&search=&status=` | `ManagePurchasing` | Danh sách Purchase |
| GET | `/api/v1/purchases/{id}` | `ManagePurchasing` | Chi tiết gồm lines; không có SupplierPayments trong MVP |
| POST | `/api/v1/purchases` | `ManagePurchasing` | Tạo Purchase DRAFT |
| PUT | `/api/v1/purchases/{id}` | `ManagePurchasing` | Sửa Purchase DRAFT |
| PATCH | `/api/v1/purchases/{id}/status` | `ConfirmReceiving` | Hủy Purchase DRAFT |
| POST | `/api/v1/purchases/{id}/receiving` | `ManagePurchasing` | Tạo Receiving DRAFT từ các allocation Lot nếu Purchase DRAFT và không còn Receiving chưa CANCELLED |
| GET | `/api/v1/receivings?page=&pageSize=&status=` | `ManagePurchasing` | Danh sách receiving |
| GET | `/api/v1/receivings/{id}` | `ManagePurchasing` | Chi tiết và dòng thực nhận |
| PUT | `/api/v1/receivings/{id}` | `ManagePurchasing` | Thay các allocation Lot/số lượng của Receiving DRAFT |
| POST | `/api/v1/receivings/{id}/cancel-draft` | `ManagePurchasing` | ADMIN/MANAGER/WAREHOUSE_STAFF hủy Receiving DRAFT để làm lại; Purchase vẫn DRAFT. Không cho hủy CONFIRMED |
| POST | `/api/v1/receivings/{id}/cancel-zero-receipt` | `ConfirmReceiving` | ADMIN/MANAGER hủy toàn bộ khi tổng nhận bằng 0; Receiving và Purchase cùng CANCELLED |
| POST | `/api/v1/receivings/{id}/confirm` | `ConfirmReceiving` | ADMIN/MANAGER xác nhận; không phụ thuộc thanh toán nhà cung cấp |
| GET | `/api/v1/inventory?page=&pageSize=&search=` | `ViewInventoryReports` | Tồn theo Product (tổng) kèm `lots[]` số dư từng Lot |
| GET | `/api/v1/inventory/{productId}` | `ViewInventoryReports` | Tồn của Product (tổng) kèm `lots[]` |
| GET | `/api/v1/inventory/transactions?page=&pageSize=&productId=&receivingId=` | `ViewInventoryReports` | Lịch sử StockMovement, có `lotId`, `lotCode`, `expiryDate` |
| GET | `/api/v1/inventory/transactions/{id}` | `ViewInventoryReports` | Chi tiết movement, nguồn Receiving và Lot |

Policy trên khớp attribute `[Authorize]` trong `PurchasesController`, `ReceivingsController`, `InventoryController` (đối chiếu Task 2C-07). Không có endpoint SupplierPayments, Inventory Adjustment hoặc stocktake.

Purchase create/update nhận SupplierId và danh sách `{ productId, orderedQuantity, unitCost }` (transport field hiện tên `unitCost`); Backend tính line/total amount. Supplier/Product phải active khi lập mới. Dùng VND, money `decimal(18,2)`, quantity `decimal(18,3)`. LineTotal = Quantity × UnitPrice; làm tròn từng dòng đến 2 chữ số với `MidpointRounding.AwayFromZero`, sau đó cộng các LineTotal đã làm tròn. Không có request/API/schema SupplierPayments trong MVP; xác nhận Receiving không có payment gate theo TECH-015.

POST tạo và PUT cập nhật Receiving DRAFT nhận body `lines`, mỗi allocation có `{ purchaseLineId, actualReceivedQuantity, lotCode, expiryDate }` (`expiryDate` là chuỗi date hoặc `null`). Một PurchaseLine có thể xuất hiện ở nhiều allocation Lot. `purchaseLineId` là định danh dòng Purchase theo contract hiện tại; không nhận `productId`, `supplierId` hay `lotId` từ Frontend. Backend xác định ProductId từ PurchaseLine, SupplierId từ Purchase, rồi tự tìm/tạo InventoryLot; ReceivingDetail lưu LotId.

Backend trim LotCode trước khi tìm/tạo nhưng giữ nguyên casing nếu tạo Lot mới. Tìm theo `(ProductId, SupplierId, LotCode)` không phân biệt hoa/thường; cùng mã khác Product/Supplier là Lot khác. LotCode rỗng hoặc chỉ có khoảng trắng bị từ chối. Lot đã tồn tại được tái sử dụng nếu ExpiryDate request bằng giá trị đã lưu; nếu khác (kể cả NULL khác ngày) trả conflict, không sửa ExpiryDate cũ. Category.RequiresExpiryDate hiện tại quyết định ExpiryDate: bắt buộc và >= ngày hiện tại theo `Asia/Ho_Chi_Minh` nếu true; có thể NULL nếu false. Backend kiểm tra ngày bằng ngày địa phương của cửa hàng, không dựa vào timezone của trình duyệt. Tạo Lot và cập nhật Receiving DRAFT phải cùng transaction; unique index database cùng xử lý race, sau unique conflict Backend đọc lại Lot thắng race và xác minh ExpiryDate. Đã triển khai (Task 2C-04): Lot mới được lưu trong transaction hiện tại; chỉ lỗi 2601/2627 của `IX_InventoryLots_ProductId_SupplierId_LotCode` được coi là thua race; đọc lại một lần, tái sử dụng nếu ExpiryDate giống, 409 nếu khác; không tìm thấy hoặc lỗi khác thì ném lại lỗi gốc (500). Không retry. Hành vi đã kiểm chứng trên SQL Server ở Task 2C-06F (TC-01).

Response của Receiving (`ReceivingResponse`) gồm `receivingId`, `purchaseId`, `supplierName`, `status`, `lines[]`, `createdAt`, `createdBy`, `confirmedAt`, `confirmedBy`; mỗi line có `receivingLineId`, `purchaseLineId`, `productId`, `productName`, `sku`, `orderedQuantity`, `actualReceivedQuantity`, `lotCode`, `expiryDate`. Allocation có số lượng 0 được chấp nhận trong request nhưng không lưu thành ReceivingDetail.

*Chênh lệch implementation đang chờ quyết định:* code hiện từ chối mọi ExpiryDate khác NULL nhỏ hơn ngày hiện tại (400 khi tạo/sửa draft, kể cả khi tái sử dụng Lot đã có; 409 `LotExpiryDatePassed` khi confirm), không phụ thuộc Category.RequiresExpiryDate. Quy tắc đã duyệt chỉ quy định trường hợp Category yêu cầu expiry; xem `04-database-design.md`.

Từng allocation phải không âm; tổng allocations của một PurchaseOrderDetail trên Receiving không vượt OrderedQuantity. Backend Service phải validate cả khi cập nhật lẫn confirm. Tổng thực nhận phải lớn hơn 0 để CONFIRM. Nếu tổng bằng 0 và người dùng hủy toàn bộ việc nhận, thao tác atomically chuyển Receiving và Purchase thành CANCELLED mà không ghi Inventory/StockMovement. Đây khác với hủy draft để làm lại: Receiving thành CANCELLED, Purchase vẫn DRAFT, và có thể tạo Receiving DRAFT mới. Không tạo draft mới khi Purchase RECEIVED/CANCELLED; Receiving CONFIRMED không được hủy qua hành động cancel draft. Tối đa một Receiving CONFIRMED cho mỗi Purchase.

API trả lỗi validation nếu allocation âm, thiếu LotCode, ExpiryDate thiếu/quá hạn theo quy tắc trên hoặc tổng phân bổ vượt OrderedQuantity; không dựa vào validation Frontend. Không dùng `Product.TrackExpiry`. LotCode là `nvarchar(100) NOT NULL`, trim đầu/cuối, lưu đúng casing; duplicate check ở Service và unique database key theo ProductId + SupplierId + LotCode so sánh không phân biệt hoa/thường. `LOT001`, `Lot001`, `lot001` là cùng Lot trong một Product/Supplier. Cột `InventoryLots.LotCode` dùng collation cấp cột `SQL_Latin1_General_CP1_CI_AS` (đã triển khai và đọc lại trên `BaoMart_IntegrationTest`); không đổi collation database-wide.

Inventory (Task 2C-05): `GET /api/v1/inventory` và `GET /api/v1/inventory/{productId}` trả `quantityOnHand` là tổng các dòng Inventory của Product và `lots[]` gồm `{ lotId, lotCode, expiryDate, supplierId, quantityOnHand, updatedAt }` cho từng lot (`lotId`/`lotCode` null chỉ với dòng legacy chưa có lot). Danh sách chỉ gồm Product đã có dòng Inventory, mỗi Product một phần tử. `GET /inventory/transactions` và `/transactions/{id}` trả thêm `lotId`, `lotCode`, `expiryDate`. Mỗi Product dùng một `UnitName nvarchar(50) NOT NULL` cho Purchase/Receiving/Inventory/Sales; không hỗ trợ quy đổi.

ADR-040 đã CONFIRMED: Purchase statuses là `DRAFT`, `RECEIVED`, `CANCELLED`; Receiving statuses là `DRAFT`, `CONFIRMED`, `CANCELLED`; không có `PARTIALLY_RECEIVED`. Hủy Receiving DRAFT để làm lại dùng `ManagePurchasing` (ADMIN/MANAGER/WAREHOUSE_STAFF), Purchase giữ DRAFT. Hủy cả hai do zero receipt dùng `ConfirmReceiving` (ADMIN/MANAGER). Không sửa/hủy Receiving CONFIRMED; hai thao tác hủy không tạo Inventory/StockMovement. Không có payment endpoints trong hợp đồng MVP. Inventory read dùng `ViewInventoryReports` (ADMIN/MANAGER/WAREHOUSE_STAFF); CASHIER chỉ xem tồn qua luồng POS tương lai. Inventory Adjustment và stocktake DEFERRED: không có API hoặc bảng trong MVP.

**Supplier payment (Task 2C-03):** không có `POST /api/v1/purchases/{id}/payments`; Purchase list/detail response chỉ có TotalAmount và thông tin Purchase/lines/Receiving, không có payment records, AmountPaid hoặc AmountOutstanding. Tạo/sửa/xem Purchase và xác nhận Receiving không cần SupplierPayment. Các route Purchase còn lại và authorization không đổi. Migration lịch sử vẫn nhắc/tạo bảng này để bảo toàn chain; migration forward-only mới loại bảng khỏi schema target sau khi precondition an toàn pass. Điều này không liên quan tới Payment/Refund của POS.

**Xác nhận Receiving theo Lot (Task 2C-05):** `POST /receivings/{id}/confirm` chạy trong một transaction Serializable: cộng số lượng vào đúng một dòng Inventory cho mỗi Lot (tạo mới nếu chưa có, cộng dồn nếu đã có), ghi một StockMovement dương cho mỗi Lot (`ReceivingId`, `LotId`, `ProductId`), rồi chuyển Receiving CONFIRMED và Purchase RECEIVED. Lỗi bất kỳ rollback toàn bộ. Quy ước lỗi: input không hợp lệ ngay trong request tạo/sửa draft (thiếu/rỗng LotCode, số lượng âm hoặc vượt OrderedQuantity, PurchaseLine ngoài Purchase, ExpiryDate thiếu khi Category yêu cầu hoặc đã qua ngày) trả 400. Điều kiện nghiệp vụ thay đổi sau khi draft được chấp nhận trả 409 ProblemDetails khi confirm: Category bật RequiresExpiryDate làm Lot không có ExpiryDate (`ExpiryPolicyChanged`), Lot đã quá hạn tại ngày confirm (`LotExpiryDatePassed`), ánh xạ Product→Category đổi trong lúc xử lý (cũng áp dụng cho create/update), tồn sau khi cộng vượt giới hạn decimal(18,3), Receiving đã CONFIRMED/CANCELLED hoặc Purchase không còn DRAFT, tổng nhận bằng 0 (phải dùng cancel-zero-receipt). Không có StockMovement cho hủy draft hoặc zero receipt. Hai guard tạm của 2C-02/2C-04 (409 cho Category yêu cầu expiry, 409 khi Inventory đã có LotId) đã được gỡ.

**Concurrency (Task 2C-06E/2C-06F):** create/update/confirm tuân theo giao thức khóa ở `04-database-design.md` mục "Giao thức khóa SQL Server". Concurrency token `Version` hoặc vi phạm unique khi lưu trả 409. SQL Server deadlock (1205) không được nuốt và không retry tự động: request bị chọn làm victim nhận 500 ProblemDetails chung, transaction đã rollback trọn vẹn và có thể gửi lại. Sau 2C-06E, các kịch bản đồng thời đã kiểm thử không phát sinh 1205.

### Login Response theo ADR-015

API `POST /api/v1/auth/login` trả Login Response DTO trực tiếp trong HTTP response body, không bọc trong `{ success, data, message }`. Đây là ngoại lệ riêng của API đăng nhập; cấu trúc response envelope đề xuất ở mục 2 vẫn giữ nguyên cho các API khác cho đến khi có quyết định riêng.

Endpoint này được triển khai tại `POST /api/v1/auth/login`. Login là public theo ADR-025. JWT authentication và fallback authorization policy được triển khai trong Task 1.50; các API khác mặc định yêu cầu JWT hợp lệ.

Request:
```json
{
  "email": "cashier@example.com",
  "password": "<password>"
}
```

- `email`: bắt buộc, định dạng Email, tối đa 254 ký tự; Backend trim và lowercase invariant trước khi truy vấn.
- `password`: bắt buộc; Backend chuyển nguyên văn sang PasswordHasher, không trim hoặc biến đổi.

```json
{
  "accessToken": "<access-token>",
  "tokenType": "Bearer",
  "expiresIn": 1800,
  "user": {
    "email": "<user-email>"
  }
}
```

- `accessToken`: bắt buộc, chuỗi.
- `tokenType`: bắt buộc, chuỗi; giá trị `Bearer`.
- `expiresIn`: bắt buộc, số nguyên có giá trị `1800`, tương ứng thời hạn Access Token 30 phút theo ADR-022.
- JWT claim `exp` phải là thời điểm phát hành token cộng 30 phút. Khi token hết hạn, nhân viên phải đăng nhập lại; MVP không cấp Refresh Token.
- `user`: bắt buộc; hiện chỉ gồm `email`.
- Không trả `refreshToken` trong MVP.
- `400 Bad Request`: request validation trả `ValidationProblemDetails`.
- `401 Unauthorized`: `ProblemDetails` có tiêu đề chung `Invalid email or password.` cho Email không tồn tại, mật khẩu sai hoặc tài khoản không active.
- `500 Internal Server Error`: trả `ProblemDetails` chung cùng `traceId`; không trả exception detail hoặc stack trace. Log chỉ ghi trace ID và loại exception, không ghi exception detail hay thông tin đăng nhập.

### JWT Claims theo ADR-028

- `sub` chứa UserId dạng GUID và là định danh tài khoản chính cho Backend; không dùng Email làm định danh chính.
- `email` chứa Email của User.
- `iat` là thời điểm phát hành; `exp` là thời điểm hết hạn.
- `iss` chứa giá trị cố định `BaoMart`; `aud` chứa giá trị cố định `BaoMart.Web` theo ADR-029. Backend dùng thống nhất các giá trị này khi phát hành và xác minh JWT.
- Đây là định danh logic, không phụ thuộc localhost, IP hoặc tên miền triển khai.
- Không đưa `PasswordHash` hoặc dữ liệu nhạy cảm không cần thiết vào JWT.

## 4. Checkout API
Đề xuất:
- `POST /api/v1/orders/checkout`
- Header: `Idempotency-Key: <unique-value>`
- Request chỉ gửi ProductId/VariantId, quantity, customerId, mã coupon và thông tin thanh toán cần thiết.
- Không tin `unitPrice`, `discountAmount`, `totalAmount` do Frontend gửi.
- Backend tự tải giá, kiểm tra khuyến mãi, tồn kho, quyền và ca thu ngân.
- Request cho phép danh sách nhiều khoản thanh toán; mỗi khoản gồm phương thức (CASH hoặc BANK_TRANSFER_QR), số tiền và mã tham chiếu nếu có.
- Backend kiểm tra tổng các khoản thanh toán đã xác nhận bằng số tiền phải thu; không có trạng thái bán chịu.
- Với QR chuyển khoản, khoản thanh toán ở trạng thái chờ xác minh cho đến khi thu ngân tự kiểm tra giao dịch ngân hàng và xác nhận thủ công. API xác nhận phải ghi `VerifiedBy` và `VerifiedAt`; AuditLog được hoãn khỏi MVP theo ADR-038. Không tích hợp xác minh tự động qua API ngân hàng trong phạm vi hiện tại.
- Response trả OrderCode, trạng thái, tổng tiền, tiền đã thu và chi tiết từng phương thức thanh toán.

## 5. API trả hàng, bằng chứng và hoàn tiền
- Khi tạo yêu cầu trả do `STORE_FAULT`, API phải yêu cầu ít nhất một tệp bằng chứng; thiếu bằng chứng trả lỗi validation.
- Backend kiểm tra thời hạn 72 giờ từ thời điểm mua của đơn gốc đến thời điểm yêu cầu trả, không dựa trên ngày lịch do Frontend tính.
- Yêu cầu trả `CHANGE_OF_MIND` phải có hóa đơn, xác nhận hàng chưa sử dụng và được tạo trong ngày mua; không áp dụng bắt buộc ảnh bằng chứng của lỗi cửa hàng cho nhóm lý do này.
- Khi tính hoàn tiền, Backend dựa trên số tiền thực thu và các Payment gốc. Với đơn có nhiều phương thức, chia số tiền hoàn theo tỷ lệ số tiền từng Payment gốc trên tổng tiền đã thanh toán; làm tròn tập trung ở Backend và bảo đảm tổng các dòng hoàn khớp chính xác số tiền được duyệt.
- Mỗi dòng hoàn phải tham chiếu `OriginalPaymentId`, do đó giữ nguyên phương thức ban đầu. Không tự động chuyển đổi tiền mặt thành QR hoặc ngược lại.
- Không giả định có API chuyển khoản hoàn tự động; cách thực thi giao dịch hoàn QR cần được đặc tả riêng. API phải lưu trạng thái, người xử lý, thời điểm và mã tham chiếu nếu có.

## 6. Validation và HTTP status
- 200: truy vấn/cập nhật thành công.
- 201: tạo tài nguyên thành công.
- 400: dữ liệu đầu vào không hợp lệ.
- 401: chưa xác thực hoặc token không hợp lệ.
- 403: không đủ quyền.
- 404: không tìm thấy.
- 409: xung đột trạng thái/tồn kho/idempotency.
- 422: quy tắc nghiệp vụ không thỏa (nếu dự án chọn dùng).
- 500: lỗi hệ thống; không trả stack trace cho client.

## 7. Bảo mật API
- Dùng HTTPS ngoài môi trường local.
- Kiểm tra quyền ở Backend bằng policy/permission.
- Validate tất cả input.
- Không ghi password, access token, refresh token vào log.
- Giới hạn kích thước upload và kiểm tra loại file.
- MVP không áp dụng Rate Limit cho API đăng nhập theo ADR-020.
- Không trả thông tin nội bộ trong lỗi production.

### Cấu hình và xác thực JWT

Các yêu cầu đã được chấp nhận:

- JWT Access Token được ký bằng HS256 (HMAC-SHA256) theo ADR-027. Backend dùng cùng Signing Key để ký và xác minh, đồng thời chỉ chấp nhận thuật toán đã cấu hình; từ chối thuật toán khác.
- Claim `iss` phải là `BaoMart`; claim `aud` phải là `BaoMart.Web`. Backend dùng thống nhất các giá trị này khi phát hành và xác minh theo ADR-029.
- Token phát hành có các claim `sub` (UserId dạng GUID), `email`, `iat`, `exp`, `iss` và `aud` theo ADR-028. `sub` là định danh tài khoản chính; không đưa PasswordHash hoặc dữ liệu nhạy cảm không cần thiết vào token.
- Access Token hết hạn sau 30 phút; `exp` là thời điểm phát hành cộng 30 phút và Login Response trả `expiresIn: 1800` theo ADR-022.
- Không có Refresh Token trong MVP. Khi Access Token hết hạn, nhân viên phải đăng nhập lại. Token đã cấp vẫn hợp lệ đến hết hạn khi tài khoản bị vô hiệu hóa theo ADR-021.
- Signing Key được cấu hình dưới key `Jwt:SigningKey`; Development dùng ASP.NET Core User Secrets và Production dùng Environment Variable `Jwt__SigningKey` theo ADR-030. Không lưu khóa trong `appsettings.json`, Git, Frontend hoặc hardcode trong source code; không ghi giá trị khóa vào log.
- Signing Key được sinh bằng CSPRNG, tối thiểu 32 byte và lưu Base64. Backend decode thành byte array trước khi ký/xác minh. Backend fail-fast khi cấu hình thiếu, Base64 không hợp lệ hoặc dữ liệu giải mã ngắn hơn 32 byte; không ghi giá trị key trong thông báo lỗi/log. Không tạo khóa thật hoặc ghi secret mẫu có thể bị hiểu nhầm là khóa sử dụng được (ADR-031).
- Clock Skew là 0 giây (`TimeSpan.Zero`); không cho dung sai sau `exp`. Backend cần giờ hệ thống ổn định, với kiểm thử token trước, tại và sau hạn (ADR-032).
- Khi xoay Signing Key, Backend chuyển ngay sang khóa mới và chỉ xác minh bằng khóa hiện tại. Mọi token ký bằng khóa cũ mất hiệu lực và người dùng phải đăng nhập lại; nếu khóa bị lộ thì thay ngay và triển khai cấu hình mới. MVP không dùng multi-key, blacklist hoặc Refresh Token (ADR-033).
- Chính sách ADR-033 không thay đổi quy tắc thông thường của ADR-021 (vô hiệu hóa tài khoản không tự thu hồi token), ADR-022 (thời hạn token 30 phút) hoặc ADR-023 (logout chỉ xóa token phía Frontend). Việc thay khóa làm token cũ không xác minh được dù chưa đến `exp`.

Backend phải tự xác minh JWT trên mọi API nghiệp vụ được bảo vệ; không dựa vào ProtectedRoute hoặc kiểm tra phía Frontend. Quá trình xác thực phải kiểm tra chữ ký bằng Signing Key, thuật toán HS256, Issuer, Audience và thời hạn token (`exp`). Chỉ `POST /api/v1/auth/login` và `GET /api/v1/health` là public theo ADR-025; các API khác yêu cầu JWT hợp lệ. Token thiếu, sai định dạng/chữ ký/thuật toán/Issuer/Audience hoặc hết hạn phải bị từ chối với HTTP 401. Người dùng đã xác thực nhưng không đủ quyền nhận HTTP 403.

**Trạng thái hiện tại:** JWT Bearer authentication đã được đăng ký bằng validation parameters dùng chung với token service; `UseAuthentication()` chạy trước `UseAuthorization()`. Fallback authorization policy yêu cầu người dùng xác thực trên mọi endpoint chưa được đánh dấu public. Chỉ Login và Health có `AllowAnonymous`. JWT validation kiểm tra chữ ký, HS256, issuer, audience, lifetime và `ClockSkew = 0`; xác minh `sub` là GUID cùng `email` và `iat` bắt buộc, đồng thời từ chối các claim ngoài bộ claim token đã thống nhất. Các API nghiệp vụ được triển khai sau này sẽ được bảo vệ mặc định.

Chi tiết các quyết định Signing Key, format/validation, Clock Skew và rotation được ghi nhận tại ADR-030–033 trong Decision Log. Các đề xuất trước đó đã được chốt; không còn để các mục này ở trạng thái TBD.

## 8. Tài liệu API chính thức
Khi triển khai, bật OpenAPI/Swagger và cập nhật schema theo DTO thực tế. Mọi thay đổi breaking change phải cập nhật tài liệu trước hoặc cùng lúc với code.

## 9. Quét mã vạch bằng camera
- Frontend xin quyền camera trên thiết bị.
- Khi giải mã được barcode, gọi API tra cứu sản phẩm theo barcode, ví dụ `GET /api/v1/products/by-barcode/{barcode}`.
- Nếu camera không khả dụng/quyền bị từ chối, cho phép tìm kiếm thủ công.
- API tra cứu phải trả trạng thái sản phẩm và thông tin cần thiết cho POS; giá/tồn kho vẫn được Backend xác thực lại khi checkout.
