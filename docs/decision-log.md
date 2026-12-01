# Decision Log – BaoMart

**Trạng thái chuẩn:** `CONFIRMED` (đã được chủ dự án xác nhận), `PROPOSED` (đề xuất chưa duyệt), `PENDING_APPROVAL` (đang chờ duyệt), `DEFERRED` (được hoãn khỏi MVP), `TBD` (chưa có quyết định), `PENDING_CLARIFICATION` (cần làm rõ chi tiết để hoàn thiện contract/schema; không đảo trạng thái ADR đã CONFIRMED). Các nhãn lịch sử “Đã thống nhất”, “Đã chấp nhận” và “Đã xác nhận” trong bảng dưới đây tương đương `CONFIRMED`.

| ID | Quyết định | Trạng thái | Người duyệt | Ngày |
|---|---|---|---|---|
| ADR-001 | Một cửa hàng, một kho | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-002 | SQL Server + Entity Framework Core | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-003 | Không bán chịu khách hàng | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-004 | Một đơn chia thanh toán tiền mặt + QR chuyển khoản | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-005 | Chính sách trả hàng theo lỗi cửa hàng/đổi ý; lỗi cửa hàng trong 72 giờ, đổi ý trong ngày mua và có hóa đơn/hàng chưa sử dụng | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-006 | Quét barcode bằng camera điện thoại | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-007 | Nhận hàng một lần/toàn bộ phiếu; điều chỉnh số lượng thực nhận trên phiếu nháp trước khi xác nhận | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-008 | Quy tắc làm tròn tiền VND theo từng dòng, MidpointRounding.AwayFromZero | CONFIRMED | Chủ dự án | 2026-11-30 |
| ADR-009 | Không tích hợp API tự động xác minh hoặc thực hiện chuyển tiền QR | CONFIRMED | Chủ dự án | 2026-11-30 |
| ADR-010 | Thu ngân tự kiểm tra giao dịch ngân hàng và xác nhận thanh toán QR thủ công; lưu người xác nhận và thời điểm | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-011 | “Trong vòng 3 ngày” được tính chính xác 72 giờ từ thời điểm mua | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-012 | Hoàn tiền theo đúng tỷ lệ và phương thức thanh toán ban đầu; mỗi khoản hoàn liên kết khoản Payment gốc | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-014 | Trả hàng do lỗi cửa hàng bắt buộc đính kèm ảnh/bằng chứng trước khi gửi yêu cầu hoặc xác nhận theo quy trình | Đã thống nhất | Chủ dự án | 2026-11-28 |
| ADR-015 | Login Response MVP: DTO trực tiếp (không envelope), AccessToken bắt buộc dạng string, TokenType bắt buộc là `Bearer`, ExpiresIn bắt buộc dạng số nguyên tính bằng giây, User chỉ chứa Email, không dùng RefreshToken | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-016 | Tài khoản dùng Email + Password; mỗi Employee có đúng một User và mỗi User liên kết đúng một Employee; chỉ lưu PasswordHash; tài khoản có thể bị vô hiệu hóa; không dùng Username | Đã xác nhận | Chủ dự án | 2026-11-29 |
| ADR-017 | Email User bắt buộc unique toàn hệ thống, không phân biệt hoa/thường; Backend trim và lowercase invariant khi tạo/cập nhật/đăng nhập; lưu giá trị chuẩn hóa trực tiếp trong Users.Email; không thêm NormalizedEmail; SQL Server có unique constraint/index; không yêu cầu xác minh quyền sở hữu Email trong MVP | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-018 | Dùng `Microsoft.AspNetCore.Identity.PasswordHasher<TUser>` để băm/xác minh; không dùng Argon2id hoặc tự xây thuật toán trong MVP; PasswordHasher tự tạo salt ngẫu nhiên và lưu metadata cùng chuỗi hash; chỉ lưu `PasswordHash`, không tạo cột Salt riêng; không cần ASP.NET Core Identity User Store đầy đủ | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-019 | Mật khẩu dài 15–128 ký tự; chỉ chấp nhận chữ cái tiếng Anh, chữ số và ký tự đặc biệt ASCII; cấm khoảng trắng/whitespace; không trim, lowercase hay biến đổi; xác minh đúng nội dung người dùng nhập | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-020 | MVP không áp dụng Rate Limit cho API đăng nhập; không giới hạn theo IP, không đếm thất bại/cooldown theo Email, không khóa tài khoản do nhập sai nhiều lần; Backend một instance, không cần Redis/shared counter và không triển khai Sliding Window | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-021 | Khi Admin vô hiệu hóa tài khoản, đặt `Users.IsActive = false` và từ chối đăng nhập mới; Access Token đã cấp vẫn hiệu lực đến hết hạn, không thu hồi JWT ngay trong MVP; token hết hạn không thể gọi API; kích hoạt lại tài khoản cho phép đăng nhập bình thường | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-022 | JWT Access Token có hạn 30 phút; `ExpiresIn` là 1800 giây; `exp` là thời điểm phát hành + 30 phút; không có Refresh Token và khi token hết hạn phải đăng nhập lại; token đã cấp vẫn hiệu lực đến hạn khi tài khoản bị vô hiệu hóa theo ADR-021 | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-023 | Đăng xuất chỉ xử lý phía Frontend: xóa Access Token và trạng thái người dùng, điều hướng về Login; không gọi API thu hồi; token cũ vẫn hiệu lực đến hết hạn (tối đa 30 phút); không blacklist/thu hồi token và không có Refresh Token trong MVP | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-024 | Frontend lưu JWT Access Token trong `sessionStorage`, không dùng `localStorage`; token tồn tại khi tải lại cùng tab và được xóa khi đóng tab/cửa sổ; đăng xuất xóa token; token hết hạn sau 30 phút; không Refresh Token, tự gia hạn hoặc blacklist/revoke trong MVP | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-025 | BaoMart là hệ thống nội bộ cho nhân viên/quản lý; chỉ `POST /api/v1/auth/login` và `GET /api/v1/health` công khai, không cần JWT; Health hoạt động mọi môi trường và chỉ trả trạng thái đơn giản; mọi API nghiệp vụ khác yêu cầu JWT hợp lệ; không có API công khai cho khách hàng trong MVP | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-026 | JWT Signing Key là bí mật dùng để ký/xác minh Access Token; Local Development dùng ASP.NET Core User Secrets, Production dùng Environment Variables; không lưu trong `appsettings.json`, Git hoặc Frontend và không hardcode trong source code | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-027 | MVP dùng HS256 (HMAC-SHA256) cho JWT Access Token; Backend dùng cùng Signing Key để ký và xác minh; Signing Key tuân theo ADR-026; không dùng RSA, ECDSA hoặc thuật toán ký khác; từ chối JWT dùng thuật toán không được cấu hình | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-028 | JWT chứa `sub` là UserId dạng GUID (không dùng Email làm định danh chính), `email`, `iat`, `exp`, `iss` và `aud`; không chứa PasswordHash hoặc dữ liệu nhạy cảm không cần thiết; UserId là định danh tài khoản phía Backend; giá trị Issuer/Audience được quyết định riêng | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-029 | JWT `iss` dùng giá trị cố định `BaoMart`, `aud` dùng giá trị cố định `BaoMart.Web`; Backend dùng thống nhất khi phát hành và xác minh; đây là định danh logic, không phụ thuộc địa chỉ triển khai | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-030 | Tên cấu hình Signing Key là `Jwt:SigningKey`; Development dùng ASP.NET Core User Secrets, Production dùng Environment Variable `Jwt__SigningKey`; không lưu khóa trong appsettings.json, Git, Frontend, source code hoặc log | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-031 | Signing Key được sinh bằng CSPRNG, tối thiểu 32 byte; lưu Base64 và decode thành byte array; Backend fail-fast nếu thiếu, Base64 sai hoặc dữ liệu giải mã dưới 32 byte; không log hoặc tạo secret mẫu | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-032 | JWT Clock Skew bằng 0 giây (`TimeSpan.Zero`); token hết hạn theo `exp`, không có dung sai sau hạn; Backend cần thời gian ổn định và có kiểm thử trước, tại, sau thời điểm hết hạn | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-033 | Khi xoay Signing Key, Backend chuyển ngay sang khóa mới và chỉ xác minh bằng khóa hiện tại; token ký bằng khóa cũ mất hiệu lực, mọi nhân viên đăng nhập lại; khi lộ khóa phải thay ngay; không multi-key, blacklist hoặc Refresh Token; không thay đổi chính sách ADR-021/022/023 ngoài việc đổi khóa làm vô hiệu toàn bộ token cũ | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-034 | UserId và EmployeeId dùng GUID/SQL Server `uniqueidentifier`; tài khoản ban đầu được cấp bằng seed dữ liệu; Backend kiểm thử bằng xUnit và Frontend bằng Vitest + React Testing Library; test không phụ thuộc dữ liệu production hoặc production secret | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-013 | In hóa đơn bằng trình duyệt; không tích hợp SDK máy in nhiệt trong MVP | CONFIRMED | Chủ dự án | 2026-11-30 |
| ADR-035 | Cấp tài khoản bằng command/console riêng; nhập mật khẩu bằng hidden input; seed Employee/User nguyên tử; chốt Email `nvarchar(254)` CI_AS và PasswordHash `nvarchar(512)`; giữ User–Employee required one-to-one, chiều ngược được duy trì bằng transaction/application logic | Đã chấp nhận | Chủ dự án | 2026-11-29 |
| ADR-036 | `Users.Email` dùng collation `SQL_Latin1_General_CP1_CI_AS`; migration đầu tiên chỉ tạo Users và Employees | Đã chấp nhận | Chủ dự án | 2026-11-30 |
| ADR-037 | Role-based authorization dùng đúng bốn Role hệ thống; mỗi User có đúng một Role; không có Permission/UserRoles/RolePermissions tables hoặc quyền tùy chỉnh; Role tra từ database, không đưa Role vào JWT | Đã chấp nhận | Chủ dự án | 2026-11-30 |
| ADR-038 | Employee profile fields, trạng thái đồng bộ Employee/User, ADMIN-only account operations, last-admin guard và AuditLog deferred | Đã chấp nhận | Chủ dự án | 2026-11-30 |
| ADR-039 | Schema và quy tắc chuẩn hóa Category, Product, Supplier | CONFIRMED | Chủ dự án | 2026-11-30 |
| ADR-040 | Purchase, Receiving, Inventory, lot/expiry, tính tiền, quyền và concurrency cho MVP | CONFIRMED | Chủ dự án | 2026-11-30 |

