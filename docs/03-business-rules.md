# 03. Quy tắc nghiệp vụ (Business Rules)

> Các quy tắc có nhãn **Đề xuất/TBD** phải được chủ dự án duyệt trước khi coi là chính thức.

## 1. Sản phẩm và giá
- BR-PROD-001: SKU phải duy nhất trong phạm vi hệ thống.
- BR-PROD-002: Mã vạch, nếu có, không được trùng với sản phẩm/biến thể khác.
- BR-PROD-003: Sản phẩm đã phát sinh đơn hàng hoặc nhập hàng không được xóa cứng; chuyển sang ngừng kinh doanh.
- BR-PROD-004: Giá bán và giá nhập không âm.
- BR-PROD-005 (CONFIRMED, ADR-039): Mỗi Product lưu một `UnitName nvarchar(50) NOT NULL`; nhập hàng, tồn kho và bán hàng dùng cùng đơn vị. Không hỗ trợ nhiều đơn vị hoặc quy đổi thùng/lốc/lon; không tạo `UnitConversions`.
- BR-PROD-007 (CONFIRMED, ADR-039): Catalog text được trim khoảng trắng đầu/cuối trước khi lưu. Các trường có unique constraint so sánh không phân biệt hoa/thường. Không tự động uppercase SKU hoặc Barcode; database giữ unique index và Service kiểm tra duplicate để trả lỗi phù hợp.
- BR-PROD-006: Tên, SKU, đơn giá và giá vốn tại thời điểm bán phải được chụp snapshot vào chi tiết đơn để lịch sử không đổi khi thông tin sản phẩm thay đổi.

## 2. Tiền và làm tròn
- BR-MONEY-001: Dùng VND; lưu tiền `decimal(18,2)` và số lượng `decimal(18,3)`.
- BR-MONEY-002: Lưu tiền bằng kiểu decimal chính xác, không dùng float/double.
- BR-MONEY-003: Với Purchase, `LineTotal = Quantity × UnitPrice`; Backend làm tròn từng dòng đến 2 chữ số bằng `MidpointRounding.AwayFromZero`, sau đó cộng các LineTotal đã làm tròn để tính Purchase Total.
- BR-MONEY-004: Quy tắc làm tròn Purchase đã được xác nhận. Frontend chỉ định dạng hiển thị; không tự thêm discount/tax/fee.
- BR-MONEY-005: Không tin số tiền tổng do Frontend gửi; Backend tự tính lại từ dữ liệu hiện hành.

## 3. Đơn bán và checkout
- BR-SALE-001: Checkout phải xác thực người dùng, quyền, trạng thái ca và dữ liệu giỏ hàng.
- BR-SALE-002: Backend tải lại giá, khuyến mãi và tồn kho; không tin giá/giảm giá từ client.
- BR-SALE-003: Tổng đơn = tổng dòng hàng sau điều chỉnh hợp lệ + phí hợp lệ - giảm giá hợp lệ.
- BR-SALE-004: Không cho bán vượt tồn khả dụng, trừ khi chính sách cho phép bán âm được duyệt.
- BR-SALE-005: Tạo Order, OrderDetails, Payment, cập nhật Inventory và StockMovement trong cùng transaction.
- BR-SALE-006: Nếu bất kỳ bước nào thất bại, rollback toàn bộ transaction.
- BR-SALE-007: Checkout cần idempotency key để chống tạo đơn trùng do retry/double click.
- BR-SALE-008: Đơn đã hoàn tất không được sửa trực tiếp; dùng nghiệp vụ hủy/trả hàng có kiểm soát.
- BR-SALE-009: Thứ tự xử lý đồng thời phải ngăn hai checkout cùng bán vượt tồn; dùng concurrency token hoặc cập nhật có điều kiện.
- BR-SALE-010: Không hỗ trợ bán chịu/công nợ khách hàng; đơn phải được thanh toán đủ trước khi hoàn tất.
- BR-SALE-011: Một đơn có thể được thanh toán kết hợp bằng tiền mặt và chuyển khoản QR; tổng các khoản thanh toán thành công phải bằng tổng tiền phải thu.
- BR-SALE-012: Mỗi phương thức thanh toán phải có bản ghi riêng để đối soát; không gộp hai phương thức thành một khoản không phân biệt.

