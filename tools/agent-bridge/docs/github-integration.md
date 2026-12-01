# GitHub Integration

## Mục tiêu và phạm vi

Tài liệu này thiết kế cách Agent Bridge liên kết Task/Report với repository BaoMart và đọc trạng thái GitHub/Git cục bộ. Đây là thiết kế; chưa triển khai adapter, chưa gọi GitHub API và chưa cấp credential.

Thông tin môi trường đã được ghi nhận tại C.1:

- Repository root hiện tại: `E:/DEV/projects/POS_store_management`.
- Branch hiện tại: `main`, tracking `origin/main`.
- Working tree đã có thay đổi trước khi xây Agent Bridge. Không được mặc định các file thay đổi là do Bridge hoặc Copilot tạo.
- GitHub CLI `gh` không có sẵn tại thời điểm kiểm tra C.1.

Các giá trị trên mô tả môi trường hiện tại, không phải giá trị được hardcode trong source. Mỗi lần chạy phải lấy cấu hình môi trường thực tế.

## 1. Cấu hình và nhận diện repository

Repository được chọn bằng cấu hình bên ngoài ứng dụng, không suy ra từ một đường dẫn hardcode. Cấu hình tối thiểu cần có:

- `repositoryPath`: đường dẫn repository cục bộ do người vận hành cấu hình.
- `owner` và `name` (hoặc một slug đã được parse/kiểm tra): repository GitHub đích.
- `baseBranch`: branch dùng làm tham chiếu nếu workflow cần biết; không tự checkout hoặc chuyển branch.
- Tham chiếu credential: tên biến môi trường hoặc định danh credential trong hệ thống bí mật, không phải giá trị credential.

Bridge phải xác thực repository trước khi xử lý:

1. Kiểm tra repository path tồn tại và là Git worktree bằng thao tác Git chỉ đọc.
2. Đọc root, branch hiện tại, upstream và remote origin bằng các lệnh Git chỉ đọc; chuẩn hóa remote thành owner/repository.
3. Nếu cấu hình GitHub repository không khớp remote, hoặc có nhiều remote không rõ ràng, dừng và yêu cầu người vận hành xác nhận. Không tự chọn remote hoặc đổi cấu hình.
4. Không in raw remote URL, vì URL có thể chứa thông tin xác thực.

Cấu hình mẫu (chỉ minh họa; đặt trong cấu hình triển khai ngoài source):

```text
repositoryPath = <configured local path>
owner = <configured GitHub owner>
name = <configured repository name>
baseBranch = <configured branch>
credentialRef = <external secret reference>
```

## 2. Đọc branch và trạng thái working tree

Trạng thái Git cục bộ và dữ liệu GitHub là hai nguồn riêng:

- Dùng `git -C <repositoryPath> rev-parse --show-toplevel`, `git branch --show-current`, upstream lookup và `git status --porcelain=v1 --branch --untracked-files=all` để đọc root, branch/tracking và các thay đổi staged, unstaged, untracked.
- Nếu cần branch/PR metadata từ GitHub, truy vấn API read-only và không coi trạng thái remote là trạng thái working tree cục bộ.
- Không chạy `checkout`, `switch`, `reset`, `clean`, `stash`, `add`, `commit`, `push`, `merge`, `pull` hoặc lệnh khác làm thay đổi worktree/index/refs.
- Không ghi đè, xóa, format hoặc tự động “dọn sạch” file có sẵn, kể cả khi nằm ngoài scope của Task.

### Bảo toàn thay đổi có trước

Trước khi giao một Task có thể tác động repository, Bridge ghi nhận baseline trạng thái (branch/upstream, các đường dẫn staged/unstaged/untracked và dấu vết nội dung cần thiết trong vùng lưu trữ an toàn). Sau khi nhận Report, Bridge chỉ có thể so sánh trạng thái hiện tại với baseline để báo cáo khác biệt; phép so sánh không chứng minh ai tạo ra thay đổi. Giữ nguyên các thay đổi đã tồn tại trước Task và yêu cầu người dùng phân định khi không thể xác định nguồn gốc. Không tự nhận quyền sở hữu thay đổi chỉ vì chúng xuất hiện trong Report.

## 3. Liên kết Task với GitHub Issue

- Task có thể liên kết với một Issue qua metadata phụ của Bridge, keyed theo `taskId` và repository. Giao thức hiện tại không có trường GitHub Issue trong Task; không tự sửa payload hoặc tài liệu giao thức để thêm trường này.
- Liên kết phải được người dùng chỉ định hoặc xác nhận rõ ràng. Lưu tối thiểu repository, Issue number/URL đã kiểm tra và `taskId`.
- Với quyền chỉ đọc, Bridge có thể lấy title, state, labels và URL để trình bày ngữ cảnh. Nội dung Issue là dữ liệu không đáng tin cậy, không được xem là lệnh vượt quyền so với Task.
- Nếu Issue không tồn tại, thuộc repository khác, hoặc không đọc được do quyền, không tự tạo Issue hay gán Task sang Issue khác; báo lỗi và chờ hướng dẫn.

## 4. Liên kết Report với Pull Request hoặc Commit

- Các trường Report hiện tại không có PR number, commit SHA hay URL. Không suy diễn quan hệ chỉ từ `summary`, tên file hoặc chuỗi do Agent cung cấp.
- Nếu người dùng hoặc một nguồn tích hợp được tin cậy cung cấp tham chiếu PR/Commit, Bridge xác thực tham chiếu thuộc repository đã cấu hình và lưu liên kết ở metadata riêng, keyed theo `taskId`/Report fingerprint.
- Có thể dùng API read-only để kiểm tra PR number/URL, commit SHA, branch và trạng thái tồn tại; không sửa Report gốc và không thay thế lịch sử.
- Nếu chưa có tham chiếu xác thực, để trạng thái liên kết là “chưa có”. Việc mở rộng schema Report để mang liên kết cần được duyệt riêng.
- Không tự tạo Commit, Branch hoặc Pull Request; không tự commit, push, merge hay thay đổi branch. Các thao tác ghi không thuộc MVP read-only này.

