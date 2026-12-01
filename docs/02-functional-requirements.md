# 02. Đặc tả yêu cầu chức năng (SRS)

## 1. Quy ước
Mỗi yêu cầu có mã `FR-<MODULE>-<NUMBER>`. Các yêu cầu dưới đây là phạm vi chức năng cơ sở. Những hành vi có ghi TBD cần chủ dự án xác nhận trước khi triển khai.

## 2. Xác thực và tài khoản
- FR-AUTH-001: Người dùng đăng nhập bằng Email và mật khẩu.
- FR-AUTH-002: Backend xác thực thông tin đăng nhập và trả JWT Access Token có thời hạn 30 phút; `ExpiresIn` là 1800 giây và claim `exp` phản ánh thời điểm hết hạn 30 phút sau khi phát hành. MVP không có Refresh Token; khi token hết hạn, người dùng phải đăng nhập lại (ADR-015, ADR-022).
- FR-AUTH-003: Frontend lưu Access Token trong `sessionStorage`, không dùng `localStorage`; token tồn tại khi tải lại cùng tab và bị xóa khi đóng tab/cửa sổ. Khi đăng xuất, xóa token khỏi `sessionStorage`, xóa thông tin người dùng khỏi trạng thái đăng nhập và chuyển về trang Login. Không gọi API thu hồi Token; token đã cấp vẫn hợp lệ đến khi hết hạn (tối đa 30 phút). MVP không triển khai blacklist/revoke, Refresh Token hoặc tự động gia hạn Token (ADR-015, ADR-022, ADR-023, ADR-024).
- FR-AUTH-004: Người dùng xem thông tin tài khoản cá nhân.
- FR-AUTH-005: Chỉ ADMIN được tạo tài khoản cùng Employee, thay đổi Email đăng nhập, gán Role cố định, kích hoạt/vô hiệu hóa tài khoản và reset mật khẩu cho nhân viên khác. API quản lý tài khoản không cho ADMIN reset mật khẩu của chính mình; tự đổi mật khẩu được hoãn. MANAGER không quản lý thông tin tài khoản hoặc Role.
- FR-AUTH-006: Mật khẩu phải được băm an toàn; không lưu mật khẩu dạng rõ.
- FR-AUTH-007: Backend kiểm tra trạng thái tài khoản khi đăng nhập/cấp access token và kiểm tra quyền trên API. Theo ADR-021, không thu hồi ngay access token đã cấp khi tài khoản bị vô hiệu hóa; token tiếp tục có hiệu lực đến hết hạn.

## 3. Nhân viên và phân quyền
- FR-USER-001: ADMIN và MANAGER quản lý hồ sơ nhân viên. MANAGER chỉ thao tác hồ sơ, không tạo User hoặc thay đổi thông tin đăng nhập, trạng thái tài khoản hay Role. Vì tạo Employee bắt buộc tạo User cùng transaction, thao tác tạo Employee+User thuộc quyền ADMIN.
- FR-USER-002: Mỗi Employee bắt buộc liên kết đúng một User và mỗi User bắt buộc liên kết đúng một Employee. Tạo Employee và User cùng một database transaction; nếu một thao tác thất bại, rollback cả hai. Không có Employee độc lập không gắn User.
- FR-USER-003: Chỉ có bốn Role hệ thống cố định: `ADMIN`, `MANAGER`, `CASHIER`, `WAREHOUSE_STAFF`. Mỗi User có đúng một Role; chỉ ADMIN được gán hoặc thay đổi Role cho User. Không tạo Role tùy chỉnh hoặc quyền tùy chỉnh.
- FR-USER-004 (Deferred): Ghi nhận actor/timestamp trong AuditLog cho nghiệp vụ quan trọng được hoãn trong MVP; không có bảng, migration hoặc cơ chế logging thay thế được triển khai trong Batch 2A.
- FR-USER-005: Employee có đúng các trường nghiệp vụ `FullName` (bắt buộc, tối đa 150 ký tự), `PhoneNumber` (tùy chọn, tối đa 20 ký tự) và `IsActive` (bắt buộc, mặc định true), ngoài `EmployeeId`. Không bổ sung trường hồ sơ khác nếu chưa được duyệt.
- FR-USER-006: Kích hoạt/vô hiệu hóa Employee đồng thời cập nhật `Users.IsActive` của User 1:1 trong cùng transaction; chỉ ADMIN được thực hiện và API không cho phép hai trạng thái lệch nhau.