## 4. Tồn kho
- BR-INV-001: `Inventory` là số dư tồn hiện tại; `StockMovements` là lịch sử biến động.
- BR-INV-002: Mọi thay đổi số dư phải có StockMovement tương ứng.
- BR-INV-003: Không cập nhật tồn trực tiếp từ giao diện hoặc bỏ qua Service nghiệp vụ.
- BR-INV-004: Nhập hàng đã xác nhận làm tăng tồn.
- BR-INV-005: Đơn bán hoàn tất làm giảm tồn.
- BR-INV-006: Trả hàng chỉ tăng tồn nếu hàng được đánh giá có thể nhập lại.
- BR-INV-007: Inventory Adjustment và stocktake được DEFERRED khỏi MVP; không có API hoặc bảng Adjustment. Không được mô tả điều chỉnh tồn như chức năng đã triển khai.
- BR-INV-008: Tồn khả dụng có thể khác tồn thực tế nếu có hàng giữ chỗ; cơ chế giữ chỗ hiện là TBD.
- BR-INV-009: Không xóa lịch sử biến động kho đã phát sinh.
- BR-INV-010 (CONFIRMED, TECH-017): Lưu dữ liệu lot/batch và expiry trong luồng nhập. Frontend gửi `PurchaseLineId`, `ActualReceivedQuantity`, `LotCode`, `ExpiryDate`; Backend tự suy ra ProductId từ PurchaseLine và SupplierId từ Purchase rồi tìm/tạo Lot. Khi Category hiện tại yêu cầu expiry, ExpiryDate bắt buộc và phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`; nullable nếu không yêu cầu. Tồn phải truy xuất được theo lô và tổng theo Product; StockMovement phải truy xuất được LotId. Cảnh báo nâng cao và FIFO/FEFO được DEFERRED.
- BR-INV-011 (CONFIRMED): Không dùng `Product.TrackExpiry`; chính sách expiry được kế thừa từ Category hiện tại.
- BR-INV-012 (CONFIRMED): `InventoryLots` unique theo `(ProductId, SupplierId, LotCode)`, so sánh không phân biệt hoa/thường. LotCode `nvarchar(100) NOT NULL`, trim đầu/cuối, lưu đúng casing. Khi tìm thấy Lot cùng khóa, giữ casing và ExpiryDate đã lưu; không sửa ExpiryDate qua Receiving.
- BR-INV-018 (CONFIRMED): Khi Category.RequiresExpiryDate đổi false→true, chỉ cho phép nếu mọi InventoryLot đang có tồn của Product thuộc Category có ExpiryDate không NULL. Không tự điền/suy đoán ExpiryDate cho dữ liệu cũ. true→false được phép và giữ ngày đã lưu. Quy tắc ngày hiện tại theo `Asia/Ho_Chi_Minh` áp dụng cho lot mới được nhận khi Category yêu cầu expiry.
- BR-INV-019 (CONFIRMED): Chuyển Product sang Category yêu cầu expiry bị chặn nếu Product có InventoryLot còn tồn với ExpiryDate NULL. Chuyển sang Category không yêu cầu expiry được phép và không xóa ExpiryDate đã lưu.
- BR-INV-020 (CONFIRMED): Backend phải validate các thay đổi Category.RequiresExpiryDate và Product.CategoryId trong transaction/concurrency protocol phối hợp với các thao tác nhập/xuất/tồn kho, tránh race tạo trạng thái không hợp lệ.
- BR-INV-020 (implementation, Task 2C-05 → 2C-06E): Receiving create/update/confirm khóa Category ngay sau khóa Purchase/Receiving và trước mọi truy vấn đọc bảng con, rồi đọc lại ánh xạ Product→Category trong transaction; ProductService khóa cả Category hiện tại và Category đích. Thứ tự không đảo với CategoryService/ProductService (Category → Product/Inventory). Ánh xạ thay đổi trong lúc xử lý trả 409; Category bật RequiresExpiryDate sau khi tạo draft làm confirm trả 409, còn input sai ngay trong request tạo/sửa draft trả 400. Giao thức khóa đầy đủ, bao gồm điều kiện bắt buộc cho writer mới, ở `04-database-design.md` mục "Giao thức khóa SQL Server". Đây là chi tiết triển khai, không phải thay đổi nghiệp vụ.
- BR-INV-021 (CONFIRMED, TECH-017): Không tạo LotCode hoặc ExpiryDate giả cho dữ liệu lịch sử; nếu không khôi phục được Lot thật thì dừng và chờ quyết định của chủ dự án. Dòng Inventory/StockMovement/ReceivingDetail chưa có LotId (legacy) không được tự gán Lot.

## 5. Nhập hàng
- BR-PUR-001: Phiếu nhập ở trạng thái nháp chưa làm thay đổi tồn.
- BR-PUR-002: **CONFIRMED:** Mỗi Purchase có tối đa một Receiving CONFIRMED và, tại một thời điểm, tối đa một Receiving chưa CANCELLED (ADR-040). Receiving draft đã CANCELLED có thể được thay bằng draft mới khi Purchase vẫn DRAFT. Không nhận phần thiếu sau khi Purchase đã RECEIVED. Database bảo đảm bằng filtered unique `IX_Receivings_PurchaseId WHERE [Status] <> 'CANCELLED'`.
- BR-PUR-003: Trước khi xác nhận, Receiving draft phải ghi ActualReceivedQuantity theo số lượng thực nhận, kể cả khi thấp hơn số lượng đặt. Tổng phân bổ cho một PurchaseOrderDetail, cộng qua các lot, phải `>= 0` và `<= OrderedQuantity`; backend validate. Sau xác nhận Purchase hoàn tất và tồn tăng theo thực nhận.
- BR-PUR-004: Khi nhận hàng, tăng tồn và tạo StockMovement trong cùng transaction.
- BR-PUR-005: Yêu cầu xác nhận lặp cho phiếu đã nhận phải không làm tăng tồn lần hai (idempotent hoặc trả lỗi trạng thái).
- BR-PUR-006: Không sửa trực tiếp phiếu đã nhận. Sai lệch sau nhận chỉ được xử lý bằng chứng từ nghiệp vụ riêng nếu workflow đó được duyệt; Inventory Adjustment hiện DEFERRED khỏi MVP. AuditLog được hoãn theo ADR-038.
- BR-PUR-007: Chỉ ADMIN/MANAGER được xác nhận Receiving; WAREHOUSE_STAFF được tạo Receiving và ghi nhận/chỉnh số lượng trên bản nháp nhưng không tự xác nhận.
- BR-PUR-013 (CONFIRMED): ADMIN, MANAGER, WAREHOUSE_STAFF được hủy Receiving DRAFT để tạo lại; ADMIN/MANAGER được hủy cả Receiving và Purchase khi tổng nhận bằng 0. Không được hủy/sửa Receiving CONFIRMED. Hủy không tạo Inventory/StockMovement.
- BR-PUR-008: Quản lý thanh toán/công nợ nhà cung cấp được hoãn khỏi MVP. Target model/API không có `SupplierPayments` hay API ghi nhận khoản thanh toán; việc xác nhận Receiving không phụ thuộc thanh toán nhà cung cấp (TECH-015). Migration lịch sử chưa bị sửa; migration forward-only riêng loại bỏ bảng ở schema target sau khi kiểm tra an toàn. Quy tắc này không thay đổi chính sách không bán chịu khách hàng.

## 6. Trả hàng và hoàn tiền
- BR-RET-001: Mọi yêu cầu trả hàng phải tham chiếu đơn bán gốc.
- BR-RET-002: Tổng số lượng đã trả và yêu cầu trả không vượt số lượng đã bán đủ điều kiện.
- BR-RET-003: Số tiền hoàn không vượt số tiền đã thu tương ứng.
- BR-RET-004: Giá hoàn dựa trên giá bán thực tế của dòng đơn gốc và phần giảm giá được phân bổ cho dòng hàng.
- BR-RET-005: **Lỗi từ phía cửa hàng:** khách được yêu cầu trả hàng trong vòng đúng 72 giờ kể từ thời điểm mua hàng khi sản phẩm hết hạn, bị biến dạng/hư hỏng hoặc cửa hàng giao/chuẩn bị không đúng, không đầy đủ như cam kết. Backend so sánh timestamp mua hàng của đơn gốc với timestamp tạo yêu cầu trả; không tính theo ngày lịch.
- BR-RET-006: **Khách đổi ý:** chỉ xem xét khi khách xuất trình hóa đơn, sản phẩm chưa qua sử dụng và yêu cầu trả trong chính ngày mua hàng.
- BR-RET-007: Nhóm lý do, thời hạn và điều kiện phải được nhân viên ghi nhận khi tạo phiếu trả; trường hợp ngoài chính sách phải chuyển người có quyền duyệt.
- BR-RET-008: Hàng lỗi/hỏng không tự động nhập lại tồn bán được; chỉ hàng được xác nhận đủ điều kiện mới tăng tồn.
- BR-RET-009: Hoàn tiền và cập nhật tồn phải được ghi nhận có liên kết với phiếu trả.
- BR-RET-010: Không hoàn vượt số tiền thực thu của đơn gốc.
- BR-RET-011: Với lý do lỗi từ phía cửa hàng, phiếu trả bắt buộc có ít nhất một tệp ảnh/bằng chứng đính kèm trước khi được gửi/xác nhận theo quy trình. Lưu người tải lên, thời điểm tải lên và liên kết tệp với phiếu trả. Quy định này không tự động áp dụng cho trường hợp khách đổi ý.
- BR-RET-012: Khi hoàn tiền cho đơn có nhiều phương thức thanh toán, số tiền hoàn phải được phân bổ theo đúng tỷ lệ của các khoản thanh toán gốc và hoàn về đúng phương thức tương ứng. Mỗi khoản hoàn phải tham chiếu khoản Payment gốc; tổng hoàn không vượt số tiền đã thu và số tiền còn có thể hoàn.
- BR-RET-013: Với hoàn tiền một phần, phân bổ từng khoản hoàn theo tỷ lệ số tiền của từng Payment gốc trên tổng tiền đã thanh toán. Backend chịu trách nhiệm làm tròn tiền; phần chênh lệch do làm tròn phải được phân bổ sao cho tổng các khoản hoàn bằng chính xác số tiền hoàn được duyệt.
- BR-RET-014: Quy tắc nghiệp vụ về 72 giờ, bằng chứng bắt buộc cho lỗi cửa hàng và phân bổ hoàn theo phương thức/tỷ lệ ban đầu đã được chốt. Chi tiết kỹ thuật về loại tệp, dung lượng tối đa, thời gian lưu và cơ chế thực hiện chuyển tiền hoàn QR cần được đặc tả khi triển khai; không được tự giả định hệ thống có API ngân hàng.

## 7. Ca thu ngân
- BR-CASH-001: Mở ca ghi nhận nhân viên, thời điểm và tiền đầu ca.
- BR-CASH-002: Tiền mặt kỳ vọng = tiền đầu ca + thu tiền mặt - chi tiền mặt - khoản hoàn thực tế chi từ quỹ tiền mặt. Không trừ khoản hoàn QR/chuyển khoản bên ngoài khỏi tiền mặt kỳ vọng (TECH-021).
- BR-CASH-003: Chênh lệch = tiền thực đếm - tiền mặt kỳ vọng.
- BR-CASH-004: Chỉ ca đang mở mới nhận giao dịch được cấu hình gắn với ca.
- BR-CASH-005: Không sửa giao dịch ca đã đóng; điều chỉnh cần nghiệp vụ và nhật ký riêng.
- BR-CASH-006: Mỗi nhân viên chỉ có một ca đang mở; thao tác mở ca phải chống race condition để hai request đồng thời không tạo hai ca đang mở (TECH-020).

## 8. Khuyến mãi
- BR-PROMO-001: Chỉ áp dụng chương trình đang hoạt động trong thời gian hiệu lực.
- BR-PROMO-002: Backend kiểm tra điều kiện tối thiểu, sản phẩm áp dụng, giới hạn sử dụng và trạng thái coupon.
- BR-PROMO-003: Không cho giảm giá làm tổng thanh toán âm.
- BR-PROMO-004: Thứ tự ưu tiên và khả năng cộng dồn khuyến mãi là TBD.
- BR-PROMO-005: Số lượt sử dụng coupon phải được cập nhật nguyên tử để tránh vượt giới hạn khi checkout đồng thời.

## 9. Quét mã vạch bằng camera
- BR-SCAN-001: Frontend sử dụng camera của điện thoại để đọc mã vạch sản phẩm.
- BR-SCAN-002: Sau khi đọc được mã, Frontend gửi mã vạch lên Backend để tra cứu sản phẩm; không tự suy ra giá hoặc tồn kho từ dữ liệu camera.
- BR-SCAN-003: Người dùng phải cấp quyền camera; nếu từ chối hoặc thiết bị không hỗ trợ, vẫn có thể tìm sản phẩm thủ công.
- BR-SCAN-004: Cần kiểm thử trên trình duyệt di động và môi trường HTTPS; thư viện quét cụ thể là quyết định kỹ thuật khi triển khai.

## 10. Bảo mật và audit
- BR-SEC-001: Ẩn nút ở Frontend không thay thế kiểm tra quyền ở Backend.
- BR-SEC-002: Tài khoản bị vô hiệu hóa (`Users.IsActive = false`) không thể đăng nhập mới. Access Token đã cấp vẫn được chấp nhận đến khi hết hạn theo ADR-021, trừ khi signing key được xoay vòng theo ADR-033; không coi trạng thái tài khoản là cơ chế thu hồi token tức thời.
- BR-SEC-003: Nhật ký không ghi mật khẩu, token hoặc dữ liệu bí mật.
- BR-SEC-004 (Deferred): AuditLog cho hành động nhạy cảm được hoãn trong MVP. Batch 2A không tạo bảng/migration AuditLogs và không thay thế bằng logging khác.

## 11. Employee và tài khoản
- BR-EMP-001: Employee chỉ có `EmployeeId`, `FullName` (tối đa 150 ký tự), `PhoneNumber` (tối đa 20 ký tự, tùy chọn) và `IsActive`. Không thêm trường nghiệp vụ Employee khác nếu chưa được duyệt.
- BR-EMP-002: Mỗi Employee liên kết đúng một User và mỗi User liên kết đúng một Employee. Tạo hai bản ghi trong cùng transaction; lỗi ở bất kỳ bước nào phải rollback toàn bộ.
- BR-EMP-003: Employee mới có `IsActive = true`. Khi kích hoạt/vô hiệu hóa qua API quản lý, cập nhật `Employees.IsActive` và `Users.IsActive` trong cùng transaction; không cho phép trạng thái lệch nhau.
- BR-EMP-004: ADMIN và MANAGER được xem Employee; ADMIN và MANAGER chỉ cập nhật `FullName` và `PhoneNumber` qua API hồ sơ. Chỉ ADMIN được tạo Employee+User và thay đổi trạng thái.
- BR-ACC-001: Chỉ ADMIN được thay đổi Email đăng nhập, Role, trạng thái tài khoản hoặc reset mật khẩu tài khoản của nhân viên khác. Email được trim, lowercase invariant và phải unique theo ADR-017.
- BR-ACC-002: Role được chọn theo `RoleCode` trong đúng bốn Role hệ thống; Role phải tồn tại, active và là system role. Không nhận RoleId tùy ý hoặc hỗ trợ Role tùy chỉnh.
- BR-ACC-003: Reset mật khẩu dùng PasswordHasher hiện tại, áp dụng ADR-019, không log/trả mật khẩu hoặc PasswordHash, và không buộc đổi mật khẩu ở lần đăng nhập kế tiếp. API reset không được dùng để đổi mật khẩu của ADMIN đang gọi.
- BR-ACC-004: Không được vô hiệu hóa hoặc hạ Role của ADMIN cuối cùng còn hoạt động. Kiểm tra và cập nhật phải được tuần tự hóa bằng transaction/locking trên SQL Server để tránh race condition.
- BR-ACC-005: AuditLog được hoãn trong MVP; không được hiểu các thay đổi tài khoản/Employee trong Batch 2A là đã được ghi AuditLog.

## 12. Catalog và nhà cung cấp (Batch 2B – quyết định đã xác nhận, ADR-039)
- BR-CAT-001: Category có `Name nvarchar(100)` required/unique, `Description nvarchar(500)` nullable và `IsActive bit` default true. Không xóa vật lý; chỉ chuyển inactive; không xóa Category đang được Product tham chiếu.
- BR-CAT-002: Category inactive vẫn được đọc và giữ liên kết lịch sử; không gán cho Product mới hoặc chuyển Product sang Category inactive.
- BR-PROD-010: Product có `SKU nvarchar(50)` required/unique, `Barcode nvarchar(100)` nullable/unique khi có giá trị, `Name nvarchar(200)` required, `Description nvarchar(500)` nullable, `CategoryId` required FK, `SellingPrice decimal(18,2)` required, `UnitName nvarchar(50)` required, và `IsActive bit` default true.
- BR-PROD-011: Product chỉ có một UnitName dùng xuyên suốt nhập/tồn/bán; không có đơn vị quy đổi, không tạo `UnitConversions`. Không thêm tồn kho vào Product.
- BR-PROD-012: SKU/barcode unique comparison không phân biệt hoa/thường. Trim khoảng trắng đầu/cuối trước khi lưu. Không tự uppercase SKU hoặc Barcode. Giữ unique index database và Service duplicate check; Barcode filtered unique khi khác NULL.
- BR-PROD-013: Product inactive không được chọn cho giao dịch bán mới; enforcement tại checkout thuộc module POS.
- BR-SUP-001: Supplier có `Name nvarchar(150)` required/unique; `ContactName nvarchar(150)`, `PhoneNumber nvarchar(20)`, `Email nvarchar(254)`, `Address nvarchar(300)` nullable; `IsActive bit` default true.
- BR-SUP-002: Supplier PhoneNumber và Email không unique. Trim khoảng trắng đầu/cuối cho dữ liệu chuỗi Supplier; unique Name so sánh không phân biệt hoa/thường.
- BR-SUP-003: Không có API xóa vật lý Supplier. Supplier inactive vẫn được đọc cho lịch sử và không được chọn trong phiếu nhập mới.
### Batch 2C – Purchase, Receiving và Inventory (ADR-040)
- BR-PUR-009 (CONFIRMED): Purchase chỉ có `DRAFT`, `RECEIVED`, `CANCELLED`; chỉ DRAFT được sửa/hủy. Không có `PARTIALLY_RECEIVED`. Nhận thiếu vẫn chuyển Purchase sang `RECEIVED`; không tạo Receiving mới sau đó.
- BR-PUR-010 (CONFIRMED): Receiving có `DRAFT`, `CONFIRMED`, `CANCELLED`. ActualReceivedQuantity không âm; tổng theo PurchaseOrderDetail qua mọi Lot không vượt OrderedQuantity. Tổng thực nhận phải lớn hơn 0 để CONFIRM.
- BR-PUR-011 (CONFIRMED): Purchase line có đơn giá nhập; Backend tính `LineTotal = Quantity × UnitPrice`, làm tròn từng dòng đến 2 chữ số `AwayFromZero` rồi cộng thành Purchase Total. Không nhận tổng tiền từ client; không thêm discount/tax/fee. API hiện dùng tên request `unitCost`; việc đồng bộ tên transport field thuộc code task.
- BR-PUR-012 (CONFIRMED): Không dùng trạng thái `PARTIALLY_RECEIVED`. Supplier Payment, công nợ, payment API và payment gate đều DEFERRED; Receiving không phụ thuộc thanh toán nhà cung cấp.
- BR-PUR-014 (CONFIRMED): Hủy Receiving DRAFT để làm lại đặt Receiving thành CANCELLED và giữ Purchase DRAFT; cho phép tạo Receiving DRAFT thay thế. Receiving CONFIRMED không thể sửa/hủy bằng thao tác cancel draft. Không tạo draft mới cho Purchase RECEIVED/CANCELLED.
- BR-PUR-015 (CONFIRMED): Nếu người dùng hủy toàn bộ việc nhận khi tổng ActualReceivedQuantity bằng 0, Receiving và Purchase đều CANCELLED; không CONFIRM, không tạo Inventory/StockMovement, không ghi tồn. Đây không phải thao tác hủy draft để tiếp tục Purchase.
- BR-INV-013 (CONFIRMED): Số lượng dùng `decimal(18,3)`; Inventory không âm; xác nhận Receiving phải cập nhật tồn và StockMovement nguyên tử, chống ghi trùng và cập nhật đúng số thực nhận. Bắt buộc kiểm thử concurrency trên SQL Server.
- BR-INV-014 (DEFERRED): Inventory Adjustment và stocktake không thuộc MVP; không có API hoặc bảng và không mô tả như đã triển khai.
- BR-INV-015 (CONFIRMED): InventoryLots được định danh duy nhất theo `(ProductId, SupplierId, LotCode)`. ReceivingDetail tham chiếu LotId; một Product trong một Receiving có thể được nhận từ nhiều lô. Inventory/StockMovement phải truy xuất LotId; tồn tra cứu theo lô và tổng theo Product.
- BR-INV-016 (CONFIRMED): Không sử dụng `Product.TrackExpiry`. Với mỗi allocation thuộc Category hiện tại có RequiresExpiryDate=true, ExpiryDate bắt buộc và >= ngày hiện tại tại `Asia/Ho_Chi_Minh`; nullable nếu false. Backend kiểm tra khi tạo/cập nhật dữ liệu Receiving và confirm. Receiving không được cập nhật ExpiryDate của Lot đã tồn tại; FIFO/FEFO và cảnh báo hạn nâng cao được DEFERRED. *Chênh lệch implementation đang chờ quyết định:* code hiện áp quy tắc `>= ngày hiện tại` cho mọi ExpiryDate khác NULL, kể cả Category không yêu cầu expiry và Lot đã tồn tại (xem `04-database-design.md`); quy tắc nghiệp vụ trong mục này không đổi.
- BR-INV-017 (CONFIRMED): LotCode là `nvarchar(100) NOT NULL`, trim hai đầu, lưu nguyên casing; Service duplicate check và unique database key theo ProductId + SupplierId + LotCode dùng so sánh không phân biệt hoa/thường. `LOT001`, `Lot001`, `lot001` là duplicate. Nếu Lot chưa tồn tại thì Backend tạo; nếu đã tồn tại thì tái sử dụng khi ExpiryDate giống request, khác thì conflict và không ghi đè. Unique constraint/index là lớp bảo vệ cuối cho request đồng thời. Không đổi collation toàn database; dùng collation CI riêng cho cột LotCode hoặc giải pháp SQL Server tương đương.
- BR-INV-017: GET inventory/transactions dùng policy `ViewInventoryReports` (ADMIN/MANAGER/WAREHOUSE_STAFF). CASHIER không truy vấn API tồn tổng kho trong Batch 2C; quyền xem tồn giới hạn qua POS thuộc Batch 2D.

ADR-040 hiện CONFIRMED; các giả định lịch sử đã bị thay thế. Code/migration hiện tại chưa được đồng bộ với các quyết định này.
