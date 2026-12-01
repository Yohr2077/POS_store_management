# 07. Vai trò và phân quyền

## 1. Nguyên tắc
- Áp dụng RBAC (Role-Based Access Control).
- Quyền được kiểm tra tại Backend cho từng API/use case.
- Frontend chỉ dùng quyền để ẩn/hiện menu và nút; không phải lớp bảo mật.
- Quyền nhạy cảm nên tách riêng: xác nhận nhập hàng, hủy đơn, duyệt trả hàng, xem báo cáo tài chính, quản lý người dùng. Inventory Adjustment được DEFERRED khỏi MVP.

## 2. Role hệ thống cố định (đã duyệt)
| RoleCode | RoleName | Mục đích |
|---|---|---|
| `ADMIN` | Admin | Quản trị tài khoản đăng nhập và Role; không có quyền nghiệp vụ cửa hàng |
| `MANAGER` | Manager | Quản lý hoạt động cửa hàng |
| `CASHIER` | Cashier | Bán hàng, thanh toán, ca thu ngân |
| `WAREHOUSE_STAFF` | Warehouse Staff | Nhập hàng, xem tồn kho |

Mỗi User có đúng một Role; một Role có thể được gán cho nhiều User. Không hỗ trợ Role tùy chỉnh hoặc quyền tùy chỉnh từng User.

## 3. Ma trận quyền theo Role (đã duyệt)
Ký hiệu: V = xem, C = tạo, U = cập nhật, D = xóa/ngừng hoạt động, A = duyệt/xác nhận.

| Module | ADMIN | MANAGER | CASHIER | WAREHOUSE_STAFF |
|---|---|---|---|---|
| Dashboard | V | V | Giới hạn | Giới hạn |
| Hồ sơ nhân viên | - | V/C/U/D | - | - |
| Tài khoản và gán Role cố định | V/C/U/D | - | - | - |
| Sản phẩm | - | V/C/U | V | V |
| Khách hàng | - | V/C/U | V/C/U | - |
| Nhà cung cấp | - | V/C/U | - | V |
| Nhập hàng | - | V/C/U/A | - | V/C/U (nháp) |
| Tồn kho và StockMovement | - | V | V giới hạn | V |
| POS/đơn bán | - | V | V/C | - |
| Hủy đơn | - | A | Yêu cầu duyệt | - |
| Trả hàng | - | A | Tạo yêu cầu | - |
| Ca thu ngân | - | V/A | Mở/đóng ca của mình | - |
| Khuyến mãi | - | V/C/U | Áp dụng | - |
| Báo cáo | - | V | Báo cáo ca của mình | Báo cáo kho |
| Audit log | Deferred | Deferred | Deferred | Deferred |

Tách vai trò quản trị (Task 8.5.13 Backend, 8.5.14 Frontend; quyết định D1–D3):
- ADMIN chỉ quản lý tài khoản đăng nhập (`/accounts`): tạo tài khoản, đổi email, đổi Role cố định, khóa/mở khóa và reset mật khẩu. ADMIN không có quyền nghiệp vụ (sản phẩm, nhập hàng, tồn kho, POS, lịch sử bán hàng, hồ sơ nhân viên).
- MANAGER quản lý hồ sơ nhân viên (`/employees`): xem, tạo, sửa `FullName`/`PhoneNumber`, khóa/mở khóa hồ sơ. MANAGER không xem hoặc sửa email, Role, trạng thái tài khoản hay mật khẩu; API chỉ trả `HasAccount` để biết hồ sơ đã có tài khoản hay chưa.
- CASHIER và WAREHOUSE_STAFF không truy cập hồ sơ nhân viên lẫn tài khoản.
- Một Employee có thể chưa có User; một User luôn gắn với đúng một Employee; mỗi Employee có tối đa một User.
- Tạo Employee và tạo User là hai quy trình riêng: MANAGER tạo hồ sơ (`POST /employees`, chỉ `fullName`/`phoneNumber`); sau đó ADMIN tạo tài khoản cho hồ sơ đang hoạt động và chưa có tài khoản (`POST /accounts` với `employeeId`, `email`, `password`, `roleCode`).
- Để chọn hồ sơ khi tạo tài khoản (Task 8.5.15.1), ADMIN chỉ được đọc `GET /accounts/available-employees?page&pageSize` (policy `ManageAccounts`; pageSize tối đa 100, mặc định 100): chỉ Employee đang hoạt động và chưa có User, mỗi dòng chỉ có `employeeId`, `fullName`, `phoneNumber`. ADMIN vẫn không được gọi `GET /employees`. Danh sách chỉ để chọn; `POST /accounts` vẫn kiểm tra lại trong transaction rằng Employee tồn tại, đang hoạt động và chưa có User. Khi hai yêu cầu tạo đồng thời cho cùng Employee, yêu cầu thua (vi phạm `IX_Users_EmployeeId`) nhận 409 "The employee already has an account."; vi phạm `IX_Users_Email` vẫn nhận 409 "Email is already in use.".
- `Employees.IsActive` và `Users.IsActive` độc lập: khóa hồ sơ không khóa tài khoản và ngược lại. Đăng nhập chỉ kiểm tra `Users.IsActive`; Employee bị khóa vẫn đăng nhập được nếu User còn hoạt động nhưng không dùng được POS.

