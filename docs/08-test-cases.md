# 08. Test cases và tiêu chí nghiệm thu

## 1. Nguyên tắc
- Test nghiệp vụ ở Service/Integration Test; test giao diện cho luồng quan trọng.
- Kiểm thử quyền cả trường hợp được phép và bị từ chối.
- Các luồng tiền và tồn kho phải kiểm tra dữ liệu sau transaction.
- Không chỉ kiểm tra HTTP 200; phải xác minh trạng thái Database.

## 2. Test case nền tảng
| ID | Chức năng | Dữ liệu/Điều kiện | Kết quả mong đợi |
|---|---|---|---|
| TC-AUTH-01 | Đăng nhập đúng | Tài khoản hợp lệ | Nhận token/thông tin phiên |
| TC-AUTH-02 | Đăng nhập sai | Sai mật khẩu | 401, không lộ thông tin nhạy cảm |
| TC-AUTH-03 | Tài khoản inactive | `Users.IsActive = false` | Đăng nhập mới bị từ chối; Access Token đã cấp vẫn gọi API đến khi hết hạn theo ADR-021, trừ khi signing key được xoay vòng theo ADR-033 |
| TC-AUTH-04 | Thiếu quyền | Gọi API bị cấm | 403 |
| TC-PROD-01 | SKU trùng | Tạo SKU đã tồn tại | Validation/conflict |
| TC-PROD-02 | Ngừng sản phẩm | Sản phẩm có giao dịch | Không xóa lịch sử |
| TC-PUR-01 | Nhận hàng | Phiếu hợp lệ | Tăng tồn và có StockMovement |
| TC-PUR-02 | Nhận trùng | Phiếu đã nhận | Không tăng tồn lần hai |
| TC-PUR-03 | Nhận thiếu hàng | Phiếu nháp số lượng khác thực nhận | Điều chỉnh số lượng phiếu nháp về số thực nhận trước xác nhận; sau xác nhận không thể nhận bổ sung trên cùng phiếu |
| TC-PUR-04 | Sửa phiếu đã nhận | Phiếu đã xác nhận | Từ chối sửa/xác nhận lại; tồn kho không thay đổi lần hai |
| TC-INV-01 (Deferred) | Inventory Adjustment | MVP | Không có API hoặc bảng Adjustment |
| TC-INV-02 (Deferred) | Stocktake/adjustment authorization | MVP | Không có workflow điều chỉnh/kiểm kê được cung cấp |
| TC-POS-01 | Bán đủ tồn | Tồn đủ | Tạo đơn, payment, trừ tồn |
| TC-POS-02 | Bán vượt tồn | Số lượng lớn hơn tồn | Từ chối, không tạo đơn |
| TC-POS-03 | Gửi checkout lặp | Cùng idempotency key | Không tạo đơn trùng |
| TC-POS-04 | Lỗi giữa transaction | Giả lập lỗi cập nhật tồn | Rollback đơn/thanh toán/tồn |
| TC-POS-05 | Hai checkout đồng thời | Cùng một tồn cuối | Không bán vượt tồn |
| TC-POS-06 | Chia thanh toán | Một phần tiền mặt, phần còn lại QR | Hai Payment records; tổng bằng tổng đơn; khoản QR chờ thu ngân xác minh thủ công |
| TC-POS-10 | Xác nhận QR thủ công | Thu ngân đã kiểm tra giao dịch ngân hàng | Lưu người xác nhận/thời điểm; khoản QR chuyển sang đã xác nhận |
| TC-POS-11 | QR chưa xác minh | Thu ngân chưa xác nhận giao dịch | Không hoàn tất đơn/không ghi nhận đã thu đủ |
| TC-POS-07 | Thanh toán thiếu | Tổng tiền đã xác nhận nhỏ hơn phải thu | Không hoàn tất đơn; không bán chịu |
| TC-POS-08 | Quét barcode camera | Camera được cấp quyền và đọc mã hợp lệ | Tra cứu đúng sản phẩm |
| TC-POS-09 | Camera bị từ chối | Không cấp quyền camera | Tìm kiếm thủ công vẫn hoạt động |
| TC-RET-01 | Trả hợp lệ | Đơn gốc còn số lượng trả | Tạo phiếu trả và hoàn theo quy tắc |
| TC-RET-02 | Trả vượt số lượng | Vượt số lượng đã bán còn lại | Từ chối |
| TC-RET-03 | Hàng không nhập lại | Hàng hỏng | Không tăng tồn bán được |
| TC-RET-04 | Lỗi cửa hàng trong 72 giờ | Sản phẩm hết hạn/biến dạng/giao thiếu; yêu cầu trong 72 giờ | Cho phép tạo yêu cầu nếu có ít nhất một ảnh/bằng chứng |
| TC-RET-05 | Lỗi cửa hàng quá 72 giờ | Timestamp yêu cầu vượt quá 72 giờ từ lúc mua | Từ chối theo chính sách hoặc xử lý ngoại lệ qua quyền duyệt được cấu hình; không tính theo ngày lịch |
| TC-RET-09 | Thiếu bằng chứng lỗi cửa hàng | Lý do STORE_FAULT nhưng không có ảnh/tệp | Không cho gửi/xác nhận yêu cầu trả |
| TC-RET-10 | Hoàn đơn thanh toán kết hợp | Đơn gốc tiền mặt 40%, QR 60%; hoàn một phần/toàn bộ | Tự phân bổ hoàn 40% tiền mặt, 60% QR; mỗi dòng tham chiếu Payment gốc |
| TC-RET-11 | Hoàn vượt Payment gốc | Yêu cầu hoàn làm một Payment gốc bị hoàn vượt số tiền còn lại | Từ chối; tổng hoàn không vượt tiền thực thu |
| TC-RET-12 | Làm tròn phân bổ hoàn | Số tiền hoàn không chia hết theo tỷ lệ | Tổng các dòng hoàn khớp chính xác số tiền hoàn được duyệt; sai số được xử lý ở Backend |
| TC-RET-06 | Khách đổi ý cùng ngày | Có hóa đơn, hàng chưa dùng | Cho phép tạo yêu cầu trả |
| TC-RET-07 | Khách đổi ý ngày khác | Có hóa đơn, hàng chưa dùng nhưng khác ngày mua | Từ chối theo chính sách |
| TC-RET-08 | Khách đổi ý không hóa đơn | Không có hóa đơn | Từ chối theo chính sách |
| TC-CASH-01 | Mở ca | Tiền đầu ca hợp lệ | Tạo ca đang mở |
| TC-CASH-02 | Đóng ca | Nhập tiền đếm | Lưu tiền thực tế và chênh lệch |
| TC-PROMO-01 | Coupon hết hạn | Coupon hết hiệu lực | Không áp dụng |
| TC-PROMO-02 | Vượt lượt dùng | Coupon hết quota | Không áp dụng |
| TC-AUD-01 (Deferred) | Thay đổi quyền | Admin cập nhật vai trò | AuditLog chưa được triển khai trong MVP theo ADR-038 |

