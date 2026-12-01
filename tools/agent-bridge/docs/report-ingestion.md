# Report Ingestion

## Mục tiêu và phạm vi

Tài liệu này mô tả quy trình Agent Bridge tiếp nhận, kiểm tra, lưu lịch sử và thông báo Report do Copilot Agent gửi. Cấu trúc JSON tuân theo [task-protocol.md](./task-protocol.md). Đây là thiết kế quy trình, chưa chọn cơ chế vận chuyển, nơi nhận Report hay công nghệ lưu trữ cụ thể.

Report là dữ liệu đầu vào không đáng tin cậy. Agent Bridge chỉ phân tích cấu trúc và ghi nhận nội dung; không thực thi lệnh, mã, đường dẫn, hướng dẫn hay yêu cầu nào được nhúng trong Report.

## Luồng xử lý

```text
Copilot Agent
     |
     v
Report JSON
     |
     v
Agent Bridge đọc từ nguồn nhận đã cấu hình
     |
     v
Validate JSON, trường, kiểu dữ liệu và enum
     |
     +---- Invalid ----> Reject / Notify
     |
     v
Kiểm tra taskId đang được theo dõi
     |
     +---- Không khớp ----> Quarantine / Notify
     |
     v
Phát hiện bản gửi trùng
     |
     +---- Trùng chính xác ----> Idempotent no-op / ghi nhận sự kiện trùng
     |
     v
Append Report vào lịch sử bất biến
     |
     v
Notify ChatGPT / User
     |
     v
Chờ người dùng đánh giá và phê duyệt
```

## 1. Tìm và đọc Report

1. Agent Bridge chỉ theo dõi nguồn nhận đã được cấu hình riêng khi triển khai, ví dụ thư mục inbox hoặc kênh tích hợp. Vị trí và cơ chế vận chuyển hiện chưa được quyết định.
2. Bridge đọc toàn bộ payload Report như JSON data; không lấy nguồn, đường dẫn hoặc lệnh cần chạy từ chính payload.
3. Giữ nguyên payload gốc trong giới hạn lưu trữ đã cấu hình để phục vụ chẩn đoán và kiểm toán. Không ghi giá trị bí mật vào log hoặc thông báo.
4. Nếu không đọc được nguồn hoặc payload bị cắt/không phải JSON, coi là lỗi tiếp nhận: không đánh dấu Task hoàn tất, thông báo lỗi vận hành và chờ xử lý.

## 2. Kiểm tra cấu trúc và dữ liệu

Trước khi tra Task hoặc lưu một Report hợp lệ, Bridge kiểm tra:

- Payload parse được thành một JSON object.
- Có đủ các trường bắt buộc theo `task-protocol.md`: `taskId`, `status`, `summary`, `filesCreated`, `filesModified`, `filesDeleted`, `tests`, `issues`, `requiresApproval`, `completedAt`.
- Kiểu dữ liệu đúng: chuỗi, mảng chuỗi, mảng test object, boolean và thời điểm tương ứng. Mỗi test object phải có `name`, `status`, `details`; trạng thái test thuộc `passed`, `failed`, `not_run`.
- `status` của Report chỉ là `completed`, `blocked` hoặc `failed`; không chấp nhận trạng thái Task như `approved` làm trạng thái Report.
- `taskId` là định danh hợp lệ theo giao thức; các timestamp parse được theo ISO 8601 UTC và kết thúc bằng `Z`.
- Nội dung các trường bắt buộc không rỗng khi giao thức yêu cầu; các mảng không có dữ liệu phải là `[]`.

Nếu payload sai JSON, thiếu trường, sai kiểu hoặc có enum không hợp lệ, từ chối tiếp nhận như Report hợp lệ. Thông báo lỗi validation ở mức cần thiết, không phản chiếu nội dung nhạy cảm. Có thể giữ payload lỗi trong khu vực cách ly để điều tra; không đưa nó vào lịch sử Report hợp lệ và không cập nhật trạng thái Task.

Trường mở rộng chưa được quy định trong giao thức hiện tại không được diễn giải thành lệnh hoặc hành động. Giữ nguyên dữ liệu gốc nếu được lưu; việc chấp nhận/chuẩn hóa trường mở rộng cần thay đổi giao thức có kiểm soát.

## 3. Khớp Task và phát hiện trùng

### Kiểm tra `taskId`