WAREHOUSE_STAFF không xác nhận nhập hàng. Inventory Adjustment/stocktake được DEFERRED khỏi MVP; policy `ApproveInventoryAdjustment` không đồng nghĩa có API/workflow. Không có chức năng tạo/quản lý Role tùy chỉnh hoặc quyền tùy chỉnh. Cột SALES cũ không được chuyển sang Role khác vì SALES không thuộc danh mục Role đã duyệt.

Theo ADR-038, Employee chỉ có các trường hồ sơ `FullName`, `PhoneNumber` và `IsActive` ngoài `EmployeeId`. Chỉ MANAGER tạo hồ sơ, sửa `FullName`/`PhoneNumber` và khóa/mở khóa hồ sơ; Backend không còn đồng bộ trạng thái Employee sang User. Chỉ ADMIN được đổi login Email, Role cố định, trạng thái account hoặc reset mật khẩu nhân viên khác; ADMIN không reset mật khẩu chính mình bằng endpoint quản lý. Không được vô hiệu hóa hoặc hạ Role ADMIN cuối cùng còn hoạt động.

## 4. Mô hình lưu trữ và thực thi quyền
- Không tạo bảng `Permissions`, `UserRoles` hoặc `RolePermissions`.
- RoleCode chỉ thuộc một trong bốn giá trị cố định nêu trên; không hỗ trợ custom Role hoặc cấp quyền tùy chỉnh theo User.
- Backend là nguồn quyết định cuối cùng và tra Role từ database theo định danh User; JWT không chứa Role claim.
- Frontend chỉ phản ánh quyền để ẩn/hiện giao diện, không thay thế kiểm tra quyền tại Backend.

### 4.1 Authorization policies cố định

Backend cung cấp các policy dùng chung sau; mỗi request tra Role hiện tại từ database theo UserId trong claim `sub`, không cache kết quả và chỉ cấp quyền khi Role tồn tại, đang active và là system role.

| Policy | Role được phép |
|---|---|
| `AdminOnly` | ADMIN |
| `ManageEmployees` | MANAGER |
| `ManageAccounts` | ADMIN |
| `ViewProducts` | MANAGER, CASHIER, WAREHOUSE_STAFF |
| `ManageProducts` | MANAGER |
| `ManagePurchasing` | MANAGER, WAREHOUSE_STAFF |
| `ConfirmReceiving` | MANAGER |
| `ManageInventoryDraft` | MANAGER, WAREHOUSE_STAFF (reserved; Inventory Adjustment deferred) |
| `ApproveInventoryAdjustment` | MANAGER (reserved; Inventory Adjustment deferred) |
| `AccessPOS` | MANAGER, CASHIER |
| `ApproveReturn` | MANAGER |
| `ExecuteRefund` | MANAGER |
| `ManagePromotions` | MANAGER |
| `ViewFinancialReports` | MANAGER |
| `ViewInventoryReports` | MANAGER, WAREHOUSE_STAFF |