## 3. Tiêu chí nghiệm thu theo module
- Không có lỗi build/typecheck.
- Có validation cả Frontend và Backend.
- API có xác thực và phân quyền đúng.
- Có loading/empty/error/success state.
- Dữ liệu lưu và đọc lại đúng.
- Không phá vỡ chức năng module khác.
- Có test cho happy path và ít nhất các edge case quan trọng.
- Nghiệp vụ tiền/tồn kho bảo đảm transaction và không phát sinh dữ liệu một phần.

## 4. Kiểm thử hồi quy
Sau mỗi giai đoạn, chạy:
- Build Frontend.
- Build Backend.
- Unit tests và integration tests.
- Kiểm tra migration trên Database test.
- Luồng đăng nhập → nhập hàng → POS → trả hàng → báo cáo.
- Kiểm tra phân quyền theo từng vai trò.

## 5. Employee và Account Management (Batch 2A)
| ID | Chức năng | Dữ liệu/Điều kiện | Kết quả mong đợi |
|---|---|---|---|
| TC-EMP-01 | ADMIN tạo Employee + User | Hồ sơ hợp lệ, Email/password hợp lệ, RoleCode hệ thống active | Tạo cả hai trong cùng transaction |
| TC-EMP-02 | Tạo User thất bại | Lỗi khi lưu User | Rollback Employee |
| TC-EMP-03 | Email trùng/canonicalization | Email trùng hoặc có khoảng trắng/hoa thường | Trùng bị từ chối; Email hợp lệ được trim/lowercase |
| TC-EMP-04 | Role không hợp lệ | Role thiếu, inactive hoặc không phải system role | Từ chối; không tạo Employee/User |
| TC-EMP-05 | MANAGER tạo Employee | JWT MANAGER | 403; dữ liệu không đổi |
| TC-EMP-06 | MANAGER sửa hồ sơ | Cập nhật FullName/PhoneNumber | Thành công; account fields không đổi |
| TC-EMP-07 | Employee không tồn tại | ID không tồn tại | 404 |
| TC-EMP-08 | Employee lock/unlock | ADMIN đổi trạng thái | Employee và User cùng trạng thái, nguyên tử |
| TC-EMP-09 | Role không được phép | CASHIER hoặc WAREHOUSE_STAFF gọi API | 403 |
| TC-ACC-01 | ADMIN đổi Email | Email mới chưa dùng | Lưu Email trim/lowercase |
| TC-ACC-02 | Email trùng | Email đang thuộc User khác | Từ chối conflict; dữ liệu không đổi |
| TC-ACC-03 | ADMIN đổi Role | RoleCode hệ thống active | Cập nhật Role |
| TC-ACC-04 | Role không hợp lệ | Role không tồn tại/inactive/non-system | Từ chối; Role không đổi |
| TC-ACC-05 | ADMIN reset mật khẩu khác | Password đáp ứng ADR-019 | Hash mới được lưu; không trả/log password/hash |
| TC-ACC-06 | Password không hợp lệ | Ngoài ADR-019 | Từ chối; hash không đổi |
| TC-ACC-07 | ADMIN tự reset | userId mục tiêu bằng UserId đang gọi | Từ chối |
| TC-ACC-08 | MANAGER quản lý account | Gọi Account API | 403 |
| TC-ACC-09 | ADMIN cuối cùng | Vô hiệu hóa hoặc hạ Role của Admin cuối cùng | Từ chối, còn ít nhất một ADMIN active |
| TC-ACC-10 | Còn Admin khác active | Thay đổi một Admin | Cho phép nếu vẫn còn ADMIN active |
| TC-ACC-11 | Hai Admin thao tác đồng thời | Hai yêu cầu đồng thời khóa/hạ quyền lẫn nhau | Không có trạng thái cuối cùng với 0 ADMIN active |
| TC-ACC-12 | Account/Employee sync | Đổi trạng thái account hoặc employee | `Users.IsActive` và `Employees.IsActive` luôn khớp |