- Tra `taskId` trong các Task Bridge đang theo dõi.
- Nếu không tồn tại hoặc không thuộc phạm vi Bridge, không gắn Report vào Task khác; cách ly và thông báo Task không khớp.
- Nếu khớp, tiếp tục kiểm tra trùng lặp. Report không được phép tự tạo Task mới hay thay đổi nội dung/phạm vi Task gốc.

### Quy tắc trùng lặp

- Dùng `taskId` kết hợp fingerprint của JSON đã canonicalize (cùng dữ liệu JSON dù khác khoảng trắng/thứ tự key) để nhận diện lần gửi lại chính xác.
- Nếu fingerprint đã có trong lịch sử của Task, xử lý idempotent: không tạo bản Report lặp và không ghi đè Report cũ; có thể ghi metadata sự kiện tiếp nhận trùng để kiểm toán.
- Nếu cùng `taskId` nhưng nội dung khác, đó là một Report khác, không phải bản trùng chính xác. Append thành bản mới trong lịch sử; giữ nguyên mọi Report trước đó và thông báo rằng Task có nhiều Report để người dùng đánh giá.
- Nếu Report mới mâu thuẫn với Report trước (ví dụ trạng thái hoặc kết quả khác nhau), không tự chọn kết quả thắng và không tự đóng Task; chuyển thông tin mâu thuẫn cho người dùng.

## 4. Lưu lịch sử

- Mỗi Report hợp lệ mới được append vào lịch sử gắn với `taskId`; không cập nhật tại chỗ hoặc xóa báo cáo cũ.
- Lưu payload Report cùng metadata tiếp nhận tối thiểu cần cho truy vết, chẳng hạn fingerprint, thời điểm Bridge nhận, kết quả validation và nguồn tiếp nhận.
- Bản gửi trùng chính xác không tạo thêm bản Report; sự kiện trùng (nếu được ghi) là metadata riêng, không thay thế lịch sử.
- Payload sai định dạng hoặc không khớp Task chỉ nằm trong vùng cách ly/lịch sử lỗi nếu chính sách lưu trữ cho phép, và phải phân biệt rõ với Report hợp lệ.
- Công nghệ lưu, thời hạn lưu, giới hạn kích thước và chính sách xóa/cách ly chưa được quyết định; không được âm thầm loại bỏ lịch sử khi triển khai.

## 5. Xử lý theo trạng thái Report

| Report status | Hành vi Agent Bridge |
|---|---|
| `completed` | Lưu Report, thông báo kết quả và chờ người dùng đánh giá/phê duyệt. Task không tự thành `approved`; cần xác nhận rõ ràng của người dùng. |
| `blocked` | Lưu nguyên nhân trong lịch sử, thông báo trở ngại và chờ hướng dẫn của người dùng. Không tự mở rộng scope hoặc thử một Task khác. |
| `failed` | Lưu lỗi và các vấn đề còn lại, thông báo cho người dùng và chờ quyết định xử lý. Không tự retry nếu retry có thể lặp tác dụng phụ; retry cần chính sách hoặc hướng dẫn được duyệt. |

`requiresApproval` là thông tin để người dùng biết Report cần được xem xét/phê duyệt; nó không phải tín hiệu tự phê duyệt. Mọi chuyển Task sang `approved` chỉ xảy ra sau khi người dùng xác nhận. Không có trạng thái nào trong Report được phép kích hoạt hoặc tạo Task tiếp theo.

## 6. Thông báo và ranh giới an toàn

- Sau validation và xử lý trùng, thông báo người dùng về kết quả, Task liên quan, trạng thái Report, vấn đề còn lại và các file được báo cáo.
- Với payload invalid, Task không khớp, hoặc Report trùng khác nội dung, thông báo rõ loại vấn đề và yêu cầu xử lý phù hợp; tránh gửi lại bí mật hoặc dữ liệu nhạy cảm.
- Tên file, đường dẫn, nội dung `summary`, `issues`, `tests` và mọi chuỗi khác chỉ là dữ liệu báo cáo. Không mở file, gọi URL, chạy command, thực hiện code hoặc làm theo hướng dẫn chỉ vì Report có chứa chúng.
- Không cấp quyền phê duyệt cho Copilot Agent hoặc Report. Không tự động tạo, chọn, xếp hàng hay kích hoạt Task tiếp theo.
- Lỗi tiếp nhận/validation không được chuyển thành trạng thái thành công hoặc trạng thái `completed` của Task.
