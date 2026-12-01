# 01. Tổng quan dự án BaoMart

## 1. Mục tiêu
BaoMart là ứng dụng web quản lý bán hàng tích hợp POS dành cho một cửa hàng bán lẻ. Hệ thống hỗ trợ quản lý hàng hóa, khách hàng, nhà cung cấp, nhập hàng, tồn kho, bán hàng tại quầy, thanh toán, trả hàng, ca thu ngân và báo cáo.

Mục tiêu chính:
- Tập trung dữ liệu bán hàng và tồn kho.
- Giảm thao tác thủ công tại quầy.
- Theo dõi được lịch sử nhập, xuất và điều chỉnh tồn.
- Kiểm soát hoạt động theo tài khoản và quyền nhân viên.
- Cung cấp số liệu phục vụ quản lý cửa hàng.

## 2. Phạm vi
### Trong phạm vi
- Xác thực và quản lý người dùng/nhân viên.
- Vai trò và quyền hạn.
- Danh mục, thương hiệu, đơn vị tính, sản phẩm, biến thể và hình ảnh.
- Khách hàng và nhóm khách hàng.
- Nhà cung cấp và quan hệ cung cấp sản phẩm.
- Đơn nhập hàng và nhận hàng.
- Tồn kho, lịch sử biến động kho và kiểm kê.
- POS, đơn bán, chi tiết đơn, thanh toán và hóa đơn.
- Khuyến mãi/mã giảm giá.
- Trả hàng và hoàn tiền.
- Mở ca, giao dịch tiền mặt và đóng ca.
- Dashboard, báo cáo và nhật ký hoạt động.

### Ngoài phạm vi hiện tại
- Quản lý nhiều cửa hàng/chi nhánh.
- Quản lý nhiều kho.
- Đồng bộ sàn thương mại điện tử.
- Ứng dụng mobile native.
- Kế toán tổng hợp/thuế điện tử chuyên sâu.
- Tích hợp thiết bị ngoại vi hoặc cổng thanh toán thực tế nếu chưa có yêu cầu.
- Quản lý nhiều máy POS/terminal như một thực thể nghiệp vụ riêng.

## 3. Người dùng mục tiêu
- Chủ cửa hàng/Quản trị viên.
- Quản lý cửa hàng.
- Thu ngân.
- Nhân viên bán hàng.
- Nhân viên kho.

Danh sách vai trò và quyền chi tiết nằm trong `07-roles-permissions.md`.

## 4. Kiến trúc công nghệ
| Thành phần | Công nghệ |
|---|---|
| Frontend | React 18 + TypeScript + Vite |
| Styling | Tailwind CSS |
| Routing | React Router |
| HTTP client | Axios |
| Backend | ASP.NET Core Web API |
| ORM | Entity Framework Core |
| Database | SQL Server |

Backend tổ chức theo luồng Controller → Service → Repository → DbContext/Database. Controller tiếp nhận HTTP và trả kết quả; Service thực hiện nghiệp vụ; Repository/EF Core truy cập dữ liệu.

## 5. Ràng buộc kiến trúc
- Một cửa hàng, một kho.
- Không thêm `StoreId`, `WarehouseId` vào mọi bảng chỉ để mở rộng tương lai.
- Không tạo bảng `Stores`, `Warehouses`, `POSTerminals` trong phạm vi hiện tại.
- Backend là nơi thực thi và xác thực quy tắc nghiệp vụ.
- Frontend không kết nối trực tiếp Database.
- Mọi thao tác quan trọng phải xác thực người dùng và quyền.
- Các thao tác nhiều bước ảnh hưởng tiền/tồn kho phải chạy trong transaction.

## 6. Giả định cần xác nhận
| Mã | Nội dung | Trạng thái |
|---|---|---|
| A01 | SQL Server là DBMS chính thức | Đã thống nhất |
| A02 | Giá bán/giá nhập dùng VND | Đề xuất |
| A03 | Hệ thống dùng múi giờ Asia/Ho_Chi_Minh | Đề xuất |
| A04 | Có thể bán sản phẩm không quản lý biến thể | TBD |
| A05 | Có cho phép bán chịu/công nợ khách hàng không | Không – đơn phải thanh toán đủ trước khi hoàn tất |
| A06 | Có cho phép nhập hàng chưa thanh toán nhà cung cấp không | TBD |
| A07 | Có tích hợp máy in hóa đơn/máy quét mã vạch không | TBD |
| A08 | Có hỗ trợ nhiều phương thức thanh toán trong một đơn không | Có – tiền mặt + QR, lưu từng khoản riêng |