SQLite tests chỉ xác minh logic/provider-agnostic. Nếu không chạy được SQL Server integration test cô lập, phải báo rõ cơ chế locking concurrency chưa được kiểm chứng trên SQL Server thực tế. Migration `FullName` nullable là giai đoạn chuyển tiếp; không được backfill tên giả cho Employee hiện hữu.

## 6. Catalog API Batch 2B
Các test dưới đây kiểm tra HTTP endpoint, validation và authorization theo schema đã CONFIRMED tại ADR-039. UnitName validation/trim hiện có test API; các migration vẫn phải được review và chỉ áp dụng sau khi preflight từng môi trường.

| ID | Chức năng | Điều kiện | Kết quả mong đợi |
|---|---|---|---|
| TC-CAT-01 | Category create/update | Tên hợp lệ, ADMIN/MANAGER | 201 create, 200 update |
| TC-CAT-02 | Category invalid/duplicate | Tên rỗng hoặc trùng | 400 hoặc 409; không tạo bản ghi trùng |
| TC-CAT-03 | Category inactive/referenced | Chuyển inactive; Product đang tham chiếu | Category vẫn đọc được; không có DELETE route và không xóa Category đang được tham chiếu |
| TC-CAT-04 | Catalog normalization | Text có khoảng trắng đầu/cuối; unique value chỉ khác hoa/thường | Trim trước lưu; duplicate case-insensitive bị từ chối |
| TC-PROD-10 | Product create | SKU, tên, giá, UnitName và Category active hợp lệ | 201; giá giữ decimal; UnitName required, tối đa 50 ký tự |
| TC-PROD-11 | SKU/barcode duplicate | Giá trị đã tồn tại | 409 |
| TC-PROD-12 | Product invalid | Giá âm, Category thiếu/inactive | 400; không tạo Product |
| TC-PROD-13 | Product update/status/history | Cập nhật và ngừng kinh doanh | 200; dữ liệu giữ nguyên, không có DELETE route |
| TC-PROD-15 | SKU/Barcode casing | Tạo lại giá trị chỉ khác hoa/thường | Duplicate; không tự động uppercase SKU/Barcode |
| TC-PROD-16 | Single UnitName | Nhập/tồn/bán Product | Dùng cùng một UnitName; không có quy đổi hoặc UnitConversions |
| TC-PROD-17 | UnitName validation/update | Thiếu, whitespace, quá 50 ký tự; giá trị hợp lệ có khoảng trắng biên; cập nhật UnitName | Từ chối input không hợp lệ; trim trước khi lưu; trả UnitName đã lưu |
| TC-PROD-14 | Product search/paging | Tìm SKU/tên, lọc Category, page/pageSize | Kết quả và metadata đúng |
| TC-SUP-01 | Supplier create/update | Hồ sơ hợp lệ | 201 create, 200 update |
| TC-SUP-02 | Supplier validation/duplicate | Email không hợp lệ hoặc tên trùng | 400 hoặc 409 |
| TC-SUP-03 | Supplier status/history | Ngừng hợp tác và đọc lại | Supplier còn được đọc; không có DELETE route |
| TC-SUP-04 | Supplier contacts not unique | Hai Supplier trùng PhoneNumber hoặc Email | Cho phép; không có unique constraint/index trên các trường này |
| TC-CUST-05 | Customer phone duplicate | Tạo hai khách hàng có cùng số điện thoại | Được chấp nhận; không có unique constraint/index theo TECH-014 |
| TC-CAT-AUTH-01 | Catalog permissions | Thiếu JWT / role không đủ / role được phép | 401, 403, hoặc 2xx tương ứng với policy |