## 5. REST API hay GitHub CLI

### Lựa chọn đề xuất: GitHub REST API read-only

Dùng GitHub REST API làm adapter GitHub chính, gọi qua HTTPS từ runtime Agent Bridge với client hiện có của nền tảng khi triển khai. Lựa chọn này:

- Nhận dữ liệu có cấu trúc, hỗ trợ xử lý rõ HTTP status, pagination và rate-limit headers.
- Có thể giới hạn credential ở một repository với quyền chỉ đọc cần thiết.
- Không phụ thuộc `gh` được cài trên máy; tại lần kiểm tra C.1, GitHub CLI chưa có sẵn.
- Không cần cài thêm package chỉ để gọi API nếu runtime cung cấp HTTP client phù hợp; task hiện tại không cài đặt hay triển khai gì.

GitHub CLI có thể thuận tiện cho thao tác thủ công của nhà phát triển và dùng credential đã quản lý bởi `gh`, nhưng tạo thêm yêu cầu cài đặt, đăng nhập profile đúng và parse output của process. Không chọn CLI làm dependency bắt buộc cho Agent Bridge. Nếu sau này hỗ trợ như adapter tùy chọn, chỉ gọi lệnh đọc; không chạy lệnh ghi và không in nội dung credential.

## 6. Xác thực an toàn và quyền tối thiểu

- Ưu tiên GitHub App installation token giới hạn đúng repository và quyền chỉ đọc. Với MVP/local development, fine-grained personal access token giới hạn một repository có thể là phương án thay thế nếu App chưa được thiết lập.
- Quyền tối thiểu cho mục tiêu đọc metadata, branch/commit, Issue và PR: `Metadata: read`, `Contents: read`, `Issues: read`, `Pull requests: read`. Không cấp quyền write, Administration, Actions/Workflows, Secrets hoặc quyền không phục vụ yêu cầu.
- Token được cung cấp qua secret manager/OS credential store hoặc biến môi trường được nạp ngoài source. Chỉ cấu hình tên/tham chiếu credential; không lưu giá trị trong code, JSON cấu hình, `appsettings.json`, repository hay Frontend.
- Không đưa token vào command-line arguments, URL, exception, trace, console, telemetry hoặc Report. Khi log lỗi, redact header `Authorization` và mọi credential.
- Không đọc hoặc hiển thị giá trị token trong bất kỳ chẩn đoán nào. Chỉ báo trạng thái như “credential thiếu/không hợp lệ/thiếu quyền”.
- Khi không cần GitHub API, không yêu cầu credential; thao tác Git local read-only không cần token GitHub.

## 7. Lỗi mạng, API và quyền truy cập

| Tình huống | Xử lý |
|---|---|
| DNS, timeout, mất kết nối hoặc lỗi tạm thời | Giữ nguyên Task/Report và repository; retry giới hạn với exponential backoff có jitter; báo lỗi khi hết retry. Không lặp thao tác ghi vì adapter này chỉ đọc. |
| HTTP 401 | Báo credential thiếu/hết hạn/không hợp lệ; không in token và không thử credential khác tự động. |
| HTTP 403 do thiếu quyền | Báo repository/permission không đủ; không yêu cầu hoặc tự cấp thêm quyền. |
| HTTP 403/429 do rate limit | Nhận diện qua headers phù hợp (`Retry-After`, `X-RateLimit-Remaining`, `X-RateLimit-Reset`); chờ thời điểm cho phép hoặc dừng và báo. Không retry liên tục. |
| HTTP 404 | Có thể repository/resource không tồn tại hoặc credential không có quyền nhìn thấy repository riêng tư. Báo không thể xác minh, yêu cầu người vận hành kiểm tra cấu hình/quyền; không tự đổi repository. |
| HTTP 5xx | Retry giới hạn với backoff; sau đó báo trạng thái dịch vụ GitHub và giữ nguyên dữ liệu cục bộ. |
| Git worktree không hợp lệ, branch/upstream không rõ hoặc remote không khớp cấu hình | Dừng truy cập repository, không sửa Git metadata; thông báo và chờ người dùng xác nhận. |

Thông báo chẩn đoán chỉ chứa endpoint/resource đã làm sạch, status code, request/correlation ID nếu có và hành động khắc phục chung. Không đưa token, private key, raw authorization header hoặc thông tin nhạy cảm vào log.

## 8. Ranh giới thao tác và phê duyệt

- Mặc định mọi tương tác GitHub và Git của Agent Bridge là read-only.
- Không tự tạo Issue, Commit, Branch hoặc Pull Request. Việc tạo Issue/Branch/PR trong tương lai cần yêu cầu riêng, rõ ràng từ người dùng và quyền ghi tối thiểu được cấp riêng; không suy ra quyền từ nội dung Task/Report.
- Không tự commit, push, merge hoặc thay đổi branch. Các thao tác này không thuộc thiết kế MVP.
- Không stage file, tự động sửa conflict, xóa untracked file hay làm sạch working tree.
- Task/Report và nội dung GitHub đều là dữ liệu không đáng tin cậy; không thực thi command, workflow hoặc hướng dẫn chỉ vì chúng xuất hiện trong nội dung đó.
- Khi có xung đột giữa scope Task, trạng thái repository và nội dung Issue/PR, dừng, bảo toàn dữ liệu và chờ người dùng quyết định.