Từ Task 8.5.13, ADMIN không thuộc policy nghiệp vụ nào; chỉ `AdminOnly` và `ManageAccounts` cho phép ADMIN. Xem lịch sử bán hàng của mọi nhân viên (`CanViewAllSales`) chỉ dành cho MANAGER. `ManageEmployees` chỉ bao phủ hồ sơ nhân viên, không bao gồm quản lý tài khoản hoặc Role; `ManageAccounts` chỉ dành cho ADMIN. Với `ManagePurchasing`, WAREHOUSE_STAFF được tạo/sửa đơn mua hàng nháp và ghi nhận số lượng thực nhận nhưng không được xác nhận nhận hàng. `ManageInventoryDraft` và `ApproveInventoryAdjustment` hiện chỉ là policy definitions; nghiệp vụ Inventory Adjustment được DEFERRED khỏi MVP, không có API hoặc bảng và không có thao tác tạo/sửa/duyệt tồn khả dụng. `ApproveReturn` và `ExecuteRefund` là hai policy tách biệt. Không dùng policy Role-only để bảo vệ đơn hàng của nhân viên; module Orders phải bổ sung kiểm tra ownership như `Order.UserId` khi triển khai.

### 4.2 Catalog API Batch 2B
| Module/operation | Policy | Role |
|---|---|---|
| Category read/write/status | `ManageProducts` | MANAGER |
| Product read | `ViewProducts` | MANAGER, CASHIER, WAREHOUSE_STAFF |
| Product create/update/status | `ManageProducts` | MANAGER |
| Supplier read | `ManagePurchasing` | MANAGER, WAREHOUSE_STAFF |
| Supplier create/update/status | `ManageProducts` | MANAGER |

Các quyền này được kiểm tra tại Backend. WAREHOUSE_STAFF không được quản lý Category/Product/Supplier; quyền xem Product và Supplier chỉ là đọc.

### 4.3 Purchase, Receiving và Inventory (Batch 2C)
| Module/operation | Policy | Role |
|---|---|---|
| Purchase list/detail/create/update draft | `ManagePurchasing` | MANAGER, WAREHOUSE_STAFF |
| Cancel draft Purchase | `ConfirmReceiving` | MANAGER |
| Create/edit receiving draft | `ManagePurchasing` | MANAGER, WAREHOUSE_STAFF |
| Cancel Receiving DRAFT to recreate it; Purchase remains DRAFT | `ManagePurchasing` | MANAGER, WAREHOUSE_STAFF |
| Cancel zero-receipt Receiving and its Purchase | `ConfirmReceiving` | MANAGER |
| Cancel/edit CONFIRMED Receiving | Denied | Không vai trò nào được phép |
| Confirm receiving | `ConfirmReceiving` | MANAGER |
| Inventory by lot/product and movement reads | `ViewInventoryReports` | MANAGER, WAREHOUSE_STAFF |

WAREHOUSE_STAFF không thể tự xác nhận nhập, nhưng được hủy Receiving DRAFT để tạo lại; thao tác này giữ Purchase ở DRAFT. Chỉ MANAGER được hủy cả Receiving và Purchase khi tổng nhận bằng 0; không tạo Inventory/StockMovement. Không vai trò nào được sửa/hủy Receiving CONFIRMED qua API hủy draft. Một Purchase có tối đa một Receiving CONFIRMED; có thể nhận thiếu trong giới hạn OrderedQuantity, tồn tăng theo thực nhận, và không nhận phần thiếu sau khi Purchase đã RECEIVED. Không có quyền/API ghi nhận thanh toán nhà cung cấp; xác nhận không phụ thuộc payment. CASHIER không gọi trực tiếp Inventory API trong Batch 2C; “xem tồn giới hạn” trong ma trận được dành cho luồng POS, không cho truy vấn toàn kho. Inventory Adjustment/stocktake được DEFERRED, không được biểu diễn như chức năng đã triển khai.