Hiện tại SQLite in-memory chỉ kiểm tra HTTP, DTO và luồng EF chung; uniqueness/collation SQL Server và migration SQL cần được review riêng. Batch 2B chưa có SQL Server integration test.

## 7. Purchase, Receiving và Inventory API (Batch 2C)

| ID | Chức năng | Điều kiện | Kết quả mong đợi |
|---|---|---|---|
| TC-PUR-10 | Tạo Purchase | Supplier/Product active; line hợp lệ | 201; tổng tính ở Backend |
| TC-PUR-11 | Supplier/Product invalid | Thiếu hoặc inactive | 400/404; không có Purchase |
| TC-PUR-12 | Quantity/UnitCost invalid | Quantity <=0 hoặc UnitCost âm | 400; dữ liệu không đổi |
| TC-PUR-13 | Total rounding | Quantity × UnitPrice có phần lẻ ở giữa | Mỗi line làm tròn 2dp AwayFromZero; Purchase Total bằng tổng các line đã làm tròn |
| TC-PUR-14 | Sửa/cancel Purchase | DRAFT, RECEIVED, CANCELLED | Chỉ DRAFT sửa/hủy; RECEIVED/CANCELLED không sửa/hủy; không tồn tại PARTIALLY_RECEIVED |
| TC-PUR-15 | Deferred supplier payments | Không có SupplierPayments/API trong MVP | Target model và API không có bảng/endpoint ghi thanh toán; migration lịch sử được giữ nguyên; Receiving không bị chặn bởi thanh toán (TECH-015) |
| TC-PUR-16 | Purchase response không có công nợ | Create/list/detail Purchase | TotalAmount vẫn có; Payments, AmountPaid và AmountOutstanding không có trong response |
| TC-REC-10 | Tạo Receiving | Purchase Draft không có Receiving chưa CANCELLED | Tạo Receiving DRAFT; không cho tạo thêm draft đang hoạt động |
| TC-REC-11 | Nhận thiếu | Tổng ActualReceivedQuantity nhỏ hơn OrderedQuantity nhưng lớn hơn 0 | Cho phép; tồn tăng đúng số thực nhận, Purchase RECEIVED sau confirm; không nhận phần thiếu tiếp |
| TC-REC-11A | Hủy do tổng nhận bằng 0 | Tất cả allocation bằng 0, người dùng hủy toàn bộ việc nhận | Receiving và Purchase CANCELLED; không CONFIRMED, không Inventory/StockMovement, tồn không đổi |
| TC-REC-11B | Hủy draft để làm lại | Receiving DRAFT bị hủy trước khi confirm | Receiving CANCELLED; Purchase vẫn DRAFT; có thể tạo Receiving DRAFT mới |
| TC-REC-11C | Không nhận vượt ordered | Allocation âm hoặc tổng allocations trên một PurchaseOrderDetail vượt OrderedQuantity | Backend trả lỗi validation khi update và confirm; không thay đổi trạng thái/tồn |
| TC-REC-11D | Giới hạn tổng qua nhiều lot | Mỗi allocation riêng lẻ không vượt ordered nhưng tổng qua các lot vượt | Backend từ chối; kiểm tra tổng theo PurchaseOrderDetail, không chỉ từng Lot |
| TC-REC-11E | Chặn confirm tổng bằng 0 | Receiving DRAFT có tổng ActualReceivedQuantity bằng 0 | Confirm bị từ chối; không thay đổi trạng thái Purchase/Receiving, Inventory hoặc StockMovement |
| TC-REC-12 | Không phụ thuộc thanh toán NCC | Purchase không có supplier payment records | Confirm hợp lệ không bị từ chối vì thiếu thanh toán nhà cung cấp |
| TC-REC-13 | WAREHOUSE xác nhận | Warehouse token | 403; dữ liệu không đổi |
| TC-REC-14 | ADMIN/MANAGER xác nhận | Receiving draft hợp lệ, không yêu cầu supplier payment | Purchase Received; Receiving Confirmed; tồn và movement cùng tăng |
| TC-REC-15 | Confirm lặp/đồng thời | Hai request cùng receiving | Chỉ một lần áp dụng; không movement/tồn trùng |
| TC-REC-19 | SQL Server concurrent confirm | Hai request đồng thời cho cùng Receiving trên SQL Server test | Chỉ một confirm/stock update/movement commit; phải chạy SQL Server integration test |
| TC-REC-16 | Lỗi giữa transaction | Movement/status save thất bại | Inventory, movement, Receiving, Purchase đều rollback |
| TC-REC-17 | Lot/expiry on receipt | Category.RequiresExpiryDate=true | Backend từ chối thiếu ExpiryDate khi tạo/cập nhật/confirm; hợp lệ khi ngày được cung cấp |
| TC-REC-45 | HTTP 400/409 và locking protocol | Input sai ngay từ request; Category bật expiry hoặc ánh xạ Product→Category đổi sau khi tạo draft | Input sai trả 400; điều kiện thay đổi trả 409, không ghi tồn/movement; Create/Update/Confirm đọc ánh xạ ngoài transaction và khóa Category trước khi đọc lại Product |
| TC-REC-46 | Index lookup Receiving (H1) | Model và migration AddReceivingLookupIndexes | Ba index không-unique, không-filter trên Receivings.PurchaseId, ReceivingDetails.ReceivingId, StockMovements.ReceivingId; filtered index cũ giữ nguyên; Down chỉ drop ba index |
| TC-REC-47 | Product đổi Category theo locking protocol (H2) | Product chuyển Category, giữ Category, Category đổi hoặc Product bị xóa sau lần đọc trước | Khóa Category hiện tại và đích một lần, id tăng dần, trước khi đọc Product; Category đổi trả 409; Product mất trả 404; không ghi Product/Receiving/Lot/Inventory/StockMovement; kiểm tra expiry vẫn chặn lot không ngày |
| TC-REC-18 | Product không quản lý expiry | Category.RequiresExpiryDate=false | ExpiryDate NULL được chấp nhận; không dùng Product.TrackExpiry |
| TC-REC-21 | LotCode trim/casing | LotCode có khoảng trắng biên và hỗn hợp hoa/thường | Lưu sau trim; casing gốc được giữ |
| TC-REC-22 | LotCode duplicate | Cùng ProductId/SupplierId và LotCode trùng sau trim | Service báo lỗi duplicate; unique index database từ chối race duplicate |
| TC-REC-23 | LotCode case collision | `LOT001`, `Lot001`, `lot001` cùng Product/Supplier | Mọi biến thể bị coi là duplicate bởi Service và unique index; không đổi casing lưu |
| TC-REC-24 | Confirmed Receiving replacement blocked | Purchase đã RECEIVED hoặc đã có Receiving CONFIRMED | Không tạo Receiving DRAFT bổ sung; không sửa/hủy Receiving CONFIRMED bằng cancel-draft |
| TC-REC-25 | Category bật expiry khi có lot thiếu ngày | Category false→true; Product trong Category có InventoryLot QuantityOnHand > 0 và ExpiryDate NULL | Backend từ chối; Category giữ false; không tự điền ExpiryDate |
| TC-REC-26 | Category bật expiry khi không có tồn | Category false→true; không có InventoryLot đang có tồn | Cho phép trong transaction; xác nhận không thể race với receipt/issue làm phát sinh lot không hợp lệ |
| TC-REC-27 | Category bật expiry khi mọi tồn có ngày | Category false→true; mọi lot có QuantityOnHand > 0 có ExpiryDate không NULL | Cho phép trong transaction |
| TC-REC-28 | Category tắt expiry | Category true→false; có lot và ExpiryDate cũ | Cho phép; giữ nguyên ExpiryDate |
| TC-REC-29 | Product chuyển sang Category yêu cầu expiry | Product có lot QuantityOnHand > 0, ExpiryDate NULL | Backend từ chối đổi CategoryId; Product không đổi |
| TC-REC-30 | Product chuyển sang Category yêu cầu expiry khi không tồn | Product không còn InventoryLot có tồn | Cho phép đổi CategoryId trong transaction; không phát sinh thay đổi tồn |
| TC-REC-31 | Product chuyển sang Category yêu cầu expiry khi lot hợp lệ | Product có lot đang tồn và tất cả có ExpiryDate không NULL | Cho phép đổi CategoryId trong transaction |
| TC-REC-32 | Product chuyển sang Category không yêu cầu expiry | Product có lot/ExpiryDate đã lưu | Cho phép đổi CategoryId; giữ nguyên mọi ExpiryDate |
| TC-REC-33 | Đồng thời đổi expiry policy và tồn kho | Category/Product update race với Receiving/issue trên SQL Server | Giao dịch được serialize/đồng bộ; không thể commit trạng thái có lot đang tồn thiếu ExpiryDate dưới Category yêu cầu expiry |
| TC-REC-34 | Hai người tạo Receiving đồng thời | Hai request tạo draft cho cùng Purchase DRAFT trên SQL Server | Chỉ một Receiving DRAFT chưa CANCELLED được tạo; request còn lại nhận conflict, không tạo record thừa |
| TC-REC-35 | WAREHOUSE_STAFF hủy draft | Warehouse token, Receiving DRAFT | Được phép hủy qua `ManagePurchasing`; Purchase vẫn DRAFT |
| TC-REC-36 | WAREHOUSE_STAFF hủy zero receipt | Warehouse token, tổng nhận bằng 0 | 403; Receiving/Purchase và tồn không đổi; ADMIN/MANAGER mới được hủy cả hai |
| TC-REC-37 | Receiving allocation contract | Tạo/cập nhật draft với `purchaseLineId`, `actualReceivedQuantity`, `lotCode`, `expiryDate` | Backend suy ra Product/Supplier từ Purchase; không cần Frontend gửi ProductId, SupplierId hoặc LotId; ReceivingDetail lưu LotId |
| TC-REC-38 | LotCode rỗng | LotCode rỗng hoặc chỉ có khoảng trắng | Từ chối validation; không tạo Lot/Receiving allocation |
| TC-REC-39 | Tái sử dụng Lot không phân biệt casing | Cùng Product/Supplier, LotCode khác casing sau trim, ExpiryDate trùng | Tái sử dụng cùng LotId; casing đã lưu không bị đổi |
| TC-REC-40 | Lot tồn tại, ExpiryDate khác | Cùng Product/Supplier/LotCode nhưng ExpiryDate request khác giá trị đã lưu | Conflict; không ghi đè ExpiryDate và không tạo Lot thứ hai |
| TC-REC-41 | Ngày expiry theo múi giờ cửa hàng | Category yêu cầu expiry; ngày hôm nay Asia/Ho_Chi_Minh và ngày trước đó | Ngày hôm nay được nhận; ngày trước đó bị từ chối; kiểm thử cố định TimeProvider tại ranh giới ngày |
| TC-REC-42 | LotCode cùng mã nhưng khác Product/Supplier | Chạy riêng hai trường hợp: cùng Supplier/khác Product và cùng Product/khác Supplier | Tạo/tìm Lot riêng theo đúng khóa `(ProductId, SupplierId, LotCode)` |
| TC-REC-43 | Đồng thời tạo cùng Lot | Hai request cùng Product/Supplier/LotCode trên SQL Server | Unique index ngăn Lot trùng; request thua race đọc lại Lot và reuse nếu ExpiryDate khớp, nếu lệch thì conflict |
| TC-REC-44 | Hủy draft rồi tạo draft mới | Purchase DRAFT có Receiving DRAFT; hủy draft hiện tại rồi gửi request tạo draft khác | Receiving cũ CANCELLED, draft mới được tạo, Purchase vẫn DRAFT và chỉ có một Receiving chưa CANCELLED |
| TC-REC-20 | Một Product nhận nhiều lot | Một Receiving có nhiều allocation cho cùng PurchaseLine | Mỗi allocation gắn LotId; tồn từng lot đúng; tổng tồn Product bằng tổng các lot; movement không bị unique constraint chặn sai |
| TC-UNIT-01 | Single product unit | Nhập, tồn và bán cùng một Product | Dùng cùng đơn vị; không có quy đổi/UnitConversions |
| TC-INV-10 | Đọc tồn và nguồn gốc | Có receipt movement | Quantity đúng; movement liên kết Receiving |
| TC-INV-11 | Inventory Adjustment deferred | MVP | Không có API hoặc bảng Adjustment; không coi điều chỉnh tồn/kiểm kê là chức năng đã triển khai |
| TC-INV-12 | Inventory authorization | Cashier/anonymous | 403/401; Admin/Manager/Warehouse đọc được |
| TC-INV-13 | Lot balance and Product aggregate | Product có nhiều lot | Lot balances truy vấn riêng; tổng Product bằng tổng các lot; movement truy xuất lot |
| TC-CASH-06 | One open shift per employee | Hai request mở ca đồng thời cho cùng nhân viên | Tối đa một ca mở được tạo (TECH-020) |
| TC-CASH-07 | Cash refund reconciliation | Refund QR/chuyển khoản ngoài quỹ tiền mặt | Không trừ khỏi tiền mặt kỳ vọng; chỉ refund thực chi từ quỹ được trừ (TECH-021) |