### TECH và quyết định nghiệp vụ mới nhất

| ID | Quyết định / tình trạng tài liệu | Trạng thái |
|---|---|---|
| TECH-008 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-010 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-014 | Số điện thoại khách hàng không bắt buộc duy nhất; không tạo unique constraint/index cho số điện thoại khách hàng | CONFIRMED |
| TECH-015 | Hoãn toàn bộ quản lý thanh toán nhà cung cấp khỏi MVP; không quản lý công nợ, không có `SupplierPayments` trong schema MVP hoặc API ghi nhận thanh toán. Xác nhận Receiving không phụ thuộc thanh toán nhà cung cấp. Đây không phải ADR-009 | CONFIRMED |
| TECH-016 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-017 | Phải lưu lô/hạn sử dụng; ExpiryDate theo Category.RequiresExpiryDate; InventoryLots định danh theo ProductId + SupplierId + LotCode; ReceivingDetail và StockMovement truy xuất LotId; FIFO/FEFO và cảnh báo nâng cao deferred. Không dùng Product.TrackExpiry | CONFIRMED |
| TECH-020 | Mỗi nhân viên chỉ có tối đa một ca đang mở; phải chống mở hai ca đồng thời | CONFIRMED |
| TECH-021 | Đối soát tiền mặt chỉ trừ khoản hoàn thực tế chi từ quỹ tiền mặt; không trừ khoản hoàn QR/chuyển khoản bên ngoài khỏi tiền mặt kỳ vọng | CONFIRMED |
| TECH-025 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-026 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-027 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-028 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-031 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| TECH-032 | Không tìm thấy định nghĩa hoặc quyết định mang mã này trong các tài liệu hiện có; chưa đủ cơ sở xác định lựa chọn hoặc đề xuất mặc định MVP. Cần chủ dự án cung cấp nội dung | TBD |
| Đơn vị tính sản phẩm (chưa cấp mã) | Mỗi Product lưu một `UnitName nvarchar(50) NOT NULL`; cùng đơn vị cho nhập, tồn và bán; không hỗ trợ quy đổi hoặc tạo `UnitConversions` | CONFIRMED |

**Lưu ý phân biệt:** ADR-009 là quyết định về không tích hợp API tự động xác minh/chuyển tiền QR; không phải quyết định về thanh toán nhà cung cấp. Quản lý thanh toán nhà cung cấp được hoãn theo TECH-015.

**Lịch sử hiệu chỉnh:** Bản decision log trước đây gắn nhãn ADR-009 cho “Chính sách công nợ nhà cung cấp”. Theo xác nhận mới của chủ dự án, đó là gán nhầm nội dung; nội dung supplier payment được phân loại theo TECH-015. Ghi chú này bảo toàn dấu vết tài liệu cũ nhưng không coi nội dung cũ là ADR-009 có hiệu lực.