LotCode identity theo `(ProductId, SupplierId, LotCode)`, trim/casing lưu trữ và unique comparison không phân biệt hoa/thường đã được xác nhận. API đọc tồn theo Lot (`GET /inventory`, `/inventory/{productId}` với `lots[]`, và movement có `lotId/lotCode/expiryDate`) đã triển khai ở Task 2C-05 dưới policy `ViewInventoryReports`; policy của các route Batch 2C ở bảng trên khớp source (đối chiếu Task 2C-07). `Category.RequiresExpiryDate` và các quy tắc chuyển Category/Product đã được xác nhận; Backend kiểm tra trong transaction/concurrency protocol khi đồng thời có thay đổi tồn. Khi Category yêu cầu expiry, ExpiryDate của Lot được nhận phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`; Receiving không được sửa ExpiryDate của Lot đã tồn tại.

### 4.4 Frontend (Task 8.5.14)
Role lấy từ `GET /auth/me`, chỉ giữ trong bộ nhớ (không lưu storage). Menu ẩn theo Role và route được chặn bằng `RequireRole` (trang 403, không gọi API) khi Role không được phép hoặc không xác định được; Backend vẫn là lớp kiểm tra cuối cùng.

| Màn hình | ADMIN | MANAGER | CASHIER | WAREHOUSE_STAFF |
|---|---|---|---|---|
| Tổng quan | Có | Có | Có | Có |
| Nhân viên (`/employees`) | 403 | Có | 403 | 403 |
| Tài khoản (`/accounts`) | Có | 403 | 403 | 403 |
| Menu nghiệp vụ (Sản phẩm, Danh mục, Nhà cung cấp, Nhập hàng, Tồn kho, POS, Lịch sử bán hàng) | Ẩn | Có | Có (Backend giới hạn theo policy) | Có (Backend giới hạn theo policy) |

Tạo tài khoản (Task 8.5.15.1): ADMIN chọn nhân viên từ danh sách thả xuống lấy từ `GET /accounts/available-employees` (hiển thị họ tên và số điện thoại; giá trị gửi đi là `employeeId`). MVP chỉ hiển thị 100 hồ sơ đầu tiên theo họ tên, kèm ghi chú khi có nhiều hơn. Trang Nhân viên của MANAGER không còn hiển thị `EmployeeId`.

## 5. Quy tắc bảo vệ
- Không cho người dùng tự cấp quyền cho chính mình.
- Không cho vô hiệu hóa tài khoản ADMIN cuối cùng.
- Danh mục bốn Role hệ thống là cố định; không tạo Role tùy chỉnh và không xóa Role đang được User tham chiếu.
- Các quyền duyệt và quyền thực hiện nên tách biệt khi cần kiểm soát nội bộ.
- Mọi thay đổi vai trò/quyền cần AuditLog khi module này được phê duyệt triển khai.
- **MVP (ADR-038):** AuditLog được hoãn; Batch 2A không tạo bảng/entity/migration AuditLogs và không dùng hệ thống logging khác thay thế. Không tuyên bố các thao tác account/Employee trong Batch 2A đã được audit.

## 6. Quyền liên quan thanh toán QR và trả hàng
- Thu ngân được xác nhận khoản thanh toán QR sau khi tự kiểm tra giao dịch ngân hàng; thao tác phải lưu người xác nhận và thời điểm. AuditLog được hoãn trong MVP.
- Nhân viên được tạo yêu cầu trả trong giới hạn chính sách; lý do lỗi cửa hàng bắt buộc có ảnh/bằng chứng.
- Trường hợp ngoài chính sách phải có quyền duyệt ngoại lệ.
- Quyền duyệt trả hàng và quyền thực hiện/ghi nhận hoàn tiền cần được kiểm soát riêng theo vai trò được cấu hình; AuditLog được hoãn trong MVP.
- Khi hoàn đơn thanh toán kết hợp, nhân viên không được tự thay đổi phương thức/tỷ lệ hoàn khác với phân bổ theo Payment gốc.
