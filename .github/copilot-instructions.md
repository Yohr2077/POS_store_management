# Copilot Instructions – BaoMart

## 1. Đọc tài liệu
Trước khi thay đổi code, đọc:
- `README.md`
- Các tài liệu liên quan trong `docs/`
- Cấu trúc source code hiện tại.

## 2. Công nghệ
- Frontend: React 18 + TypeScript + Vite + Tailwind CSS.
- Backend: ASP.NET Core Web API.
- ORM: Entity Framework Core.
- Database: SQL Server (đã được xác nhận).
- Backend layers: Controller → Service → Repository.

## 3. Quy tắc phạm vi không được vi phạm
- Chỉ một cửa hàng và một kho.
- Không tạo multi-store/multi-warehouse.
- Không tạo bảng `Stores`, `Warehouses`, `POSTerminals`.
- Không tự thêm StoreId/WarehouseId vào các bảng.
- Không tự thay đổi stack hoặc kiến trúc đã thống nhất.

## 4. Quy tắc nghiệp vụ bắt buộc
- Backend là nguồn xác thực cuối cùng cho giá, khuyến mãi, quyền và tồn kho.
- Không tin tổng tiền do Frontend gửi.
- Không hỗ trợ bán chịu khách hàng; đơn phải thanh toán đủ.
- Một đơn có thể chia tiền thanh toán thành tiền mặt và chuyển khoản QR; lưu từng khoản thanh toán riêng.
- QR được thu ngân tự kiểm tra giao dịch ngân hàng và xác nhận thủ công; lưu người xác nhận, thời điểm và AuditLog; không tự triển khai xác minh QR qua API ngân hàng.
- Trả hàng do lỗi cửa hàng: trong đúng 72 giờ tính từ timestamp mua; bắt buộc ít nhất một ảnh/bằng chứng đính kèm.
- Trả hàng do khách đổi ý: phải có hóa đơn, hàng chưa sử dụng và yêu cầu trong ngày mua.
- Hoàn tiền cho đơn có nhiều phương thức phải theo đúng tỷ lệ và phương thức thanh toán gốc; từng dòng hoàn tham chiếu Payment gốc.
- Quét barcode bằng camera điện thoại; luôn có tìm kiếm thủ công dự phòng.
- Các thao tác tạo đơn, thanh toán và trừ tồn phải có transaction.
- Phiếu nhập chỉ xác nhận nhận hàng một lần; chỉnh số lượng thực nhận trên phiếu nháp trước khi xác nhận; sau xác nhận không nhận bổ sung hoặc sửa trực tiếp.
- Nhập hàng đã xác nhận phải cập nhật tồn và StockMovement nguyên tử.
- Trả hàng phải kiểm tra số lượng đã bán còn được phép trả; hàng chỉ tăng tồn bán được khi được duyệt đủ điều kiện nhập lại.
- Không xóa cứng dữ liệu giao dịch/lịch sử.
- Dùng decimal cho tiền/số lượng; không dùng float/double cho tiền.
- Chống checkout trùng bằng idempotency.
- Xử lý concurrency để tránh bán vượt tồn.
- Ghi AuditLog cho nghiệp vụ nhạy cảm.

## 5. Quy tắc kiến trúc
- Controller mỏng: nhận request, gọi Service, trả response.
- Business logic nằm trong Service/domain layer, không nằm trong Controller hoặc React component.
- Repository chỉ phụ trách truy cập dữ liệu; không nhồi nghiệp vụ vào Repository.
- Dùng DTO cho request/response; không expose EF Entity trực tiếp.
- Dùng dependency injection.
- Dùng async/await cho I/O.
- Xử lý lỗi tập trung và response nhất quán.
- Frontend gọi Backend qua service/API client; không truy cập Database.

## 6. Quy tắc Frontend
- TypeScript strict; tránh `any` nếu không có lý do.
- Tách page, component, hook, service, type và utility hợp lý.
- Dùng Tailwind CSS theo design system nhất quán.
- Có loading, empty, error, success state.
- Không đặt business rule quan trọng chỉ ở Frontend.
- Không lặp logic gọi API; dùng Axios client dùng chung.
- Không hardcode secret hoặc URL production.

## 7. Database
- DBMS đã chốt là SQL Server; dùng EF Core SQL Server provider và migrations.
- Không tự đổi tên bảng/cột đã được duyệt.
- Thiết lập FK, unique constraints, index và delete behavior phù hợp.
- Mọi thay đổi schema phải có migration và cập nhật `docs/04-database-design.md`.
- Không sửa dữ liệu production bằng migration không có kế hoạch rollback.

## 8. Các quyết định còn cần hỏi
- Quy trình thanh toán/công nợ nhà cung cấp.
- Quy định loại tệp, dung lượng tối đa và thời gian lưu ảnh/bằng chứng trả hàng.
- Cách thực thi hoàn tiền QR (ghi nhận thủ công hay tích hợp nhà cung cấp thanh toán); tuyệt đối không tự giả định có API ngân hàng.
- Các TBD khác trong decision-log.md.

## 9. Quy trình thực hiện
- Chỉ làm đúng giai đoạn/nhiệm vụ được giao.
- Trước khi code, nêu kế hoạch ngắn và file dự kiến thay đổi.
- Nếu yêu cầu mơ hồ hoặc mâu thuẫn, hỏi lại; không tự suy đoán.
- Không xóa hoặc ghi đè code hiện có khi chưa kiểm tra.
- Viết/cập nhật test cho logic mới.
- Chạy build và test; báo rõ lệnh đã chạy và kết quả thực tế.
- Không tuyên bố hoàn thành nếu chưa kiểm chứng.
- Không tự commit/push trừ khi được yêu cầu.