## 4. Dashboard
- FR-DASH-001: Hiển thị tổng quan doanh thu, số đơn, giá trị đơn trung bình và tình hình tồn kho.
- FR-DASH-002: Cho phép lọc theo khoảng thời gian.
- FR-DASH-003: Chỉ hiển thị dữ liệu mà tài khoản có quyền xem.
- FR-DASH-004: Các chỉ số phải được tính từ dữ liệu giao dịch đã xác nhận; quy tắc loại trừ đơn hủy/trả hàng xem tài liệu nghiệp vụ.

## 5. Danh mục và sản phẩm
- FR-PROD-001: Tạo, xem, cập nhật và chuyển trạng thái Category; không xóa vật lý.
- FR-PROD-010 (CONFIRMED, ADR-039 amendment): Category có `RequiresExpiryDate bit NOT NULL DEFAULT false`; quy tắc ExpiryDate của lot/ReceivingDetail lấy từ Category hiện tại, không từ Product flag.
- FR-PROD-002: CRUD thương hiệu.
- FR-PROD-003: Mỗi Product lưu một `UnitName nvarchar(50) NOT NULL`; không hỗ trợ nhiều đơn vị hoặc quy đổi.
- FR-PROD-004: Tạo/cập nhật/ngừng kinh doanh sản phẩm.
- FR-PROD-005: Quản lý mã SKU và mã vạch; giá trị phải đáp ứng quy tắc duy nhất.
- FR-PROD-006: Quản lý hình ảnh sản phẩm.
- FR-PROD-007: Hỗ trợ biến thể sản phẩm nếu được bật cho sản phẩm.
- FR-PROD-008: Tìm kiếm, lọc, sắp xếp và phân trang danh sách.
- FR-PROD-009: Không xóa cứng sản phẩm đã phát sinh giao dịch; dùng trạng thái ngừng kinh doanh.