SQLite/TestServer dùng cho logic HTTP/provider-neutral. SQL Server-specific locking, constraint behavior và migration sequence chỉ được tuyên bố đã xác minh khi chạy SQL Server integration test; không dùng SQLite thay thế kiểm chứng đó.

Quy tắc ngày cho Lot mới đã được xác nhận: khi Category yêu cầu expiry, ExpiryDate phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`; không còn pending clarification cho ngày đã qua của Lot mới. Các test này không yêu cầu FIFO/FEFO hoặc cảnh báo expiry nâng cao, vẫn DEFERRED khỏi MVP. Lưu ý: implementation hiện áp quy tắc ngày cho mọi ExpiryDate khác NULL, kể cả Category không yêu cầu expiry; đây là chênh lệch đang chờ quyết định (xem `04-database-design.md`).

## 8. Kết quả kiểm thử Batch 2C (Task 2C-06F, đã được chủ dự án duyệt)

**Môi trường SQL Server:** SQL Server 16.0.4305.5 Developer (container `sql1`, `localhost,1432`); database kiểm thử riêng `BaoMart_IntegrationTest`; login hạn chế `BaoMartTestRunner` (không sysadmin, không truy cập `BaoMart`); 10/10 migration đã áp dụng; `READ_COMMITTED_SNAPSHOT` OFF. Test SQL Server nằm ở `Backend.Tests/SqlServer`, mặc định bị skip; chỉ chạy khi `BAOMART_SQLSERVER_TEST_CONNECTION` trỏ tới database có tên chứa `Test` (guard từ chối `BaoMart`, database hệ thống và MARS).

| Test SQL Server | Kết quả | Deadlock 1205 | Nội dung |
|---|---|---|---|
| TC-08 (`TC08_ConcurrentCreateAndConfirmDoNotDeadlock`) | PASS 3/3 | Không | Create + Confirm đồng thời: cùng Product, khác Product cùng Category, khác Category; mỗi kịch bản `[200×4, 201×4]` |
| TC-01 (Concurrent Lot creation) | PASS 4/4 | Không | Cùng Lot cùng ExpiryDate dùng chung một Lot; khác ExpiryDate trả 409; race unique 2601 được nhận diện và transaction còn dùng được; unique violation không liên quan không bị coi là race |
| TC-02 (Concurrent confirmation) | PASS 2/2 | Không | Cùng Lot và khác Lot của cùng Product, 4 request đồng thời, không mất số lượng |
| TC-07 (Deadlock probe) | PASS 2/2 | Không | 8 create + 8 confirm; đổi Category của Product trong lúc Confirm |
| TC-05 (Version token + rollback) | PASS 1/1 | Không | Ghi đè cũ bị chặn bởi `Version`; transaction rollback khôi phục `QuantityOnHand` và `Version`; không tạo StockMovement giả |
| **Tổng** | **12/12 PASS** | Không | |

- **Không có deadlock 1205 mới** trong các kịch bản trên (đối chiếu `system_health`: không có deadlock report sau thời điểm bắt đầu chạy test). Tám deadlock graph ngày 2026-12-01 05:54:33–05:54:48 UTC là bằng chứng lịch sử của lỗi trước Task 2C-06E (chu trình giữ RangeS-S trên `PK_Receivings` / `IX_StockMovements_ReceivingId` rồi chờ khóa Category).
- **Giới hạn:** đây không phải kiểm thử tải; mỗi kịch bản chạy 4–8 request đồng thời, mỗi test chạy một lần trên database nhỏ với `READ_COMMITTED_SNAPSHOT` OFF. Không suy rộng kết quả cho môi trường bật RCSI hoặc tải lớn.
- **Chưa chạy lại trên code hiện tại:** TC-03, TC-04 (2 test), TC-06 và 9 test guard `RemoveSupplierPaymentsGuardSqlServerTests` chỉ từng chạy (đều pass) trong lần chạy ngoài ý muốn ở Task 2C-06C, trên code trước Task 2C-06E. Chưa có lần chạy được duyệt nào cho các test này trên code hiện tại.
- **Build và regression không dùng SQL Server:** Backend build 0 warning, 0 error; `Backend.Tests` loại trừ test SQL Server: 158/158 PASS (SQLite/TestServer và unit test). Test SQLite chỉ kiểm tra logic ứng dụng, không chứng minh hành vi khóa SQL Server.
- **Sai lệch dữ liệu test đã biết (không phải lỗi mới):** trên `BaoMart_IntegrationTest`, Lot `LOT-VERSION` của lần chạy trước có Inventory = 6, StockMovement = 5, do phiên bản TC-05 cũ (trước khi sửa ở Task 2C-06E) ghi thẳng vào Inventory. Sai lệch tồn tại trước Task 2C-06F và không đổi sau đó. Vì vậy kiểm tra nhất quán toàn database là **24/25**, không phải 25/25. Dữ liệu này không được sửa hoặc xóa khi chưa có phê duyệt.
- **Kiểm tra nhất quán sau 2C-06F (chỉ đọc):** không có tồn âm, movement trùng, Receiving confirm hai lần, tham chiếu mồ côi hay Receiving treo; tổng tồn và tổng movement cùng tăng 74 so với trước test; migration history và schema không đổi.
