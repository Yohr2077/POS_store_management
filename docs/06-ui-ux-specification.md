# 06. Đặc tả UI/UX

## 1. Định hướng
- Giao diện quản trị ưu tiên desktop, rõ ràng, thao tác nhanh.
- POS tối ưu tốc độ nhập sản phẩm và thanh toán.
- Dùng React + TypeScript + Tailwind CSS.
- Tái sử dụng component và design token; tránh mỗi trang tự định nghĩa một kiểu.
- Trạng thái loading, empty, error, success phải được thiết kế.

## 2. Layout tổng thể
- Sidebar: điều hướng module.
- Header: tiêu đề trang, breadcrumb (nếu cần), thông tin người dùng và thao tác nhanh.
- Main content: nội dung theo module.
- Modal/Drawer: tạo/sửa/xem chi tiết khi phù hợp.
- Toast: thông báo kết quả thao tác.

## 3. Điều hướng đề xuất
1. Tổng quan
2. Bán hàng (POS)
3. Đơn hàng
4. Sản phẩm
5. Danh mục
6. Nhập hàng
7. Tồn kho/kiểm kê
8. Khách hàng
9. Nhà cung cấp
10. Khuyến mãi
11. Ca thu ngân
12. Báo cáo
13. Nhân viên và phân quyền
14. Cài đặt

Menu phải được lọc theo quyền, nhưng API vẫn phải tự kiểm tra quyền.

## 4. Màn hình chính
### Đăng nhập
- Trường tài khoản và mật khẩu.
- Hiển thị lỗi validation.
- Loading khi gửi.
- Không hiển thị chi tiết lỗi bảo mật nhạy cảm.

### Dashboard
- Bộ lọc thời gian.
- KPI doanh thu, đơn hàng, giá trị đơn trung bình, hàng sắp hết.
- Biểu đồ doanh thu và danh sách hoạt động gần đây.
- Định nghĩa KPI theo `03-business-rules.md`.

### Danh sách sản phẩm
- Tìm kiếm, lọc danh mục/trạng thái.
- Bảng có phân trang.
- Tạo/sửa sản phẩm bằng form.
- Trường bắt buộc và lỗi hiển thị cạnh trường.
- Không cho xóa cứng sản phẩm có giao dịch.

### POS
- Khu vực quét mã vạch bằng camera điện thoại hoặc tìm kiếm thủ công và danh sách sản phẩm.
- Giỏ hàng hiển thị tên, số lượng, đơn giá, thành tiền.
- Chọn khách hàng/khách lẻ.
- Khu vực tổng tiền, khuyến mãi và thanh toán; cho phép nhập số tiền tiền mặt và phần còn lại thanh toán QR chuyển khoản.
- Khóa nút thanh toán trong lúc request đang xử lý.
- Nếu không cấp quyền camera hoặc camera lỗi, hiển thị hướng dẫn và giữ chức năng tìm kiếm thủ công.
- Màn hình xác nhận thanh toán thể hiện rõ từng khoản tiền mặt/chuyển khoản QR và trạng thái xác minh.
- Với khoản QR, hiển thị trạng thái chờ thu ngân kiểm tra; chỉ chuyển thành đã xác nhận sau thao tác thủ công của thu ngân. Ghi nhận người xác nhận và thời điểm.
- Hiển thị rõ lỗi hết hàng/xung đột và cho phép tải lại dữ liệu.
- Không tự xem thanh toán thành công cho đến khi Backend xác nhận.

### Nhập hàng
- Chọn nhà cung cấp.
- Thêm dòng sản phẩm, số lượng, đơn giá.
- Hiển thị tổng tiền.
- Có trạng thái nháp/đã nhận/đã hủy theo nghiệp vụ.
- Phiếu nháp cho phép sửa số lượng để khớp số lượng thực nhận trước khi xác nhận.
- Xác nhận nhận hàng một lần duy nhất; sau xác nhận khóa chỉnh sửa và không có thao tác nhận bổ sung trên cùng phiếu.
- Chỉ thao tác nhận hàng khi có quyền.

### Tồn kho
- Bảng tồn theo sản phẩm/biến thể.
- Cảnh báo tồn thấp.
- Lịch sử nhập/xuất.
- Kiểm kê có màn hình nhập số lượng thực tế và xác nhận chênh lệch.

### Đơn hàng và trả hàng
- Tìm theo mã đơn, khách hàng, thời gian, trạng thái.
- Chi tiết đơn có snapshot hàng hóa và thanh toán.
- Trả hàng phải hiển thị số lượng đã bán, đã trả và còn đủ điều kiện trả.

### Ca thu ngân
- Mở ca với tiền đầu ca.
- Trong ca hiển thị thu/chi và tiền mặt kỳ vọng.
- Đóng ca nhập tiền thực đếm và xem chênh lệch.

## 5. Component dùng chung
- Button, Input, Select, Checkbox, Radio.
- Modal, Drawer, Dropdown, Tooltip.
- DataTable, Pagination, SearchInput, FilterBar.
- Badge trạng thái, ConfirmDialog.
- FormField, DateRangePicker.
- LoadingSpinner/Skeleton, EmptyState, ErrorState.
- Toast/Notification.

## 6. Trạng thái giao diện
Mọi trang tải dữ liệu cần có:
- Loading: skeleton hoặc spinner phù hợp.
- Empty: thông báo chưa có dữ liệu và CTA nếu được phép.
- Error: thông báo có thể hiểu, nút thử lại.
- Success: xác nhận thao tác.
- Disabled: giải thích khi thao tác không khả dụng.

## 7. Responsive và accessibility
- Desktop là ưu tiên do đặc thù POS/quản trị.
- Hỗ trợ tablet ở các màn hình quản lý.
- Form có label; thao tác bàn phím cơ bản; focus rõ ràng.
- Không dùng màu sắc làm tín hiệu duy nhất cho trạng thái.
- Bảng có cách xử lý màn hình hẹp phù hợp.

## 8. Giao diện trả hàng
- Bắt buộc tìm đơn gốc/hóa đơn trước khi tạo phiếu trả.
- Chọn nhóm lý do: lỗi từ phía cửa hàng hoặc khách đổi ý.
- Nếu lỗi từ cửa hàng: hiển thị thời hạn đúng 72 giờ tính từ thời điểm mua; hiển thị thời điểm hết hạn cụ thể và danh sách lý do hợp lệ.
- Với lỗi từ cửa hàng, bắt buộc chụp ảnh hoặc tải lên ít nhất một ảnh/bằng chứng trước khi gửi yêu cầu trả; hiển thị danh sách tệp, trạng thái tải lên và cho phép xem lại.
- Nếu khách đổi ý: yêu cầu hóa đơn, xác nhận hàng chưa sử dụng và chỉ cho phép trong ngày mua.
- Hiển thị số lượng đã bán, đã trả, còn được trả và số tiền dự kiến hoàn.
- Nếu đơn thanh toán kết hợp, màn hình hoàn tiền hiển thị các khoản phân bổ theo đúng tỷ lệ và phương thức gốc (ví dụ tiền mặt/QR); không cho nhân viên tự đổi phương thức hoàn.