### Phạm vi API Batch 2B (schema đã chốt theo ADR-039)
- Backend triển khai Category, Product và Supplier với danh sách, chi tiết, tạo, cập nhật và đổi trạng thái; không cung cấp thao tác xóa vật lý.
- Category không được xóa vật lý; chỉ chuyển inactive và không xóa Category đang được Product tham chiếu.
- Category có `RequiresExpiryDate`; Backend kiểm tra khi tạo/cập nhật Receiving và xác nhận. Khi Category yêu cầu expiry, ExpiryDate bắt buộc và phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`. false→true chỉ được phép khi mọi InventoryLot đang có tồn của Product trong Category có ExpiryDate; không tự điền ngày cho lot cũ. true→false được phép và giữ ExpiryDate hiện hữu.
- Chuyển Product sang Category yêu cầu expiry bị chặn nếu Product còn InventoryLot có tồn và ExpiryDate NULL. Chuyển sang Category không yêu cầu expiry được phép, không xóa ngày cũ. Thay đổi Category/Product phải được kiểm tra trong transaction/concurrency protocol phối hợp với nhập/xuất kho.
- Product có SKU, barcode tùy chọn, tên, mô tả tùy chọn, Category bắt buộc, giá bán, `UnitName nvarchar(50) NOT NULL` và trạng thái; giá dùng VND `decimal(18,2)`. Tồn kho không thuộc Product.
- Mỗi Product chỉ có một UnitName; nhập hàng, tồn kho và bán hàng cùng dùng đơn vị này. Không hỗ trợ quy đổi và không tạo `UnitConversions`.
- Chuỗi Catalog được trim khoảng trắng đầu/cuối; giá trị unique so sánh không phân biệt hoa/thường. Không tự động uppercase SKU hoặc Barcode. Giữ unique index database và Service duplicate check; Barcode dùng filtered unique index khi có giá trị.
- Danh sách hỗ trợ tìm kiếm/phân trang; Product hỗ trợ lọc Category.

## 6. Khách hàng
- FR-CUST-001: Thêm, xem, cập nhật và ngừng sử dụng hồ sơ khách hàng.
- FR-CUST-002: Tìm khách hàng theo tên, số điện thoại hoặc mã.
- FR-CUST-003: Gán nhóm khách hàng.
- FR-CUST-004: Xem lịch sử đơn hàng và tổng chi tiêu theo quy tắc báo cáo.
- FR-CUST-005: Kiểm tra định dạng dữ liệu liên hệ; số điện thoại khách hàng không bắt buộc duy nhất và không có unique constraint/index theo TECH-014. Quy tắc định dạng cụ thể chưa xác định.

## 7. Nhà cung cấp
- FR-SUP-001: Tạo, xem, cập nhật và chuyển trạng thái Supplier; không xóa vật lý.
- FR-SUP-002: Lưu thông tin liên hệ và trạng thái.
- FR-SUP-003: Liên kết sản phẩm với nhà cung cấp.
- FR-SUP-004: Xem lịch sử đơn nhập theo nhà cung cấp.
- Phạm vi API Batch 2B triển khai hồ sơ Supplier, tìm kiếm/phân trang và đổi trạng thái; không triển khai công nợ hoặc thanh toán nhà cung cấp.
- Supplier fields theo ADR-039: Name required/unique; ContactName, PhoneNumber, Email và Address nullable; không unique PhoneNumber hoặc Email. Supplier không xóa vật lý; chỉ chuyển inactive.

## 8. Nhập hàng
- FR-PUR-001: Tạo phiếu/đơn nhập với nhà cung cấp và danh sách sản phẩm.
- FR-PUR-002: Backend tính line total và Purchase total từ số lượng thực tế và đơn giá; không tự thêm discount/tax/fee.
- FR-PUR-003: Xác nhận nhận hàng để tăng tồn kho.
- FR-PUR-004: Ghi lịch sử biến động kho cho mỗi lần tăng tồn.
- FR-PUR-005 (CONFIRMED, ADR-040): Purchase chỉ có `DRAFT`, `RECEIVED`, `CANCELLED`; không có `PARTIALLY_RECEIVED`. Chỉ DRAFT được sửa hoặc hủy.
- FR-PUR-006 (CONFIRMED, ADR-040 amendment): Mỗi Purchase có tối đa một Receiving CONFIRMED. Có thể hủy Receiving DRAFT, giữ Purchase ở DRAFT và tạo Receiving DRAFT thay thế. Không tạo Receiving mới khi Purchase RECEIVED/CANCELLED.
- FR-PUR-007 (CONFIRMED, ADR-040 amendment): ActualReceivedQuantity không âm; tổng phân bổ theo từng PurchaseOrderDetail qua mọi Lot không vượt OrderedQuantity. Cho phép nhận thiếu; tồn tăng theo thực nhận, và sau confirm Purchase chuyển RECEIVED.
- FR-PUR-008: Không cho nhận trùng một phiếu đã nhận hoàn tất.
- FR-PUR-009: Xem, tìm kiếm và lọc lịch sử nhập hàng.
- FR-PUR-010: Quản lý thanh toán và công nợ nhà cung cấp được hoãn khỏi MVP theo TECH-015. Không có `SupplierPayments` trong schema MVP hoặc API ghi nhận thanh toán; xác nhận Receiving không phụ thuộc thanh toán nhà cung cấp. Không đồng nhất quyết định này với ADR-009 về API QR.
- FR-PUR-011: Receiving confirmation chỉ do ADMIN/MANAGER thực hiện; WAREHOUSE_STAFF được tạo/sửa phiếu nháp và ghi nhận số lượng thực nhận nhưng không được xác nhận.
- FR-PUR-012 (CONFIRMED, ADR-040 amendment): Nếu hủy toàn bộ việc nhận khi tổng ActualReceivedQuantity bằng 0, Receiving và Purchase đều chuyển CANCELLED; không xác nhận, không tạo Inventory/StockMovement. Đây khác với hủy draft để làm lại, khi Purchase vẫn DRAFT. Receiving đã CONFIRMED không thể sửa/hủy qua thao tác hủy draft.
- FR-PUR-013 (CONFIRMED, ADR-040 amendment): ADMIN, MANAGER, WAREHOUSE_STAFF được hủy Receiving DRAFT để tạo lại; ADMIN/MANAGER được hủy cả Receiving và Purchase khi tổng nhận bằng 0. Không được hủy/sửa Receiving CONFIRMED. Cả hai thao tác hủy đều không tạo Inventory/StockMovement.

### Quy tắc giá nhập
- Giá nhập do request gửi theo từng dòng; Backend tính line total và tổng phiếu. Giảm giá/thuế/phí không được tính trong Batch 2C vì FR-PUR-002 chưa quy định cách áp dụng/làm tròn.
- Dùng VND, tiền `decimal(18,2)`, số lượng `decimal(18,3)`. LineTotal = Quantity × UnitPrice; làm tròn từng dòng đến 2 chữ số với `MidpointRounding.AwayFromZero`, sau đó cộng các LineTotal đã làm tròn. Các quy tắc này đã được xác nhận; không tự thêm discount/tax/fee.

## 9. Quản lý kho và kiểm kê
- FR-INV-001: Hiển thị tồn hiện tại theo sản phẩm/biến thể.
- FR-INV-002: Xem lịch sử nhập/xuất; StockMovement phải truy xuất được lô.
- FR-INV-003 (DEFERRED): Tạo phiếu kiểm kê và ghi nhận số lượng thực tế.
- FR-INV-004 (DEFERRED): So sánh tồn hệ thống với tồn thực tế qua stocktake.
- FR-INV-005 (DEFERRED): Chỉ cập nhật tồn sau khi kiểm kê được xác nhận theo quyền.
- FR-INV-006 (DEFERRED): Mọi điều chỉnh tồn phải có lý do và người thực hiện.
- FR-INV-007: Cảnh báo tồn thấp theo ngưỡng cấu hình.
- FR-INV-008: Không cho sửa/xóa trực tiếp số dư tồn mà bỏ qua lịch sử biến động.

- Một Product có một đơn vị tính trong MVP; nhập hàng, tồn kho và bán hàng dùng cùng đơn vị. Không hỗ trợ quy đổi thùng/lốc/lon hoặc nhiều đơn vị, không tạo `UnitConversions`.
- Lưu dữ liệu lô hàng và hạn sử dụng trong luồng nhập kho theo TECH-017. Frontend gửi `PurchaseLineId`, `ActualReceivedQuantity`, `LotCode`, `ExpiryDate` cho từng allocation; Backend tự suy ra ProductId/SupplierId, trim LotCode nhưng giữ casing, rồi tìm/tạo InventoryLot theo ProductId + SupplierId + LotCode với uniqueness không phân biệt hoa/thường. Một sản phẩm trong một Receiving có thể được nhận từ nhiều lô; ReceivingDetail và StockMovement phải truy xuất LotId. Cảnh báo sắp hết hạn và FIFO/FEFO nâng cao được hoãn khỏi MVP.
- ExpiryDate bắt buộc và phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh` cho allocation thuộc Category hiện tại có `RequiresExpiryDate=true`; khi false, ExpiryDate có thể NULL. Nếu Lot đã tồn tại, Receiving chỉ tái sử dụng khi ExpiryDate khớp giá trị đã lưu; khác nhau trả conflict và không cập nhật Lot. Tồn phải truy xuất theo lô và tổng theo Product; StockMovement truy xuất được lô.
- Không sử dụng `Product.TrackExpiry`; `Category.RequiresExpiryDate` là tiêu chí đã CONFIRMED. Receiving không được sửa ExpiryDate của Lot đã tồn tại.
- Inventory Adjustment và stocktake được DEFERRED khỏi MVP; không có API hoặc bảng Adjustment và không mô tả chức năng như đã triển khai. Batch 2C chỉ cung cấp truy vấn tồn/lịch sử và cập nhật tồn qua Receiving đã xác nhận.
- **Trạng thái triển khai sau Batch 2C (Task 2C-07):** FR-INV-001 đáp ứng ở mức Product (tổng) và Lot (`lots[]`), chưa có khái niệm biến thể; FR-INV-002 đáp ứng cho movement nhập kho (chưa có luồng xuất/bán, thuộc Batch 2D); FR-INV-008 đáp ứng vì API tồn chỉ đọc và tồn chỉ thay đổi qua Receiving confirm. FR-INV-007 (cảnh báo tồn thấp) **chưa triển khai** và chưa có quyết định đưa vào deferred.

