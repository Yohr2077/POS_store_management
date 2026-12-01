# Agent Bridge Task Protocol

## Mục đích và phạm vi

Giao thức này định nghĩa JSON trao đổi giữa Agent Bridge và Copilot Agent: Bridge gửi một Task và nhận một Report. Đây là hợp đồng dữ liệu, chưa bao gồm mã thực thi, package, vận chuyển hay cơ chế tự động lập lịch.

Các đường dẫn trong `scope` và các danh sách file của Report là đường dẫn tương đối từ repository root, dùng dấu `/`. Agent chỉ được thay đổi tài nguyên nằm trong `scope`.

## Task

Task là yêu cầu công việc được gửi cho Agent. Các trường bắt buộc:

| Trường | Kiểu | Quy tắc |
|---|---|---|
| `taskId` | string | UUID duy nhất cho Task. Report phải dùng đúng ID này. |
| `title` | string | Tên ngắn gọn, không rỗng. |
| `description` | string | Mục tiêu và nội dung cần thực hiện. |
| `instructions` | array of string | Các bước cụ thể; có thể rỗng nếu không cần bước riêng. |
| `scope` | array of string | Danh sách file/thư mục được phép thay đổi; có thể rỗng cho tác vụ chỉ đọc. |
| `restrictions` | array of string | Các hành động bị cấm; ghi rõ giới hạn áp dụng cho Task. |
| `acceptanceCriteria` | array of string | Các điều kiện cần đạt để đánh giá kết quả. |
| `createdAt` | string | Thời điểm ISO 8601 UTC, kết thúc bằng `Z`. |
| `status` | string | Một trong các trạng thái Task được định nghĩa bên dưới. |

### Trạng thái Task

- `pending`: đã tạo, chưa bắt đầu.
- `in_progress`: Agent đang thực hiện.
- `blocked`: Agent không thể tiếp tục và cần nêu nguyên nhân trong Report.
- `completed`: phần thực hiện đã hoàn tất; không đồng nghĩa với việc người dùng đã phê duyệt.
- `failed`: không thể hoàn tất Task; nguyên nhân phải có trong Report.
- `awaiting_approval`: kết quả đang chờ người dùng xem xét/phê duyệt.
- `approved`: chỉ được chuyển sang bởi người dùng sau khi xác nhận. Copilot Agent và Agent Bridge không được tự đặt trạng thái này.

`approved` là trạng thái do người dùng quyết định, không phải kết quả thực thi của Agent. Report không tự thay đổi trạng thái Task và không tự kích hoạt hoặc chọn Task tiếp theo.

## Report

Report ghi nhận kết quả thực hiện của một Task. Các trường bắt buộc:

| Trường | Kiểu | Quy tắc |
|---|---|---|
| `taskId` | string | UUID của Task tương ứng; phải khớp với Task đã nhận. |
| `status` | string | Chỉ `completed`, `blocked` hoặc `failed`; đây là trạng thái Report, không phải trạng thái phê duyệt Task. |
| `summary` | string | Tóm tắt kết quả hoặc lý do không thể tiếp tục. |
| `filesCreated` | array of string | Đường dẫn tương đối các file đã tạo; dùng `[]` nếu không có. |
| `filesModified` | array of string | Đường dẫn tương đối các file đã sửa; dùng `[]` nếu không có. |
| `filesDeleted` | array of string | Đường dẫn tương đối các file đã xóa; dùng `[]` nếu không có. |
| `tests` | array of object | Kết quả kiểm tra; mỗi mục gồm `name`, `status` (`passed`, `failed` hoặc `not_run`) và `details`. Dùng `[]` nếu không áp dụng. |
| `issues` | array of string | Vấn đề, trở ngại hoặc phần việc chưa xử lý; phải giải thích nguyên nhân nếu `status` là `blocked` hoặc `failed`. Dùng `[]` nếu không có. |
| `requiresApproval` | boolean | Cho biết kết quả cần người dùng xem xét/phê duyệt. |
| `completedAt` | string | Thời điểm tạo Report theo ISO 8601 UTC, kết thúc bằng `Z`. Với Report `blocked` hoặc `failed`, đây là thời điểm kết thúc lần thực hiện/báo cáo đó. |

Report có thể dùng `status: "completed"` và `requiresApproval: true`: công việc đã thực hiện xong nhưng vẫn đang chờ người dùng. `requiresApproval` không phải lệnh phê duyệt. Khi cần phê duyệt, Task chuyển sang `awaiting_approval`; chỉ người dùng mới có thể xác nhận và chuyển sang `approved`.

Nếu Agent không thể tiếp tục, gửi Report với `status: "blocked"` hoặc `status: "failed"`, nêu lý do trong `summary`/`issues`, liệt kê các kiểm tra chưa chạy với `status: "not_run"` khi phù hợp, và không tự khởi chạy Task khác.

## Quy tắc an toàn và điều phối

- Không đưa API key, token, mật khẩu hoặc bí mật khác vào Task, Report, ví dụ, log hay trường JSON nào.
- Không mở rộng phạm vi thay đổi ngoài các đường dẫn trong `scope`. Nếu cần quyền/phạm vi bổ sung, dừng và báo `blocked`.
- Copilot Agent không được tự đặt Task thành `approved`; cần xác nhận rõ ràng từ người dùng.
- Report chỉ mô tả kết quả. Nó không phê duyệt Task, không xếp hàng và không kích hoạt Task tiếp theo.
- Agent Bridge không được coi thiếu Report là thành công; trạng thái chưa có kết quả cần được giữ ở trạng thái chưa hoàn tất và báo cho người vận hành.
- Các ví dụ JSON đi kèm minh họa cấu trúc này; chúng không chứa thông tin xác thực.