**Các mục chưa được giải quyết trong Decision Log:** TECH-008/010/016/025/026/027/028/031/032 vẫn TBD vì chưa tìm thấy định nghĩa. Quy tắc ExpiryDate cho Lot mới đã được xác nhận: Category yêu cầu expiry thì ngày phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`; không còn pending clarification cho quy tắc này. ADR-008, ADR-039, ADR-040 và lựa chọn in hóa đơn tại ADR-013 đã CONFIRMED. Mâu thuẫn giữa các quyết định đã chốt với code/migration hiện hành được ghi rõ bên dưới.

### Các quyết định triển khai đã chốt bổ sung
- Phiếu nhập chỉ được xác nhận nhận hàng một lần. Nếu thực nhận khác số lượng dự kiến, sửa số lượng trên phiếu nháp trước khi xác nhận; sau xác nhận không sửa trực tiếp và không nhận thêm đợt trên cùng phiếu.
- Thanh toán QR do thu ngân tự kiểm tra giao dịch trên ứng dụng/ngân hàng và xác nhận trong BaoMart; không tích hợp xác minh tự động qua API ngân hàng ở phạm vi hiện tại.
- Với đơn thanh toán kết hợp, mỗi khoản thanh toán được lưu riêng. Khi hoàn một phần hoặc toàn bộ, phân bổ số tiền hoàn theo tỷ lệ và phương thức của các khoản thanh toán gốc; không tự chuyển toàn bộ sang một phương thức khác.
- Lý do trả hàng do lỗi cửa hàng phải có ít nhất một ảnh/bằng chứng đính kèm. Bằng chứng được lưu cùng hồ sơ trả hàng và có thông tin người tải lên/thời điểm.
- Thời hạn 72 giờ được tính từ timestamp mua hàng của đơn gốc đến thời điểm tạo yêu cầu trả; dùng timestamp nhất quán và hiển thị theo múi giờ cửa hàng.

### ADR-015 – Hợp đồng Login Response (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ sáu nội dung sau:
- API đăng nhập trả Login Response DTO trực tiếp, không bọc trong `{ success, data, message }`.
- `AccessToken` là trường bắt buộc kiểu string.
- `TokenType` là trường bắt buộc kiểu string, giá trị `Bearer`.
- `ExpiresIn` là trường bắt buộc kiểu số nguyên, đơn vị giây.
- `User` chỉ chứa `Email`.
- Không sử dụng `RefreshToken` trong MVP.

Các nội dung trên là quyết định đã chấp nhận và làm căn cứ cho việc chốt Login API/DTO contract. Mọi thay đổi về sau cần được ghi nhận như một quyết định cập nhật.

### ADR-017 – Quy tắc Email của User (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ bảy nội dung sau:
1. Email bắt buộc duy nhất trên toàn hệ thống.
2. Email không phân biệt chữ hoa và chữ thường; ví dụ `Admin@example.com` và `admin@example.com` là cùng một Email.
3. Backend trim khoảng trắng đầu/cuối và chuyển Email thành lowercase invariant khi tạo tài khoản, cập nhật Email và đăng nhập.
4. Lưu trực tiếp Email đã chuẩn hóa vào `Users.Email`.
5. Không thêm cột `NormalizedEmail` trong MVP.
6. SQL Server có unique constraint hoặc unique index trên `Users.Email`.
7. Không yêu cầu xác minh quyền sở hữu Email trong MVP.

### ADR-018 – Thuật toán băm mật khẩu (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Dùng `Microsoft.AspNetCore.Identity.PasswordHasher<TUser>` để băm và xác minh mật khẩu.
2. Không sử dụng Argon2id trong MVP.
3. Không tự xây dựng thuật toán băm mật khẩu.
4. Không cần triển khai toàn bộ ASP.NET Core Identity User Store.
5. PasswordHasher tự tạo salt ngẫu nhiên và lưu metadata cùng chuỗi hash.
6. Chỉ lưu `PasswordHash`, không tạo cột Salt riêng.

### ADR-019 – Chính sách mật khẩu (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Độ dài mật khẩu tối thiểu 15 ký tự và tối đa 128 ký tự.
2. Chỉ chấp nhận ký tự ASCII: chữ cái tiếng Anh, chữ số và ký tự đặc biệt ASCII.
3. Không cho phép khoảng trắng hoặc ký tự whitespace.
4. Không tự động trim, lowercase hoặc thay đổi mật khẩu.
5. Mật khẩu phải được xác minh đúng với nội dung người dùng đã nhập.

### ADR-020 – Không áp dụng Rate Limit đăng nhập trong MVP (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. MVP không triển khai Rate Limit cho API đăng nhập.
2. Không giới hạn số lần đăng nhập theo địa chỉ IP.
3. Không sử dụng bộ đếm số lần đăng nhập sai theo Email.
4. Không áp dụng cooldown dựa trên Email.
5. Không khóa tài khoản do nhập sai mật khẩu nhiều lần.
6. Backend có một instance trong MVP.
7. Không cần Redis hoặc hệ thống lưu trữ bộ đếm dùng chung cho chính sách này.
8. Không triển khai thuật toán Sliding Window vì hiện tại không áp dụng Rate Limit.

### ADR-021 – JWT khi tài khoản bị vô hiệu hóa (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Khi Admin vô hiệu hóa tài khoản nhân viên, cập nhật `Users.IsActive = false`.
2. Từ chối các lần đăng nhập mới của tài khoản bị vô hiệu hóa.
3. Access Token đã cấp trước đó vẫn có hiệu lực đến khi hết hạn.
4. Không triển khai cơ chế thu hồi JWT ngay lập tức trong MVP.
5. Khi token hết hạn, nhân viên không thể tiếp tục gọi API bằng token đó.
6. Khi tài khoản được kích hoạt lại, nhân viên có thể đăng nhập bình thường.

### ADR-022 – Thời hạn JWT Access Token (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. JWT Access Token có thời hạn 30 phút.
2. `ExpiresIn` trong Login Response có giá trị 1800 giây.
3. JWT claim `exp` phản ánh thời điểm hết hạn, bằng thời điểm phát hành cộng 30 phút.
4. MVP không có Refresh Token theo ADR-015.
5. Khi Access Token hết hạn, nhân viên phải đăng nhập lại.
6. Chính sách ADR-021 được giữ nguyên: token đã cấp vẫn có hiệu lực đến hết hạn khi tài khoản bị vô hiệu hóa.

### ADR-023 – Chính sách đăng xuất BaoMart (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Khi nhân viên đăng xuất, Frontend xóa Access Token đang lưu trữ.
2. Frontend xóa thông tin người dùng khỏi trạng thái đăng nhập.
3. Frontend chuyển người dùng về trang Login.
4. Không gọi API thu hồi Token khi đăng xuất.
5. Token đã cấp vẫn hợp lệ đến khi hết hạn, tối đa 30 phút kể từ khi phát hành.
6. Không triển khai Token blacklist hoặc cơ chế thu hồi Token trong MVP.
7. Không có Refresh Token trong MVP.

### ADR-024 – Chính sách lưu Access Token (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Frontend sử dụng `sessionStorage` để lưu JWT Access Token.
2. Không sử dụng `localStorage`.
3. Khi tải lại trang trong cùng tab, Token vẫn tồn tại.
4. Khi đóng tab hoặc cửa sổ trình duyệt, dữ liệu phiên được xóa.
5. Khi đăng xuất, Frontend xóa Token khỏi `sessionStorage`.
6. Access Token có thời hạn 30 phút theo ADR-022.
7. MVP không có Refresh Token và không có cơ chế blacklist/revoke Token.
8. Không tự động gia hạn Token.

### ADR-025 – API công khai của BaoMart (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. BaoMart là hệ thống nội bộ, chỉ dành cho nhân viên và quản lý cửa hàng.
2. Chỉ `POST /api/v1/auth/login` và `GET /api/v1/health` được truy cập công khai, không cần JWT.
3. `GET /api/v1/health` hoạt động ở mọi môi trường và chỉ trả trạng thái đơn giản, không tiết lộ thông tin nội bộ.
4. Tất cả API nghiệp vụ khác bắt buộc xác thực bằng JWT hợp lệ.
5. Không xây dựng API công khai dành cho khách hàng trong MVP.

### ADR-026 – Lưu trữ JWT Signing Key (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. JWT Signing Key là khóa bí mật dùng để ký và xác minh Access Token.
2. Trong môi trường Local Development, lưu khóa bằng ASP.NET Core User Secrets.
3. Trong môi trường Production, cung cấp khóa thông qua Environment Variables.
4. Tuyệt đối không lưu khóa trong `appsettings.json`, Git hoặc Frontend.
5. Không hardcode khóa trong source code.

### ADR-027 – Thuật toán ký JWT (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. BaoMart MVP sử dụng HS256 (HMAC-SHA256) để ký JWT Access Token.
2. Backend sử dụng cùng Signing Key để ký và xác minh chữ ký JWT.
3. Signing Key được quản lý theo ADR-026: Local Development dùng ASP.NET Core User Secrets; Production dùng Environment Variables.
4. Không sử dụng RSA, ECDSA hoặc thuật toán ký khác trong MVP.
5. Backend từ chối JWT sử dụng thuật toán không được cấu hình cho hệ thống.

### ADR-028 – JWT Claims (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Claim `sub` chứa UserId ở dạng GUID; không sử dụng Email làm định danh chính trong claim này.
2. Claim `email` chứa Email của User.
3. JWT có các claim thời gian và định danh phát hành/đối tượng nhận: `iat` là thời điểm phát hành, `exp` là thời điểm hết hạn, `iss` là Issuer và `aud` là Audience.
4. Không đưa `PasswordHash` hoặc dữ liệu nhạy cảm không cần thiết vào JWT.
5. Backend sử dụng UserId trong `sub` làm định danh tài khoản đang đăng nhập.
6. Giá trị cụ thể của Issuer và Audience sẽ được quyết định riêng, không được xác định trong ADR này.

### ADR-029 – JWT Issuer và Audience (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. JWT Issuer (`iss`) sử dụng giá trị cố định `BaoMart`.
2. JWT Audience (`aud`) sử dụng giá trị cố định `BaoMart.Web`.
3. Backend sử dụng thống nhất hai giá trị này khi phát hành và xác minh JWT.
4. Đây là các định danh logic, không phụ thuộc localhost, IP hoặc tên miền triển khai.
5. Quyết định này bổ sung ADR-028 về giá trị cụ thể của `iss` và `aud`, không thay đổi các quyết định JWT đã được chấp thuận trước đó.

### ADR-030 – JWT Signing Key Configuration (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Tên cấu hình ASP.NET Core là `Jwt:SigningKey`.
2. Development sử dụng ASP.NET Core User Secrets.
3. Production sử dụng Environment Variable `Jwt__SigningKey`, ánh xạ tới cấu hình `Jwt:SigningKey`.
4. Không lưu Signing Key trong `appsettings.json`, Git, Frontend hoặc hardcode trong source code.
5. Không ghi giá trị Signing Key vào log.

### ADR-031 – JWT Signing Key Format and Validation (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Signing Key phải được sinh bằng CSPRNG.
2. Dữ liệu khóa tối thiểu 32 byte (256 bit).
3. Lưu trữ giá trị khóa dưới dạng Base64.
4. Backend decode Base64 thành byte array trước khi sử dụng.
5. Backend fail-fast khi thiếu cấu hình Signing Key, chuỗi Base64 không hợp lệ hoặc dữ liệu sau khi decode có độ dài dưới 32 byte.
6. Không log giá trị khóa.
7. Không tạo khóa thật hoặc ghi secret mẫu có thể bị hiểu nhầm là khóa sử dụng được.

### ADR-032 – JWT Clock Skew (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Clock Skew bằng 0 giây (`TimeSpan.Zero`).
2. Token hết hạn đúng theo claim `exp`; không cho phép dung sai sau thời điểm hết hạn.
3. Backend cần sử dụng thời gian hệ thống ổn định.
4. Cần có kiểm thử Token trước, tại và sau thời điểm hết hạn.

### ADR-033 – JWT Signing Key Rotation (đã chấp nhận)

Chủ dự án đã xác nhận toàn bộ các nội dung sau:
1. Mỗi lần xoay vòng Signing Key, Backend chuyển ngay sang sử dụng khóa mới.
2. Backend chỉ xác minh Token bằng Signing Key hiện tại; không hỗ trợ xác minh chuyển tiếp bằng khóa cũ.
3. Tất cả Access Token được ký bằng khóa cũ mất hiệu lực và tất cả nhân viên phải đăng nhập lại.
4. Khi Signing Key bị lộ, phải thay khóa ngay và triển khai cấu hình mới trên Backend.
5. MVP không triển khai multi-key, blacklist hoặc Refresh Token.
6. Không thay đổi ADR-021: vô hiệu hóa tài khoản không tự động thu hồi Access Token đã phát hành.
7. Không thay đổi ADR-022: Access Token có thời hạn 30 phút.
8. Không thay đổi ADR-023: Logout chỉ xóa token và trạng thái xác thực trên Frontend.
9. ADR-033 chỉ bổ sung việc vô hiệu hóa toàn bộ Token cũ khi thay Signing Key; trong trường hợp này token cũ không còn được xác minh dù chưa đến `exp`.

### ADR-034 – Authentication IDs, Account Provisioning, and Test Frameworks (đã chấp nhận)

Chủ dự án đã xác nhận:
1. `Users.UserId` dùng GUID, kiểu SQL Server `uniqueidentifier`.
2. `Employees.EmployeeId` dùng GUID, kiểu SQL Server `uniqueidentifier`.
3. Khóa ngoại liên kết User và Employee dùng cùng kiểu GUID; giữ nguyên quan hệ User–Employee 1:1 đã xác nhận. Ràng buộc unique vật lý phù hợp phải được thiết kế để ngăn một Employee liên kết với nhiều User.
4. Không tạo thêm bảng `Stores`, `Warehouses` hoặc `POSTerminals`.
5. Tài khoản nhân viên ban đầu được cấp bằng seed dữ liệu. Không tạo API đăng ký công khai hoặc API quản trị tài khoản trong phạm vi Authentication hiện tại.
6. Không lưu mật khẩu dạng rõ trong database hoặc Git; không hardcode mật khẩu/thông tin đăng nhập mặc định trong source code. `PasswordHash` phải tuân thủ ADR-018.
7. Cơ chế seed cụ thể (startup seeder, công cụ riêng hoặc script) chưa được quyết định; phải được thiết kế trước khi triển khai.
8. Backend dùng xUnit; Frontend dùng Vitest + React Testing Library. Test phải độc lập với dữ liệu production và không cần production secret.

ADR-034 bổ sung các quyết định về Authentication mà không thay đổi ADR-015 đến ADR-033. Việc thiết kế chi tiết seed và cách bảo đảm ràng buộc vật lý cho quan hệ 1:1 vẫn phải tuân thủ các mục TBD liên quan; không được tự thêm trường hoặc cơ chế chưa được duyệt.

Các nội dung trên ghi lại trạng thái tại thời điểm ADR-034 được chấp nhận. Các điểm về phương án seed và cách duy trì quan hệ User–Employee đã được chủ dự án quyết định tiếp tại ADR-035; không sửa nội dung lịch sử ADR-034.

### ADR-035 – Account Seeding and User/Employee Database Design (đã chấp nhận)

Chủ dự án đã xác nhận:
1. Cấp tài khoản bằng command/console tool riêng do operator chủ động gọi. Không dùng startup seeder, không tạo public registration API, API quản trị tài khoản hoặc tài khoản mặc định khi Backend khởi động.
2. Operator nhập mật khẩu trực tiếp bằng hidden input; không nhận mật khẩu qua command-line arguments. Không lưu mật khẩu rõ trong file, source code, Git hoặc database; không ghi mật khẩu hay `PasswordHash` vào log. Hash bằng `Microsoft.AspNetCore.Identity.PasswordHasher<TUser>` theo ADR-018; chính sách mật khẩu theo ADR-019.
3. Operator cung cấp EmployeeId GUID đã tồn tại hoặc tạo GUID mới khi cần tạo Employee. Không tự thêm trường Employee hoặc suy diễn thông tin nhân viên. Tạo Employee và User trong cùng transaction.
4. User mới được seed có `IsActive = true`. Không tự động ghi đè tài khoản hoặc trạng thái User đã tồn tại; nếu Email/EmployeeId bị trùng, không tạo hoặc cập nhật đè dữ liệu hiện có.
5. Command phải xác định và kiểm tra rõ môi trường/database đích trước khi thao tác, đặc biệt để tránh chạy seed Production ngoài ý muốn.
6. `Users.Email` là `nvarchar(254) NOT NULL`, có unique index và collation `SQL_Latin1_General_CP1_CI_AS` (CI: không phân biệt hoa/thường; AS: phân biệt dấu). Cấu hình collation rõ trên cột Email trong EF Core; giữ nguyên collation hiện tại của database, không đổi collation toàn database. Ứng dụng tiếp tục trim và lowercase invariant theo ADR-017; lưu Email canonical lowercase trực tiếp và không thêm `NormalizedEmail`.
7. `Users.PasswordHash` là `nvarchar(512) NOT NULL`, không có index; không giả định chuỗi hash có độ dài cố định và không thêm cột Salt riêng.
8. Giữ required FK và unique constraint hiện tại cho quan hệ User–Employee 1:1. Duy trì chiều Employee phải có User bằng transaction và application logic; không tạo database trigger hoặc thay đổi mô hình quan hệ.

ADR-035 bổ sung chi tiết cấp tài khoản và vật lý hóa các cột User đã được duyệt; không sửa đổi ADR-015 đến ADR-034. Tại thời điểm ADR-035 được chấp nhận, tên collation cụ thể còn TBD; lựa chọn sau đó được chủ dự án chốt tại ADR-036.

### ADR-036 – Authentication Migration Scope and Email Collation (đã chấp nhận)

Chủ dự án đã xác nhận:
1. `Users.Email` dùng collation `SQL_Latin1_General_CP1_CI_AS`, tương thích với database BaoMart hiện tại. Collation này không phân biệt hoa/thường (CI) và phân biệt dấu (AS).
2. Chỉ cấu hình collation trên cột `Users.Email`; giữ nguyên collation hiện tại của database, không đổi collation toàn database. EF Core phải cấu hình collation rõ ràng, không phụ thuộc mặc định của môi trường.
3. Giữ nguyên quy tắc ADR-017: trim và lowercase invariant Email, lưu giá trị canonical lowercase trong `Users.Email`, không thêm `NormalizedEmail`.
4. Migration đầu tiên chỉ triển khai hai bảng `Users` và `Employees` phục vụ Authentication.
5. Migration đầu tiên không bao gồm Roles, Permissions, Products, ProductVariants, Categories, Suppliers, Customers, PurchaseOrders, SalesOrders, Payments, Inventory/Batches, Returns/Refunds, AuditLogs hoặc các bảng nghiệp vụ khác. Các module được đưa vào các migration tiếp theo sau khi Entity, quan hệ và quy tắc nghiệp vụ tương ứng được phê duyệt.

ADR-036 ghi nhận lựa chọn collation cụ thể và giới hạn phạm vi migration đầu tiên; không thay đổi các quyết định khác tại ADR-001–035 hoặc các TBD chưa được chủ dự án giải quyết.

### ADR-037 – Fixed System Roles and User–Role Relationship (đã chấp nhận)

Chủ dự án đã xác nhận:
1. BaoMart có đúng bốn Role hệ thống: `ADMIN` (Admin), `MANAGER` (Manager), `CASHIER` (Cashier), `WAREHOUSE_STAFF` (Warehouse Staff).
2. Mỗi User thuộc đúng một Role; một Role có thể được gán cho nhiều User. `Users.RoleId` là required FK tới `Roles.RoleId`.
3. Không hỗ trợ nhiều Role/User, custom Role, quyền tùy chỉnh từng User hoặc các bảng `Permissions`, `UserRoles`, `RolePermissions`.
4. Ma trận Role trong [`07-roles-permissions.md`](./07-roles-permissions.md) là ma trận được duyệt. Backend thực thi quyền và tra Role từ database; Frontend chỉ phản ánh quyền. Không thêm Role claim vào JWT.
5. Không thay đổi JWT contract, Login DTO/Auth response hoặc ADR-021. Authorization handler ở các Task sau không được kiểm tra `Users.IsActive` theo cách làm mất hiệu lực Access Token đã cấp trước thời hạn.
6. Role không được cascade-delete khi còn User tham chiếu.
7. Các RoleId cố định được cấp trong migration:
   - `ADMIN`: `a7438817-5986-4c3b-841e-0c7bc9968e90`
   - `MANAGER`: `4f841337-c251-4daa-aeab-4170e53ee4fd`
   - `CASHIER`: `ec8032b0-13d7-4e28-a092-da9917a750fc`
   - `WAREHOUSE_STAFF`: `03e7d5ce-295d-4d4f-aec4-43b6ac13c217`
   Các GUID này là dữ liệu migration cố định; application code và Backend.Seed phải tìm Role bằng `RoleCode`.

ADR-037 bổ sung danh mục Role cố định và quan hệ User–Role; không thay đổi các quyết định Authentication đã chấp nhận trước đó.

### ADR-038 – Employee Profile and Account Management (đã chấp nhận)

Chủ dự án đã xác nhận:
1. Employee có đúng các trường nghiệp vụ `EmployeeId` (`uniqueidentifier`, PK hiện tại), `FullName` (`nvarchar(150) NOT NULL`), `PhoneNumber` (`nvarchar(20) NULL`, không unique) và `IsActive` (`bit NOT NULL`, mặc định true). Không thêm Address, DateOfBirth, Gender, Position, Department, HireDate hoặc trường khác.
2. Employee–User vẫn là quan hệ 1:1 bắt buộc. Tạo trong cùng transaction. Kích hoạt/vô hiệu hóa Employee phải đồng bộ `Employees.IsActive` và `Users.IsActive` trong cùng transaction; chỉ ADMIN được thay đổi trạng thái.
3. Chỉ ADMIN được đổi login Email, đổi Role trong bốn Role cố định hoặc reset mật khẩu User khác. Email canonical lowercase/unique theo ADR-017; mật khẩu/reset tuân thủ ADR-019 và PasswordHasher theo ADR-018. Không reset mật khẩu của chính ADMIN qua endpoint quản lý; không buộc đổi mật khẩu ở lần đăng nhập tiếp theo. Tự đổi mật khẩu thuộc giai đoạn sau.
4. Không cho vô hiệu hóa hoặc hạ Role ADMIN cuối cùng còn hoạt động. Các thao tác có thể làm giảm số ADMIN active phải được serialize bằng transaction/locking an toàn trên SQL Server; một SELECT đếm thông thường không đủ. Không thay đổi RoleAuthorizationHandler/ADR-021 để kiểm tra `Users.IsActive`.
5. AuditLog được hoãn trong MVP. Không tạo entity/table/migration AuditLogs và không thay thế bằng hệ thống logging khác trong Batch 2A.
6. API giữ ASP.NET Core `ProblemDetails`; không thiết kế lại error envelope.

**Chuyển tiếp dữ liệu:** Employee hiện hữu chưa có tên thật được cung cấp. Không gán tên giả. Migration Batch 2A thêm `FullName` nullable để giữ nguyên dữ liệu; sau khi operator bổ sung tên thật, migration riêng mới chuyển thành NOT NULL. Migration không được áp dụng trong Batch 2A.

ADR-038 bổ sung phạm vi Employee/Account sau các ADR Authentication/RBAC; không thay đổi ADR-015–037, JWT contract, Role matrix hoặc quan hệ User–Employee.

Mọi quyết định làm thay đổi nghiệp vụ hoặc kiến trúc cần được ghi vào bảng này và cập nhật tài liệu liên quan.

### ADR-039 – Catalog and Supplier Schema for Batch 2B (`CONFIRMED`)

Lịch sử: trước khi chủ dự án xác nhận ngày 2026-11-30, tài liệu nghiệp vụ chưa chốt đầy đủ các trường, giới hạn độ dài và chính sách uniqueness; Batch 2B đã tạo migration theo giả định. Phần đề xuất cũ bên dưới được giữ lại để bảo toàn lịch sử, nhưng không còn là trạng thái quyết định hiện tại.

**Đề xuất lịch sử trước khi duyệt (đã được thay thế bởi quyết định CONFIRMED bên dưới):**

1. Category: `Name` `nvarchar(100)` required/unique; `Description` `nvarchar(500)` nullable; `IsActive` bit default true.
2. Product: `SKU` `nvarchar(50)` required/unique; `Barcode` `nvarchar(100)` nullable/unique khi có; `Name` `nvarchar(200)` required; `Description` `nvarchar(500)` nullable; `CategoryId` required FK; `SellingPrice` `decimal(18,2)`; `IsActive` bit default true. Không thêm tồn kho.
3. Supplier: `Name` `nvarchar(150)` required/unique; `ContactName` `nvarchar(150)`, `PhoneNumber` `nvarchar(20)`, `Email` `nvarchar(254)`, `Address` `nvarchar(300)` nullable; `IsActive` bit default true.
4. Unique indexes dựa trên collation SQL Server hiện hành; cách so sánh hoa/thường không được kiểm chứng qua SQL Server integration test trong Batch 2B.
5. API không cung cấp DELETE; status flag được dùng để ngừng hoạt động. Batch 2B không triển khai checkout, inventory, receiving hoặc supplier payable.

| Entity | Field | Type/length | Nullable | Unique theo đề xuất |
|---|---|---|---|---|
| Category | `CategoryId` | GUID PK | No | PK |
| Category | `Name` | `nvarchar(100)` | No | Yes |
| Category | `Description` | `nvarchar(500)` | Yes | No |
| Category | `IsActive` | `bit` | No; default true | No |
| Product | `ProductId` | GUID PK | No | PK |
| Product | `SKU` | `nvarchar(50)` | No | Yes |
| Product | `Barcode` | `nvarchar(100)` | Yes | Yes when not NULL |
| Product | `Name` | `nvarchar(200)` | No | No |
| Product | `Description` | `nvarchar(500)` | Yes | No |
| Product | `CategoryId` | GUID FK | No | No |
| Product | `SellingPrice` | `decimal(18,2)` | No | No |
| Product | `IsActive` | `bit` | No; default true | No |
| Supplier | `SupplierId` | GUID PK | No | PK |
| Supplier | `Name` | `nvarchar(150)` | No | Yes |
| Supplier | `ContactName` | `nvarchar(150)` | Yes | No |
| Supplier | `PhoneNumber` | `nvarchar(20)` | Yes | No |
| Supplier | `Email` | `nvarchar(254)` | Yes | No |
| Supplier | `Address` | `nvarchar(300)` | Yes | No |
| Supplier | `IsActive` | `bit` | No; default true | No |

**Quyết định được chủ dự án xác nhận (2026-11-30):**

- Category: `Name nvarchar(100) NOT NULL` required/unique; `Description nvarchar(500) NULL`; `RequiresExpiryDate bit NOT NULL DEFAULT false`; `IsActive bit NOT NULL DEFAULT true`. Không xóa vật lý Category; chỉ chuyển inactive. Không xóa Category đang được Product tham chiếu.
- Product: `SKU nvarchar(50) NOT NULL` required/unique; `Barcode nvarchar(100) NULL`, unique khi có giá trị; `Name nvarchar(200) NOT NULL`; `Description nvarchar(500) NULL`; `CategoryId` required FK; `SellingPrice decimal(18,2) NOT NULL`; `UnitName nvarchar(50) NOT NULL`; `IsActive bit NOT NULL DEFAULT true`. Mỗi Product chỉ có một UnitName; không hỗ trợ quy đổi đơn vị và không tạo `UnitConversions`.
- Supplier: `Name nvarchar(150) NOT NULL` required/unique; `ContactName nvarchar(150) NULL`; `PhoneNumber nvarchar(20) NULL`; `Email nvarchar(254) NULL`; `Address nvarchar(300) NULL`; `IsActive bit NOT NULL DEFAULT true`. Không unique PhoneNumber hoặc Email.
- Trim khoảng trắng đầu/cuối ở dữ liệu chuỗi Catalog trước khi lưu. Các giá trị unique được so sánh không phân biệt hoa/thường. Không tự động uppercase SKU hoặc Barcode.
- Giữ unique index tại database; Service phải kiểm tra duplicate để trả lỗi phù hợp. Barcode dùng filtered unique index chỉ khi có giá trị nếu SQL Server hỗ trợ theo thiết kế.
- Không có thao tác xóa vật lý Category; Product FK phải ngăn xóa Category đang được tham chiếu. Không có API xóa Category.

**Tác động triển khai:** Migration `AddCatalogAndSupplierManagement` hiện chưa có `Products.UnitName` và chưa thể hiện quy tắc trim/case-insensitive như quyết định mới. Không sửa migration cũ tại lần cập nhật tài liệu này; cần migration/triển khai tương thích riêng được duyệt trước khi áp dụng. Cơ chế collation/index phải bảo đảm so sánh không phân biệt hoa/thường; không suy ra tên collation cụ thể nếu chưa được quyết định. TECH-014 chỉ áp dụng số điện thoại khách hàng, không làm Supplier PhoneNumber/Email unique.

ADR-039 đã được chủ dự án xác nhận. Việc cập nhật schema/code/migration là công việc riêng; không áp dụng hoặc sửa migration cũ trong thay đổi tài liệu này.

**Amendment được duyệt ngày 2026-11-30 (giữ nguyên mã ADR-039):**

| Quyết định bổ sung | Trạng thái | Nội dung |
|---|---|---|
| Category expiry policy | CONFIRMED | Thêm `Category.RequiresExpiryDate bit NOT NULL DEFAULT false`. Product kế thừa chính sách từ Category hiện tại; không thêm `Product.TrackExpiry`. Backend kiểm tra khi tạo/cập nhật dữ liệu Receiving và khi confirm. |
| Category expiry transitions | CONFIRMED | false→true chỉ được phép khi mọi InventoryLot đang có tồn của Product thuộc Category đều có ExpiryDate không NULL; không tự điền ngày cũ. true→false được phép và giữ ngày đã lưu. Backend kiểm tra và thực hiện đồng bộ transaction/concurrency với các luồng thay đổi tồn và nhập/xuất. Quy tắc >= ngày hiện tại theo `Asia/Ho_Chi_Minh` áp dụng cho Lot mới được nhận khi Category yêu cầu expiry. |
| Product Category transitions | CONFIRMED | Chuyển Product sang Category yêu cầu expiry bị chặn nếu Product có InventoryLot còn tồn với ExpiryDate NULL. Chuyển sang Category không yêu cầu expiry được phép và không xóa ExpiryDate cũ. Backend validation phải đồng bộ transaction/concurrency với nhập/xuất. |

Các quy tắc trên không cho phép tự suy đoán/backfill ExpiryDate cho lot cũ. Khi Category yêu cầu expiry, ExpiryDate của lot mới phải có giá trị và lớn hơn hoặc bằng ngày hiện tại theo múi giờ `Asia/Ho_Chi_Minh`. Với lot đã tồn tại, Receiving không được thay đổi ExpiryDate đã lưu; kiểm tra transition trên lot lịch sử tiếp tục yêu cầu ExpiryDate không NULL, không tự backfill dữ liệu cũ.

### ADR-040 – Purchase, Receiving and Inventory (`CONFIRMED`)

**Lịch sử:** Các lựa chọn ban đầu dưới đây từng là giả định triển khai, chưa được phê duyệt. Chúng được giữ để bảo toàn lịch sử ADR; nội dung mâu thuẫn đã được thay thế bởi quyết định CONFIRMED mới nhất ở bảng sau.

**Đề xuất ban đầu (giữ lại làm lịch sử; các phần mâu thuẫn đã bị thay thế bởi quyết định mới):**

1. Không hỗ trợ công nợ nhà cung cấp hoặc tích hợp ngân hàng. BaoMart lưu các khoản thanh toán thủ công CASH/BANK_TRANSFER, reference tùy chọn, người ghi nhận và thời điểm. Cho phép nhiều khoản nhưng không cho tổng vượt Purchase total; chỉ ADMIN/MANAGER ghi nhận. Chỉ xác nhận Receiving khi tổng các khoản bằng đúng tổng Purchase.
2. Số lượng Purchase/Receiving/Inventory dùng `decimal(18,3)` theo một đơn vị cơ sở cố định của Product. Không hỗ trợ đổi đơn vị trong Batch 2C vì schema Product hiện không có `UnitId`.
3. Product purchase unit cost do client gửi; server tính từng dòng và tổng. `LineTotal` làm tròn đến 2 chữ số với `MidpointRounding.AwayFromZero`, sau đó cộng dòng. Không triển khai discount/tax/fee trong Batch 2C vì cách tính chưa được đặc tả.
4. Không theo dõi lot/expiry trong Batch 2C; Database Design hiện để câu hỏi này TBD. Inventory tổng hợp theo Product.
5. Purchase status dùng `DRAFT`, `RECEIVED`, `CANCELLED`; chỉ DRAFT được sửa. Chỉ ADMIN/MANAGER hủy DRAFT chưa có payment. Purchase đã nhận không sửa/hủy/reopen; payment records bất biến.
6. Inventory read dùng `ViewInventoryReports` (ADMIN/MANAGER/WAREHOUSE_STAFF). CASHIER không gọi API tổng kho; tồn giới hạn được xem qua POS sau này.
7. Receiving confirm dùng transaction Serializable, app-managed concurrency tokens và unique index chống duplicate movements. Chưa khẳng định SQL Server concurrency đã được thực nghiệm nếu không có SQL Server test.
8. Các bảng Purchase/Receiving/Inventory tham chiếu Product/Supplier hiện tại; không sửa schema/migration Batch 2B hoặc ADR-039. Migration Batch 2C đặt sau các migration pending; không áp dụng.

ADR-040 hiện có trạng thái tổng thể `CONFIRMED`. Các giả định lịch sử không được xem là quyết định hiện hành nếu mâu thuẫn với bảng quyết định đã duyệt bên dưới.

**Quyết định và trạng thái theo chủ dự án (2026-11-30):**

| Chủ đề | Trạng thái | Quyết định/phạm vi |
|---|---|---|
| Supplier Payment, công nợ, `SupplierPayments`, payment API và payment gate | DEFERRED khỏi MVP | Không tạo bảng/API, không quản lý công nợ; Receiving không phụ thuộc thanh toán. Không nhầm với ADR-009 về QR. |
| Lưu lot/Batch và expiry trong luồng nhập | CONFIRMED | Bắt buộc lưu lô; tồn tra cứu được theo lô và tổng Product; StockMovement truy xuất LotId. |
| `ExpiryDate` | CONFIRMED có điều kiện | Category.RequiresExpiryDate=true thì Lot/ReceivingDetail mới bắt buộc ExpiryDate; false thì được NULL. Product dùng chính sách của Category hiện tại; không dùng `Product.TrackExpiry`. Quy tắc chuyển Category/Product phải kiểm tra inventory lots đang có tồn như amendments ADR-039. |
| Định danh `InventoryLots` | CONFIRMED | Unique theo `(ProductId, SupplierId, LotCode)`, so sánh không phân biệt hoa/thường. LotCode `nvarchar(100) NOT NULL`, trim đầu/cuối, giữ nguyên casing khi lưu. Không đổi collation toàn database; đề xuất collation CI riêng cho cột/unique key nếu cần bảo đảm thống nhất giữa môi trường. |
| Phân bổ lot trong một Receiving | CONFIRMED | Một sản phẩm trong một Receiving có thể được nhận từ nhiều lô; `ReceivingDetail` tham chiếu `LotId`. |
| FIFO/FEFO và cảnh báo hạn sử dụng nâng cao | DEFERRED khỏi MVP | Việc lưu và truy xuất dữ liệu lot/expiry vẫn thuộc MVP. |
| Purchase status/transition | CONFIRMED | Chỉ `DRAFT`, `RECEIVED`, `CANCELLED`; không có `PARTIALLY_RECEIVED`. Chỉ DRAFT được sửa/hủy. Có thể tạo lại Receiving DRAFT sau khi draft cũ CANCELLED; chỉ một Receiving không-CANCELLED/Purchase tại một thời điểm; tối đa một CONFIRMED. |
| Receiving status/transition | CONFIRMED | `DRAFT`, `CONFIRMED`, `CANCELLED`. Draft có thể bị hủy để tiếp tục Purchase; Purchase vẫn DRAFT và được tạo Receiving draft mới. CONFIRMED không sửa/hủy bằng thao tác cancel draft. |
| Quantity validation | CONFIRMED | `ActualReceivedQuantity >= 0`; tổng quantity theo từng PurchaseDetail trên mọi lot không vượt OrderedQuantity. Backend Service validate khi cập nhật và confirm. |
| Hủy do tổng nhận bằng 0 | CONFIRMED | Không confirm. Khi hủy toàn bộ việc nhận, Receiving và Purchase đều CANCELLED, không tạo Inventory/StockMovement. Phân biệt với hủy draft để tiếp tục Purchase, khi đó Purchase vẫn DRAFT. |
| Receiving quyền xác nhận | CONFIRMED | Chỉ ADMIN/MANAGER xác nhận. |
| Receiving cancellation authorization | CONFIRMED | Hủy Receiving DRAFT để tạo lại: ADMIN, MANAGER, WAREHOUSE_STAFF. Hủy cả Receiving và Purchase khi tổng nhận bằng 0: ADMIN, MANAGER. Hủy/sửa Receiving CONFIRMED: không được phép. |
| Tiền và số lượng | CONFIRMED | Currency VND; money `decimal(18,2)`; quantity `decimal(18,3)`; `LineTotal = Quantity × UnitPrice`; làm tròn từng dòng 2 chữ số bằng `MidpointRounding.AwayFromZero`; Purchase Total là tổng LineTotal đã làm tròn. |
| Discount/tax/fee | DEFERRED khỏi MVP | Không tự thêm hoặc tính discount/tax/fee. |
| Inventory Adjustment | DEFERRED khỏi MVP | Không có API hoặc bảng Inventory Adjustment trong MVP; không mô tả chức năng này như đã triển khai. |
| Stocktake | DEFERRED khỏi MVP | Không có API hoặc bảng kiểm kê trong MVP. |
| Receipt printing | CONFIRMED (ADR-013) | In bằng trình duyệt; không tích hợp SDK máy in nhiệt trong MVP. |
| Receiving concurrency | CONFIRMED (yêu cầu) | Confirmation atomic; chống xác nhận/movement trùng và tồn âm; bắt buộc kiểm thử concurrency trên SQL Server. |
| Cơ chế khóa/isolation cụ thể | Implementation detail | Hiện code dùng transaction Serializable, SQL Server `UPDLOCK, HOLDLOCK`, app-managed concurrency token và unique index; phải xác minh bằng SQL Server integration test. Đây không phải phê duyệt rằng code hiện tại đã đáp ứng toàn bộ yêu cầu. |

ADR-008 được đánh dấu CONFIRMED theo quy tắc tiền/làm tròn đã duyệt trong ADR-040; không đổi mã quyết định. ADR-040 không tự phê duyệt schema migration hoặc việc áp dụng migration lên database.

**Amendment được duyệt ngày 2026-11-30 (giữ nguyên mã ADR-040; không tạo ADR mới):**

| Quyết định bổ sung | Trạng thái | Nội dung |
|---|---|---|
| Quantity cap | CONFIRMED | ActualReceivedQuantity không âm và tổng của một PurchaseDetail trên các Lot allocation không vượt OrderedQuantity. |
| Zero-receipt cancellation | CONFIRMED | Hủy cả Receiving và Purchase; không confirm, không ghi tồn hoặc movement. |
| Replace draft | CONFIRMED | Hủy Receiving DRAFT để làm lại giữ Purchase ở DRAFT; tạo Receiving DRAFT mới được phép. |
| LotCode | CONFIRMED | `nvarchar(100) NOT NULL`; trim; lưu đúng casing; unique theo ProductId + SupplierId + LotCode; Service duplicate check và database unique index đều bắt buộc. |
| LotCode comparison case sensitivity | CONFIRMED | So sánh unique không phân biệt hoa/thường; `LOT001`, `Lot001`, `lot001` là duplicate trong cùng Product/Supplier. Trim trước khi so sánh/lưu nhưng không thay đổi casing lưu trữ. Không đổi collation toàn database. |
| Receiving cancellation roles | CONFIRMED | WAREHOUSE_STAFF được hủy DRAFT để tạo lại nhưng không được hủy Purchase/Receiving do tổng nhận bằng 0; ADMIN/MANAGER được hủy cả hai. Receiving CONFIRMED không thể hủy. |
| Lot receipt API contract | CONFIRMED | Frontend gửi `PurchaseLineId`, `ActualReceivedQuantity`, `LotCode`, `ExpiryDate` cho từng allocation khi tạo/cập nhật Receiving DRAFT; không gửi `ProductId`, `SupplierId` hoặc `LotId`. Backend suy ra Product từ PurchaseLine và Supplier từ Purchase, trim LotCode nhưng giữ casing, tìm/tạo Lot theo ProductId + SupplierId + LotCode với so sánh không phân biệt hoa/thường, rồi lưu LotId vào ReceivingDetail. |
| ExpiryDate của lot nhập | CONFIRMED | Nếu Category hiện tại yêu cầu expiry, ExpiryDate bắt buộc và phải >= ngày hiện tại theo `Asia/Ho_Chi_Minh`; nếu không yêu cầu thì được NULL. Nếu Lot đã tồn tại, chỉ tái sử dụng khi ExpiryDate request khớp giá trị đã lưu; khác nhau trả conflict, tuyệt đối không ghi đè ExpiryDate. |
| Đồng thời tạo/reuse InventoryLot | CONFIRMED | Unique index database theo ProductId + SupplierId + LotCode là lớp bảo vệ cuối. Backend phải xử lý race khi nhiều request cùng tạo Lot: không tạo trùng; đọc lại Lot thắng race và kiểm tra ExpiryDate trước khi tiếp tục. |

**Các field trong migration Batch 2C lịch sử (không phải schema MVP đã duyệt):**

| Entity | Field đề xuất/đã scaffold | Type/length | Nullable | Unique |
|---|---|---|---|---|
| `PurchaseOrders` | `PurchaseId`, `SupplierId`, `SupplierNameSnapshot`, `Status`, `TotalAmount`, `CreatedBy`, `CreatedAt`, `Version` | GUID, GUID, `nvarchar(150)`, `nvarchar(20)`, `decimal(18,2)`, GUID, `datetime2`, GUID | No | `PurchaseId` PK |
| `PurchaseOrderDetails` | `PurchaseLineId`, `PurchaseId`, `ProductId`, `ProductNameSnapshot`, `SKUSnapshot`, `OrderedQuantity`, `UnitCost`, `LineTotal` | GUID, GUID, GUID, `nvarchar(200)`, `nvarchar(50)`, `decimal(18,3)`, `decimal(18,2)`, `decimal(18,2)` | No | `PurchaseLineId` PK; `(PurchaseId, ProductId)` unique |
| `SupplierPayments` | `SupplierPaymentId`, `PurchaseId`, `Amount`, `PaymentMethod`, `ReferenceCode`, `PaidAt`, `RecordedBy` | GUID, GUID, `decimal(18,2)`, `nvarchar(20)`, `nvarchar(100)`, `datetime2`, GUID | Chỉ `ReferenceCode` nullable | PK; không có unique business field |
| `Receivings` | `ReceivingId`, `PurchaseId`, `Status`, `CreatedBy`, `CreatedAt`, `ConfirmedBy`, `ConfirmedAt`, `Version` | GUID, GUID, `nvarchar(20)`, GUID, `datetime2`, GUID, `datetime2`, GUID | `ConfirmedBy`, `ConfirmedAt` nullable | `PurchaseId` unique |
| `ReceivingDetails` | `ReceivingLineId`, `ReceivingId`, `PurchaseLineId`, `ReceivedQuantity` | GUID, GUID, GUID, `decimal(18,3)` | No | `(ReceivingId, PurchaseLineId)` unique |
| `Inventory` | `InventoryId`, `ProductId`, `QuantityOnHand`, `UpdatedAt`, `Version` | GUID, GUID, `decimal(18,3)`, `datetime2`, GUID | No | `ProductId` unique |
| `StockMovements` | `StockMovementId`, `ProductId`, `ReceivingId`, `QuantityChange`, `CreatedBy`, `CreatedAt` | GUID, GUID, GUID, `decimal(18,3)`, GUID, `datetime2` | No | `(ReceivingId, ProductId)` unique |

Migration lịch sử `AddPurchasingReceivingInventory` tạo `SupplierPayments` và không lưu lot/expiry. Theo TECH-015/017, schema MVP loại `SupplierPayments` và phải lưu lot/expiry trong luồng nhập kho. Task 2C-03 giữ migration cũ nguyên trạng và tạo `20261130100519_RemoveSupplierPayments` với guard chặn khi có dữ liệu, incoming FK hoặc dependency từ SQL module. Trạng thái (Task 2C-07): đã áp dụng trên `BaoMart_IntegrationTest` sau khi sửa guard 51003 ở Task 2C-06C; chưa áp dụng trên `BaoMart`.

Trong migration lịch sử `AddPurchasingReceivingInventory`, các trường ở bảng trên đều `NOT NULL` trừ `SupplierPayments.ReferenceCode`, `Receivings.ConfirmedBy` và `Receivings.ConfirmedAt`. Các FK đều required ngoại trừ hai FK xác nhận nullable. Check constraints lịch sử: Purchase status thuộc `DRAFT/RECEIVED/CANCELLED`; Receiving status thuộc `DRAFT/CONFIRMED`; `OrderedQuantity > 0`, `UnitCost >= 0`, `ReceivedQuantity >= 0`, `SupplierPayments.Amount > 0`, `Inventory.QuantityOnHand >= 0` và `StockMovements.QuantityChange > 0`. Unique indexes gồm PKs, `PurchaseOrderDetails(PurchaseId, ProductId)`, `Receivings(PurchaseId)`, `ReceivingDetails(ReceivingId, PurchaseLineId)`, `Inventory(ProductId)` và `StockMovements(ReceivingId, ProductId)`. Target model hiện tại không còn SupplierPayments.

Không còn `PENDING_CLARIFICATION` về quy tắc ngày của Lot mới. Collation CI riêng trên LotCode đã được triển khai ở Task 2C-01 (`InventoryLots.LotCode COLLATE SQL_Latin1_General_CP1_CI_AS`, unique `(ProductId, SupplierId, LotCode)`) và đọc lại được trên `BaoMart_IntegrationTest`; không đổi collation toàn database.

### Mâu thuẫn hiện hành cần xử lý trước khi migration/schema được duyệt

- **Task 2C-03 — TECH-015 implementation:** target code/model/API không còn SupplierPayment, payment response fields hoặc Receiving payment gate; migration lịch sử/designer vẫn giữ nguyên và migration forward-only `20261130100519_RemoveSupplierPayments` loại bảng khi precondition an toàn thỏa mãn. Preflight chỉ đọc BaoMart xác nhận bảng hiện không tồn tại và `AddPurchasingReceivingInventory` chưa được áp dụng; migration removal được scaffold sau preflight. Tại thời điểm Task 2C-03 không áp dụng migration. Cập nhật Task 2C-07: đã áp dụng trên `BaoMart_IntegrationTest` (sau khi sửa guard ở 2C-06C), chưa áp dụng trên `BaoMart`.
- **RESOLVED — TECH-017 vs Batch 2C artifacts:** trước Task 2C-01, schema/code Receiving/Inventory không lưu lot/expiry. Đã giải quyết ở Task 2C-01 → 2C-05: InventoryLots, ReceivingDetail/Inventory/StockMovement tham chiếu LotId, tồn theo Lot và tổng theo Product (LotId còn nullable cho dòng legacy theo kế hoạch rollout).
- **OPEN — Expiry rule scope (ghi nhận ở Task 2C-07, chờ chủ dự án quyết định):** quy tắc đã duyệt (ADR-040, BR-INV-016/018) yêu cầu `ExpiryDate >= ngày hiện tại (Asia/Ho_Chi_Minh)` cho Lot mới khi Category yêu cầu expiry. Code hiện áp cho mọi ExpiryDate khác NULL: tạo/sửa draft trả 400 kể cả với Category không yêu cầu expiry và khi tái sử dụng Lot đã có; Confirm trả 409 `LotExpiryDatePassed` nếu Lot đã quá hạn. Chưa có quyết định cho các trường hợp này; không sửa code hoặc quy tắc khi chưa có quyết định.
- **Trạng thái triển khai Task 2C-01:** Product Entity/API đã có UnitName với request bắt buộc, validation trim/độ dài và mapping response. Hai migration source `20261130092904_AddLotBasedInventorySchema` và `20261130092938_RequireProductUnitName` thêm schema Lot và chuyển UnitName từ nullable sang NOT NULL có guard. Tác vụ không áp dụng migration và không xác minh lại trạng thái DB sau lần preflight trước đó; mỗi môi trường cần preflight mới và mapping UnitName lịch sử được chủ dự án duyệt trước migration thứ hai. Đã sinh/rà SQL forward nhưng không thực thi; chưa xác minh trực tiếp collation/index trên SQL Server.
- **GAP — remaining ADR-039 catalog behavior:** Category-delete protection and complete catalog case-insensitive normalization/database guarantees still require their own implementation/migration verification.
- **Task 2C-04 implementation status:** Receiving lifecycle (DRAFT/CONFIRMED/CANCELLED), multi-lot allocation, lot reuse/expiry conflict, cancel-draft và zero-receipt cancel đã triển khai trong source; migration `AddReceivingLifecycle` đã áp dụng trên `BaoMart_IntegrationTest`, chưa áp dụng trên `BaoMart`. Per-lot inventory và bỏ guard expiry-required đã hoàn thành ở Task 2C-05.
- **Task 2C-05 implementation status:** Receiving confirm ghi Inventory và StockMovement theo Lot trong một transaction; API đọc tồn trả tổng Product kèm số dư từng lot; không có migration. Locking protocol: Purchase → Receiving → Category → Product → Inventory. Deadlock retry và test SQL Server để Task 2C-06.
- **Task 2C-06A technical note (không phải thay đổi nghiệp vụ):** thêm index lookup không-filter IX_Receivings_PurchaseId_AllStatuses, IX_ReceivingDetails_ReceivingId, IX_StockMovements_ReceivingId (migration AddReceivingLookupIndexes; đã áp dụng trên `BaoMart_IntegrationTest`, chưa áp dụng trên `BaoMart`) để các truy vấn Serializable theo PurchaseId/ReceivingId không quét bảng; ProductService khóa cả Category hiện tại và đích theo id tăng dần. ADR-039/040 không đổi.
- **Task 2C-06C technical note (được chủ dự án duyệt; không phải thay đổi nghiệp vụ):** guard 51003 của `RemoveSupplierPayments` loại trừ check constraint, default constraint và computed column thuộc chính `SupplierPayments`; dependency bên ngoài (view/procedure/function/trigger) vẫn chặn. Migration ID và các guard 51000–51002 không đổi.
- **Task 2C-06E technical note (được chủ dự án duyệt; không phải thay đổi nghiệp vụ):** Receiving create/update/confirm khóa Category trước mọi truy vấn đọc bảng con; bốn truy vấn đọc bảng con trên SQL Server dùng `READCOMMITTEDLOCK` dựa trên điều kiện mọi writer bảng con khóa Purchase (và Receiving) bằng `UPDLOCK, HOLDLOCK` trước. Không retry 1205, không `FORCESEEK`. Kiểm chứng ở Task 2C-06F: 12/12 SQL Server test PASS, không có deadlock 1205 mới. Giao thức ở `04-database-design.md`.
- **Task 2C-01 lot model status:** InventoryLots and nullable transitional LotId properties/FKs/indexes are present in source. *Cập nhật Task 2C-07:* lot-aware Receiving và inventory workflow đã triển khai ở Task 2C-04/2C-05; LotId vẫn nullable chỉ để giữ dòng legacy, cho tới khi có đối soát dữ liệu lịch sử được duyệt.
- **GAP — TECH-014/020/021 chưa triển khai:** Backend hiện chưa có Customer, CashSession hay cash reconciliation model/flow để kiểm chứng uniqueness số điện thoại khách hàng, giới hạn một ca mở hoặc cách tính tiền mặt kỳ vọng; các quyết định đã chốt cần được áp dụng khi module tương ứng được triển khai.
- **GAP — TECH IDs:** TECH-008/010/016/025/026/027/028/031/032 không xuất hiện trong repository hiện tại; chưa thể trích mô tả/đưa đề xuất mặc định nếu chưa biết chủ đề của từng mã.