## 10. POS và đơn bán
- FR-POS-001: Mở màn hình POS và tìm sản phẩm theo tên/SKU/mã vạch.
- FR-POS-002: Thêm, tăng, giảm, xóa sản phẩm trong giỏ.
- FR-POS-003: Kiểm tra số lượng khả dụng trước khi thanh toán.
- FR-POS-004: Chọn khách hàng hoặc bán khách lẻ.
- FR-POS-005: Áp dụng khuyến mãi/mã giảm giá hợp lệ.
- FR-POS-006: Hiển thị tạm tính, giảm giá, phí (nếu có), tổng phải trả và tiền thừa.
- FR-POS-007: Tạo đơn bán và chi tiết đơn khi thanh toán thành công.
- FR-POS-008: Trừ tồn và ghi Stock Movement cùng transaction với việc tạo đơn.
- FR-POS-009: Chống tạo đơn trùng khi client gửi lại yêu cầu checkout.
- FR-POS-010: Tra cứu và xem chi tiết đơn bán.
- FR-POS-011: Hủy đơn theo trạng thái và quyền được cấp.
- FR-POS-012: Một đơn có thể chia thanh toán giữa tiền mặt và chuyển khoản QR; mỗi phương thức là một bản ghi thanh toán riêng.
- FR-POS-015: Với khoản QR, thu ngân tự kiểm tra giao dịch trên ngân hàng và xác nhận thủ công trên hệ thống; lưu người xác nhận và thời điểm xác nhận.
- FR-POS-013: Không hỗ trợ bán chịu; đơn chỉ hoàn tất khi đã thanh toán đủ.
- FR-POS-014: Hỗ trợ quét mã vạch sản phẩm bằng camera điện thoại; vẫn có tìm kiếm thủ công khi không cấp quyền camera.

## 11. Thanh toán và hóa đơn
- FR-PAY-001: Quản lý danh mục phương thức thanh toán.
- FR-PAY-002: Ghi nhận số tiền thanh toán, thời gian, phương thức và mã tham chiếu nếu có.
- FR-PAY-003: Hỗ trợ tiền mặt và chuyển khoản theo cấu hình ban đầu.
- FR-PAY-004: Xem/in hóa đơn bán hàng bằng chức năng in của trình duyệt trong MVP; không tích hợp SDK máy in nhiệt (ADR-013).
- FR-PAY-005: Không đánh dấu đơn đã thanh toán nếu tổng tiền thanh toán không đáp ứng số tiền phải thu, trừ khi có quy tắc công nợ được duyệt.

## 12. Trả hàng và hoàn tiền
- FR-RET-001: Tra cứu đơn gốc.
- FR-RET-002: Chọn sản phẩm và số lượng trả không vượt số lượng đủ điều kiện.
- FR-RET-003: Ghi lý do trả hàng.
- FR-RET-004: Tính số tiền hoàn theo chính sách đã cấu hình.
- FR-RET-005: Tăng tồn hàng trả lại chỉ khi hàng đủ điều kiện nhập lại.
- FR-RET-006: Ghi Stock Movement và giao dịch hoàn tiền.
- FR-RET-007: Lý do từ phía cửa hàng (hết hạn, biến dạng/hư hỏng, giao/chuẩn bị không đúng hoặc không đầy đủ) được yêu cầu trả trong vòng đúng 72 giờ kể từ timestamp mua hàng của đơn gốc.
- FR-RET-008: Lý do khách đổi ý chỉ được xem xét khi có hóa đơn, hàng chưa sử dụng và yêu cầu trả trong ngày mua.
- FR-RET-009: Ghi nhận người duyệt nếu vượt quyền nhân viên.
- FR-RET-010: Không hoàn vượt số tiền thực thu của đơn gốc.
- FR-RET-011: Bắt buộc đính kèm ít nhất một ảnh/bằng chứng đối với yêu cầu trả hàng do lỗi từ phía cửa hàng.
- FR-RET-012: Hoàn tiền cho đơn thanh toán kết hợp phải phân bổ theo đúng tỷ lệ và hoàn về đúng phương thức thanh toán ban đầu; từng khoản hoàn tham chiếu Payment gốc.

## 13. Ca thu ngân
- FR-CASH-001: Thu ngân mở ca với số tiền đầu ca.
- FR-CASH-002: Ghi nhận thu/chi tiền mặt trong ca.
- FR-CASH-003: Hiển thị doanh thu tiền mặt và số dư tiền mặt kỳ vọng.
- FR-CASH-004: Thu ngân nhập số tiền kiểm đếm khi đóng ca.
- FR-CASH-005: Hệ thống tính chênh lệch và lưu ghi chú.
- FR-CASH-006: Mỗi nhân viên chỉ có tối đa một ca đang mở tại một thời điểm. Hệ thống phải ngăn hai yêu cầu mở ca đồng thời tạo hai ca đang mở cho cùng nhân viên (TECH-020).

## 14. Khuyến mãi và mã giảm giá
- FR-PROMO-001: Tạo chương trình khuyến mãi với thời gian hiệu lực.
- FR-PROMO-002: Thiết lập phạm vi sản phẩm áp dụng.
- FR-PROMO-003: Hỗ trợ giảm theo phần trăm hoặc số tiền cố định (đề xuất).
- FR-PROMO-004: Kiểm tra điều kiện, thời gian, giới hạn và trạng thái trước khi áp dụng.
- FR-PROMO-005: Quản lý mã coupon và số lượt sử dụng.
- FR-PROMO-006: Quy tắc cộng dồn nhiều chương trình là TBD.

## 15. Báo cáo và nhật ký
- FR-REP-001: Báo cáo doanh thu theo ngày/khoảng thời gian.
- FR-REP-002: Báo cáo đơn hàng và sản phẩm bán chạy.
- FR-REP-003: Báo cáo tồn kho và hàng sắp hết.
- FR-REP-004: Báo cáo nhập hàng.
- FR-REP-005: Báo cáo hoạt động ca thu ngân.
- FR-REP-006: Lọc theo thời gian và xuất file là TBD.
- FR-AUD-001 (Deferred): AuditLog cho đăng nhập, thay đổi dữ liệu, xác nhận đơn, điều chỉnh tồn, trả hàng và thay đổi quyền được hoãn khỏi MVP; Batch 2A không triển khai bảng hoặc cơ chế thay thế.
- FR-AUD-002 (Deferred): Quyền truy cập/sửa/xóa AuditLog chỉ được đặc tả khi module AuditLog được duyệt triển khai; không có AuditLog để người dùng thao tác trong Batch 2A.

## 16. Yêu cầu phi chức năng
- NFR-001 Bảo mật: xác thực và phân quyền tại Backend; chống truy cập trái phép.
- NFR-002 Mật khẩu: băm bằng thuật toán phù hợp; không log thông tin bí mật.
- NFR-003 Toàn vẹn: giao dịch tiền/tồn kho phải có transaction và xử lý lỗi.
- NFR-004 Hiệu năng: danh sách lớn phải phân trang ở Backend.
- NFR-005 Khả dụng: lỗi API phải trả mã HTTP và cấu trúc lỗi nhất quán.
- NFR-006 Dễ bảo trì: tách Controller, Service, Repository; DTO không dùng trực tiếp Entity làm hợp đồng API.
- NFR-007 Giao diện: responsive ở mức phù hợp; ưu tiên desktop cho POS/quản trị.
- NFR-008 Nhật ký: ghi người thực hiện và thời điểm cho nghiệp vụ quan trọng.
- NFR-009 Sao lưu: quy trình backup/restore Database phải được xác định trước khi vận hành.
- NFR-010 Kiểm thử: nghiệp vụ thanh toán, tồn kho, trả hàng và phân quyền phải có test.
