# 09. Kế hoạch triển khai BaoMart

## Nguyên tắc
Triển khai theo lát cắt dọc (vertical slice), hoàn thành Backend + Frontend + kiểm thử cho từng module. Không tạo hàng loạt màn hình giả lập trước khi API/nghiệp vụ rõ ràng.

## Giai đoạn 0 – Rà soát và chốt yêu cầu
- Đọc toàn bộ tài liệu và sơ đồ kiến trúc.
- Kiểm tra repository hiện tại.
- DBMS SQL Server đã được chốt.
- Các quyết định nghiệp vụ chính đã được chốt: nhận một lần, cho nhận thiếu nhưng không vượt OrderedQuantity; QR do thu ngân xác minh thủ công; hạn trả lỗi cửa hàng 72 giờ; hoàn tiền theo đúng tỷ lệ/phương thức gốc; bằng chứng bắt buộc cho lỗi cửa hàng; không quản lý thanh toán nhà cung cấp trong MVP; lưu/truy xuất lot và expiry theo Category.RequiresExpiryDate; một `UnitName` cho mỗi sản phẩm; một ca mở trên mỗi nhân viên; đối soát chỉ trừ refund thực chi từ quỹ tiền mặt; in hóa đơn bằng trình duyệt. ADR-013, ADR-039 và ADR-040 đã CONFIRMED. Không dùng Product.TrackExpiry. Lot mới thuộc Category yêu cầu expiry phải có ExpiryDate >= ngày hiện tại theo `Asia/Ho_Chi_Minh`.
- Chốt ERD, trạng thái nghiệp vụ và hợp đồng API.
**Đầu ra:** tài liệu đã duyệt, ERD, danh sách quyết định.

## Giai đoạn 1 – Nền tảng dự án
- Tạo cấu trúc Frontend/Backend.
- Cấu hình môi trường, app settings và secrets.
- Cấu hình EF Core và tạo migration đầu tiên chỉ cho Authentication (`Users`, `Employees`) theo ADR-036; cấu hình collation `Users.Email` rõ trong EF Core, không đổi collation toàn database.
- Cấu hình logging, validation, exception handling, Swagger.
- Tạo shared UI components, Axios client, routing.
**Nghiệm thu:** chạy được cả hai ứng dụng; kết nối DB; health endpoint hoạt động.

**Phạm vi migration đầu tiên (đã chốt):** Chỉ tạo `Users` và `Employees`. Không đưa Roles/Permissions hoặc các bảng nghiệp vụ vào migration này. Các module còn lại được triển khai bằng migration tiếp theo sau khi Entity, quan hệ và quy tắc nghiệp vụ tương ứng được phê duyệt. Giữ nguyên collation database hiện tại; riêng `Users.Email` dùng `SQL_Latin1_General_CP1_CI_AS` theo ADR-036.

## Giai đoạn 2 – Authentication/JWT và RBAC theo Role cố định
- Nền tảng Authentication/JWT, Seed tài khoản ADMIN và Role-based Authorization đã được triển khai theo ADR-015–037 (Tasks 1.43–1.67).
- Chỉ Login và Health công khai; các API nghiệp vụ yêu cầu JWT hợp lệ.
- Role hiện tại được tra cứu từ database theo `sub` ở mỗi lần authorization; không thêm Role claim vào JWT, không tạo Permission/UserRoles/RolePermissions.
- Mười bốn policy cố định đã đăng ký. Chỉ gắn policy lên endpoint khi module/use case tương ứng được triển khai và nghiệp vụ đã được duyệt; kiểm tra ownership đơn hàng cần nằm trong module Orders.
- Quan hệ Employee–User (cập nhật Task 8.5.13/8.5.14, thay quy tắc 1:1 bắt buộc trước đây): một Employee có thể chưa có User; một User luôn gắn với đúng một Employee; mỗi Employee có tối đa một User. Tạo Employee (`POST /employees`, MANAGER) và tạo User (`POST /accounts`, ADMIN) là hai quy trình riêng. ADMIN chọn Employee qua `GET /accounts/available-employees` (Task 8.5.15.1; chỉ Employee đang hoạt động và chưa có User, chỉ trả `employeeId`/`fullName`/`phoneNumber`, tối đa 100 mỗi trang); không có thay đổi schema hoặc migration.
- Quản lý hồ sơ nhân viên dùng `ManageEmployees` (MANAGER); quản lý tài khoản và gán một trong bốn Role cố định dùng `ManageAccounts` (ADMIN). ADMIN chỉ quản lý tài khoản, không có quyền nghiệp vụ; MANAGER không quản lý thông tin đăng nhập hoặc Role. `Employees.IsActive` và `Users.IsActive` độc lập: Employee bị khóa vẫn đăng nhập được nếu User còn hoạt động nhưng không dùng được POS. Giai đoạn Authentication/JWT không cung cấp API đăng ký công khai; các API quản lý tài khoản thuộc phạm vi module/use case được triển khai và phê duyệt riêng.
- MVP không có Refresh Token, Logout API hoặc blacklist.
**Nghiệm thu:** Authentication/JWT khớp ADR-015–037; test login, seed, token validation, 401/403, role change và ADR-021. Chưa áp dụng migration `AddRoleBasedAuthorization` vào BaoMart nếu chưa được phê duyệt rõ.

### Task 1.43 – Thiết lập Backend test project với xUnit (Hoàn thành)
- **Mục tiêu:** Tạo nền tảng test .NET cho Backend.
- **Phạm vi:** Project xUnit tham chiếu Backend; test độc lập với dữ liệu production và production secret.
- **File đã tạo:** `Backend.Tests/Backend.Tests.csproj`.
- **Nghiệm thu:** Restore/build/test project thành công; framework xUnit được nhận diện.
- **Kiểm thử/kết quả:** Test project đã được dựng và chạy; các test nghiệp vụ được bổ sung cùng Tasks 1.45 trở đi.
- **Phụ thuộc:** Không.

### Task 1.44 – Thiết lập Frontend test runner với Vitest + React Testing Library (Hoàn thành)
- **Mục tiêu:** Tạo nền tảng test component/service cho Frontend.
- **Phạm vi:** Cấu hình Vitest, React Testing Library và môi trường DOM; thêm test scripts.
- **File đã tạo/chỉnh sửa:** `Frontend/package.json`, lockfile hiện có, `Frontend/vite.config.ts`, file setup test.
- **Nghiệm thu:** Test script và production build chạy thành công; test không gọi API production hoặc yêu cầu production secret.
- **Kiểm thử/kết quả:** Test runner hiện chưa có test source; `npm test` chấp nhận 0 test và production build thành công.
- **Phụ thuộc:** Không.

### Task 1.45 – Triển khai User/Employee persistence (Hoàn thành)
- **Mục tiêu:** Triển khai Entity, EF Core mapping, DbContext và Repository theo các quyết định đã chốt tại thời điểm thực hiện.
- **Phạm vi:** GUID/`uniqueidentifier` cho hai PK; required FK `Users.EmployeeId` cùng kiểu và unique; quan hệ 1:1; không thêm trường Employee chưa được duyệt.
- **File đã tạo/chỉnh sửa:** `Backend/Models/User.cs`, `Backend/Models/Employee.cs`, `Backend/Data/AppDbContext.cs`, `Backend/Repositories/IUserRepository.cs`, `Backend/Repositories/UserRepository.cs`, `Backend/Program.cs` và test files.
- **Nghiệm thu:** Mapping và repository hoạt động; Email được canonicalize; không lưu mật khẩu rõ; không thêm Role/Permission.
- **Kiểm thử/kết quả:** 4 xUnit tests cho model mapping, quan hệ/index và chuẩn hóa Email đã pass. Không tạo migration hoặc cập nhật database.
- **Phụ thuộc:** Task 1.43 và ADR-034; Task 1.44 không phải điều kiện tiên quyết.

### Task 1.46 – Thiết kế cơ chế seed an toàn (Hoàn thành)
- **Mục tiêu:** Khảo sát lựa chọn seed và các thông số User/Employee còn TBD trước khi triển khai.
- **Phạm vi:** So sánh SQL script, command riêng và startup seeder; đề xuất cách cấp mật khẩu, xử lý trùng, transaction, Email, PasswordHash và quan hệ User–Employee.
- **File:** Không tạo hoặc chỉnh sửa file trong Task 1.46; kết quả khảo sát được trình bày để chủ dự án quyết định.
- **Nghiệm thu:** Chủ dự án chọn phương án và xác nhận các thông số cần thiết; không viết seed code, tạo tài khoản hoặc migration.
- **Kiểm thử:** Không áp dụng; đây là task khảo sát/đề xuất.
- **Phụ thuộc:** Task 1.45.

### Task 1.46A – Ghi nhận quyết định seed và hoàn thiện User/Employee Database Design (Hoàn thành)
- **Mục tiêu:** Ghi nhận phê duyệt seed và đồng bộ Database Design với ADR-035.
- **Phạm vi:** Thêm ADR-035; cập nhật Email/PasswordHash, quan hệ User–Employee và thứ tự triển khai Authentication.
- **File đã chỉnh sửa:** `docs/decision-log.md`, `docs/04-database-design.md`, `docs/09-implementation-plan.md`.
- **Nghiệm thu:** ADR-015–034 không bị sửa; thông số đã duyệt được ghi rõ; tại thời điểm Task 1.46A, collation cụ thể còn TBD (được chốt sau đó tại ADR-036); không chỉnh sửa code/database.
- **Kiểm thử:** `git diff --check`; rà soát diff tài liệu để không còn TBD mâu thuẫn với ADR-035.
- **Phụ thuộc:** Task 1.46 và phê duyệt của chủ dự án, đã hoàn tất.

### Task 1.47 – Triển khai seed command an toàn (Hoàn thành)
- **Mục tiêu:** Cấp tài khoản nhân viên qua command/console tool riêng theo ADR-034/035.
- **Phạm vi:** Operator nhập EmployeeId GUID tồn tại hoặc GUID mới; tạo Employee/User nguyên tử; dùng `PasswordHasher<TUser>` và quy tắc ADR-018/019; User mới có `IsActive = true`.
- **File đã tạo/chỉnh sửa:** `Backend.Seed/`; `Backend/Repositories/AccountSeedRepository.cs`; `Backend/Seeding/AccountSeedResult.cs`; `Backend/Data/AppDbContext.cs`; các file test trong `Backend.Tests/`. Không tạo API đăng ký/quản trị hoặc startup seeder.
- **Nghiệm thu:** Hidden password input, không nhận mật khẩu qua arguments; kiểm tra Email/EmployeeId trùng và không ghi đè User có sẵn; một transaction bao trọn việc tạo Employee/User, lỗi phải rollback; xác nhận rõ môi trường/database đích trước thao tác; không log mật khẩu, PasswordHash hoặc thông tin đăng nhập; command không chạy tự động khi Backend startup.
- **Kiểm thử:** `dotnet test Backend.Tests\Backend.Tests.csproj` — đạt 18/18 tests; kiểm tra tạo User cho Employee hiện có/tạo Employee mới, Email/Employee trùng, password boundaries, rollback, không lộ bí mật và xác nhận target. `dotnet build Backend.Seed\Backend.Seed.csproj --no-restore` — thành công. Smoke test khi không đặt environment — command từ chối chạy với exit code 2. Chỉ dùng SQLite in-memory và dữ liệu giả; không kết nối database thật.
- **Cảnh báo:** Restore/build hiện báo NU1902/NU1903 cho dependency hiện có `System.Security.Cryptography.Pkcs` 9.0.4; không nâng cấp package ngoài phạm vi Task.
- **Phụ thuộc:** Tasks 1.43, 1.45 và 1.46A. Tên SQL Server collation CI_AS phải được chốt trước khi tạo migration; không tạo hoặc áp dụng migration Production trong task này.

### Task 1.48 – Triển khai JWT configuration và token service (Hoàn thành)
- **Mục tiêu:** Phát hành JWT đúng các ADR-026–033: HS256, key Base64 tối thiểu 32 bytes, `iss`/`aud` cố định, thời hạn 30 phút và Clock Skew bằng 0.
- **Phạm vi:** Load key theo môi trường đã chốt; fail-fast khi thiếu hoặc sai định dạng; tạo claims `sub`, `email`, `iat`, `exp`, `iss`, `aud`; chỉ dùng key hiện tại.
- **File đã tạo/chỉnh sửa:** `Backend/Options/JwtOptions.cs`, `JwtOptionsValidator.cs`, `JwtTokenValidationParametersFactory.cs`; `Backend/DependencyInjection/JwtServiceCollectionExtensions.cs`; `Backend/Services/IAccessTokenService.cs`, `AccessTokenResult.cs`, `AccessTokenService.cs`; `Backend/Program.cs`, `Backend/Backend.csproj`; `Backend.Tests/Services/AccessTokenServiceTests.cs`, `JwtOptionsValidatorTests.cs`.
- **Nghiệm thu:** User Secrets được nạp trong Development; Environment Variable `Jwt__SigningKey` được bind theo cấu hình .NET; startup fail-fast nếu thiếu/key Base64 sai/key dưới 32 bytes; tạo HS256 token có `sub`, `email`, `iat`, `exp`, `iss`, `aud`; issuer/audience cố định; lifetime/ExpiresIn 1800 giây; validation yêu cầu chữ ký, issuer, audience, lifetime, HS256 và Clock Skew bằng zero. Không log hoặc hardcode Signing Key. Không triển khai Login/Auth Service/middleware.
- **Kiểm thử:** `dotnet test Backend.Tests\Backend.Tests.csproj` — đạt 27/27 tests; kiểm tra options thiếu/sai/ngắn, startup fail-fast, lỗi không log giá trị key, chữ ký, issuer/audience/algorithm, claims và lifetime. `dotnet build Backend\Backend.csproj --no-restore` — thành công. Test dùng key ngẫu nhiên trong bộ nhớ; không tạo hoặc lưu Signing Key sử dụng thật.
- **Cảnh báo:** Build/restore vẫn báo NU1902/NU1903 cho dependency hiện có `System.Security.Cryptography.Pkcs` 9.0.4; không cập nhật package ngoài phạm vi.
- **Phụ thuộc:** Task 1.43 và ADR-026–033. Theo thứ tự kế hoạch, thực hiện sau Task 1.47; logic token không phụ thuộc trực tiếp vào seed command.

### Task 1.49 – Triển khai Authentication Service và Login API (Hoàn thành)
- **Mục tiêu:** Đăng nhập Email + Password qua Controller → Service → Repository.
- **Phạm vi:** Chuẩn hóa Email theo ADR-017; verify bằng `PasswordHasher<TUser>` theo ADR-018; từ chối user inactive; trả Login Response theo ADR-015; không thêm rate limit hoặc API quản trị/đăng ký.
- **File đã tạo/chỉnh sửa:** `Backend/Controllers/AuthController.cs`; `Backend/Services/AuthenticationService.cs`, `IAuthenticationService.cs`; `Backend/DTOs/Auth/LoginRequestDto.cs`; `Backend/Program.cs`; `Backend/ExceptionHandling/ApiExceptionHandler.cs`; tests trong `Backend.Tests/Controllers/`, `Backend.Tests/Services/` và `Backend.Tests/ExceptionHandling/`; `Backend.Tests/Backend.Tests.csproj`; `docs/05-api-specification.md`, `docs/09-implementation-plan.md`.
- **Nghiệm thu:** `POST /api/v1/auth/login` trả response trực tiếp theo ADR-015; Email canonicalized; password giữ nguyên; User inactive, không tồn tại hoặc sai mật khẩu cùng trả 401 chung; request không hợp lệ trả 400; lỗi hệ thống trả 500 tổng quát. Login được đánh dấu `AllowAnonymous`; không thêm JWT middleware hoặc bảo vệ business API.
- **Kiểm thử:** `dotnet test Backend.Tests\Backend.Tests.csproj` — đạt 37/37 tests; có unit tests dùng repository/hasher/token doubles và TestServer tests cho route, 200/400/401/405/500, JSON contract và lỗi tổng quát. `dotnet build Backend\Backend.csproj --no-restore` — thành công. Không kết nối database thật.
- **Cảnh báo:** Build/restore vẫn báo NU1902/NU1903 cho dependency hiện có `System.Security.Cryptography.Pkcs` 9.0.4; không cập nhật package ngoài phạm vi.
- **Phụ thuộc:** Tasks 1.45, 1.47 và 1.48.

### Task 1.50 – Bảo vệ API bằng JWT Authentication/Authorization (Hoàn thành)
- **Mục tiêu:** Chỉ `POST /api/v1/auth/login` và `GET /api/v1/health` công khai theo ADR-025.
- **Phạm vi:** Đăng ký JWT Bearer dùng `JwtTokenValidationParametersFactory`; cấu hình fallback authorization policy; đánh dấu Login và Health public; không triển khai Role/Permission.
- **File đã tạo/chỉnh sửa:** `Backend/DependencyInjection/JwtServiceCollectionExtensions.cs`, `Backend/Program.cs`, `Backend/Controllers/HealthController.cs`, `Backend/Backend.csproj`, `Backend.Tests/Controllers/JwtAuthenticationIntegrationTests.cs`, `docs/05-api-specification.md`, `docs/09-implementation-plan.md`. Thêm `Microsoft.AspNetCore.Authentication.JwtBearer` 10.0.15; nâng `System.IdentityModel.Tokens.Jwt` lên 8.19.2 để tương thích dependency.
- **Nghiệm thu:** `UseAuthentication()` đứng trước `UseAuthorization()`; fallback policy bảo vệ endpoint không có metadata public; chỉ Login và Health được `AllowAnonymous`. Xác minh chữ ký/HS256/issuer/audience/lifetime/Clock Skew zero, cùng `sub` GUID, `email`, `iat` và loại bỏ claim ngoài hợp đồng. Không có business API production hoặc role policy mới.
- **Kiểm thử:** `dotnet test Backend.Tests\Backend.Tests.csproj` — đạt 50/50 tests, gồm 13 JWT integration cases: Login/Health public, business endpoint yêu cầu token, token hợp lệ được chấp nhận, token sai chữ ký/hết hạn/chưa hiệu lực/sai issuer/audience/thuật toán hoặc thiếu `sub`/`email`/`iat` bị từ chối; kiểm tra chính xác danh sách endpoint public. `dotnet build Backend\Backend.csproj` — thành công. Test dùng TestServer và key ngẫu nhiên trong bộ nhớ; không kết nối SQL Server.
- **Cảnh báo:** Build/test còn báo NU1902/NU1903 cho dependency hiện có `System.Security.Cryptography.Pkcs` 9.0.4; không thuộc phạm vi Task 1.50.
- **Phụ thuộc:** Tasks 1.48 và 1.49.

### Task 1.51 – Tích hợp Authentication với Frontend (Hoàn thành)
- **Mục tiêu:** Kết nối màn Login với API và duy trì trạng thái xác thực trong phiên tab.
- **Phạm vi:** Gọi Login API theo DTO đã chốt; lưu Access Token trong `sessionStorage`; dùng Axios client chung để gắn Bearer token, loại trừ Login; khôi phục trạng thái phiên và logout phía Frontend theo ADR-023/024; không có refresh hoặc Logout API.
- **File đã tạo/chỉnh sửa:** `Frontend/src/services/auth/auth.types.ts`, `authService.ts`, `authSession.ts`, `Frontend/src/services/apiClient.ts`, `Frontend/src/contexts/AuthContext.tsx`, `Frontend/src/main.tsx`, `Frontend/src/pages/LoginPage.tsx`, `DashboardPage.tsx`, `Frontend/src/routes/AppRoutes.tsx`, `ProtectedRoute.tsx`, tests `authSession.test.ts`, `apiClient.test.ts`, `LoginPage.test.tsx`, và `docs/09-implementation-plan.md`.
- **Nghiệm thu:** Request/response Login giữ nguyên API contract; UI có validation, thông báo lỗi tổng quát và loading state; token chỉ ở `sessionStorage`, không lưu Password; Login không nhận Bearer token cũ; 401 từ API nghiệp vụ xóa phiên và điều hướng Login; logout xóa token và auth state; Login public, `/dashboard` được bảo vệ, người đã đăng nhập ở Login được đưa về Dashboard. Dashboard chỉ là trang đích tối thiểu vì chưa có màn hình nghiệp vụ.
- **Khôi phục phiên:** Frontend kiểm tra định dạng JWT, thuật toán/issuer/audience, GUID `sub`, `email`, `iat` và `exp` còn hạn trước khi khôi phục UI state. Không có API introspection/`auth/me` đã triển khai trong Backend; kiểm tra chữ ký vẫn thuộc Backend và token bị Backend từ chối sẽ phát sinh 401 để xóa phiên. Không tự refresh hoặc gọi Login API khi khởi động.
- **Kiểm thử/kết quả:** `cd Frontend; npm test` — đạt 20/20 tests; `cd Frontend; npm run build` — thành công; `cd Frontend; npm run lint` — thành công. Tests mock API, không cần Backend hoặc SQL Server.
- **Phụ thuộc:** Tasks 1.44, 1.49 và 1.50.

### Task 1.52 – Kiểm thử tích hợp và regression
- **Mục tiêu:** Xác nhận toàn bộ luồng Authentication/JWT Backend–Frontend theo ADR-015–035.
- **Phạm vi:** Chạy test tự động; khắc phục lỗi thuộc phạm vi Auth; kiểm tra không có credential hoặc production secret trong source/Git/log.
- **File đã tạo/chỉnh sửa:** `Backend.Tests/Controllers/AuthenticationEndToEndIntegrationTests.cs`, `Backend.Tests/Helpers/SqliteTestProvider.cs`, `Backend.Tests/Seeding/AccountSeedServiceTests.cs` và mục Task 1.52 này.
- **Đã kiểm chứng:** Integration test dùng AccountSeedCommandRunner, SQLite in-memory, PasswordHasher, repository, Login API, JWT issuance và authorization middleware; tài khoản seed đăng nhập được, không token bị 401, token hợp lệ gọi được endpoint test-only, tài khoản inactive không đăng nhập được. Test cũng xác nhận User.Email đã canonicalize và phản hồi Login chỉ trả Email, không có Refresh Token/PasswordHash. Test-only endpoint không được thêm vào production API.
- **Regression:** `dotnet test .\Backend.Tests\Backend.Tests.csproj` — đạt 51/51; `dotnet build .\Backend\Backend.csproj --no-restore` — thành công; `npm test` trong `Frontend/` — đạt 20/20; `npm run lint` — thành công; `npm run build` — thành công.
- **Security review:** `dotnet list .\Backend\Backend.csproj package --vulnerable --include-transitive` và lệnh tương ứng cho `Backend.Seed` đều phát hiện transitive `System.Security.Cryptography.Pkcs` 9.0.4 với GHSA-846f-f764-76mx (High) và GHSA-2fmv-rv2c-59x7 (Moderate). Chưa đổi phiên bản; cần rà soát dependency chain và đề xuất nâng cấp tương thích riêng. Rà soát mã nguồn/config không tìm thấy signing key/JWT/private key dạng literal hoặc lệnh log có chứa password/token/signing key. Các tham chiếu `localStorage` trong Frontend chỉ nằm ở tests để dọn và xác nhận không lưu token; runtime dùng `sessionStorage`.
- **Giới hạn/chưa nghiệm thu đầy đủ tại thời điểm Task 1.52:** Không có SQL Server test environment được xác nhận nên chưa kiểm chứng hành vi SQL Server thực tế, bao gồm collation CI_AS; tên collation khi đó còn TBD (được chốt sau đó tại ADR-036). Không chạy seed/migration trên database thật. Unit/integration tests hiện dùng SQLite in-memory và dữ liệu giả. Chưa xử lý advisory High/Moderate nêu trên.
- **Đánh giá:** Các luồng Authentication đã được kiểm chứng bằng test cô lập, nhưng Task 1.52 chưa đủ điều kiện đánh dấu hoàn thành/cho phép chuyển sang chức năng nghiệp vụ cho đến khi rà soát dependency vulnerability và xác nhận collation cùng kiểm thử trên SQL Server phù hợp. Không thêm Refresh Token, blacklist, Role/Permission hoặc API account management.
- **Phụ thuộc:** Tasks 1.43–1.51.

### Cập nhật trạng thái sau Task 1.52 (2026-11-30)
- Tasks 1.63–1.67 đã bổ sung Role/User mapping, migration `AddRoleBasedAuthorization`, ADMIN assignment trong Backend.Seed, test Seed, RoleAuthorizationHandler và 14 policy theo ADR-037. Các nội dung này thay thế ghi chú lịch sử Task 1.52 rằng RBAC chưa có trong phạm vi; các quyết định ADR-015–037 không bị thay đổi.
- Batch 1 kiểm tra SQL Server chỉ đọc: `sql1` đang chạy; BaoMart ONLINE; migration history hiện chỉ có `20261130050124_InitialAuthentication`; Users = 0, Employees = 0; database collation và `Users.Email` đều là `SQL_Latin1_General_CP1_CI_AS`. Migration `AddRoleBasedAuthorization` chưa được áp dụng.
- Xem [Hướng dẫn vận hành Seed ADMIN](./10-seed-admin-operations.md) trước khi operator chạy Seed sau khi migration được phê duyệt và áp dụng riêng.
- Kiểm tra dependency advisory hiện tại bằng `dotnet list ... package --vulnerable --include-transitive` cho Backend và Backend.Seed không phát hiện package vulnerable. Cảnh báo lịch sử tại Task 1.52 liên quan `System.Security.Cryptography.Pkcs` 9.0.4 không còn xuất hiện ở dependency graph hiện tại; Batch 1 không thay đổi dependency.

## Giai đoạn 3 – Danh mục và dữ liệu nền
- Categories, Brands (nếu được duyệt), Products, Variants, Images.
- Customers, CustomerGroups, Suppliers.
- Tìm kiếm, lọc, phân trang.
- MVP: mỗi Product chỉ có một đơn vị; dùng đơn vị đó cho nhập, tồn và bán. Không làm chuyển đổi đơn vị/`UnitConversions`. Số điện thoại khách hàng không unique.
**Nghiệm thu:** CRUD, validation, không xóa cứng dữ liệu đã tham chiếu.

## Giai đoạn 4 – Kho và nhập hàng
- Inventory, StockMovements.
- Purchase Orders/Details và nhận hàng.
- Stocktakes/Details và Inventory Adjustment: DEFERRED khỏi MVP; không tạo API hoặc bảng cho các chức năng này.
- Lưu lot và hạn sử dụng trong dữ liệu nhập kho; chốt field/type/nullability và phân bổ nhiều lot trước khi hoàn thiện schema. Có thể hoãn cảnh báo expiry và FIFO/FEFO nâng cao.
- Không có SupplierPayments, quản lý công nợ hay payment gate trong luồng xác nhận Receiving (TECH-015).
**Nghiệm thu:** transaction, movement ledger, concurrency và test nhận trùng.

## Giai đoạn 5 – POS và thanh toán
- POS product lookup/cart.
- Checkout, Orders/Details, Payments, Invoices.
- Idempotency, kiểm tra tồn, snapshot dữ liệu.
**Nghiệm thu:** không bán vượt tồn, không tạo đơn trùng, rollback đúng.

## Giai đoạn 6 – Ca thu ngân, khuyến mãi, trả hàng
- CashSessions/CashTransactions.
- Ràng buộc tối đa một ca đang mở trên mỗi nhân viên, có chống mở đồng thời; đối soát tiền mặt chỉ trừ refund thực sự chi từ quỹ tiền mặt (TECH-020/021).
- Promotions/Coupons.
- Returns/ReturnDetails và refund.
**Nghiệm thu:** đối soát tiền mặt; xác minh QR thủ công có audit; giới hạn coupon; kiểm soát số lượng trả; kiểm tra hạn 72 giờ; bắt buộc bằng chứng lỗi cửa hàng; hoàn tiền đúng tỷ lệ và phương thức Payment gốc.

## Giai đoạn 7 – Dashboard, báo cáo, audit
- KPI và báo cáo.
- AuditLogs (deferred khỏi MVP theo ADR-038; chỉ triển khai khi được duyệt riêng).
- Export nếu được duyệt.
**Nghiệm thu:** số liệu khớp với giao dịch nguồn; phân quyền báo cáo đúng.

## Giai đoạn 8 – Hoàn thiện và phát hành
- Kiểm thử tích hợp/hồi quy.
- Kiểm tra bảo mật cơ bản.
- Backup/restore thử nghiệm.
- Tối ưu truy vấn và phân trang.
- Hướng dẫn cài đặt, cấu hình và vận hành.
**Nghiệm thu:** build sạch, test quan trọng đạt, tài liệu triển khai đầy đủ.

## Quy trình làm việc của Agent
1. Đọc instructions và tài liệu liên quan.
2. Trước mỗi giai đoạn, lập checklist file sẽ tạo/sửa.
3. Không sửa phạm vi ngoài nhiệm vụ.
4. Viết test cùng với code.
5. Chạy build/test và báo kết quả thực tế.
6. Cập nhật tài liệu nếu có thay đổi được duyệt.
7. Dừng và hỏi người dùng khi gặp quyết định TBD.

## Batch 2A – Employee Management và Account Management
- **Trạng thái:** Đã được duyệt để triển khai; AuditLog được hoãn.
- **Phạm vi:** Thêm đúng ba trường Employee `FullName` (`nvarchar(150)`), `PhoneNumber` (`nvarchar(20)` nullable), `IsActive` (`bit`, mặc định true); API hồ sơ Employee và Account; tạo Employee/User nguyên tử; đồng bộ trạng thái; ADMIN-only email/role/password operations; bảo vệ ADMIN cuối cùng.
- **Schema transition:** Employee hiện hữu không có tên đã được cung cấp. Migration đầu tiên thêm `FullName` nullable, không tạo tên giả, và thêm `PhoneNumber` nullable/`IsActive` NOT NULL default true. Sau khi tên thật được backfill, tạo migration riêng để đặt `FullName` NOT NULL. Không áp dụng migration trong Batch 2A.
- **Đã thay thế (Task 8.5.13/8.5.14):** quy tắc tạo Employee/User nguyên tử và đồng bộ trạng thái không còn áp dụng; xem Giai đoạn 2 và `07-roles-permissions.md` mục 3.
- **Bảo mật:** Giữ nguyên JWT/Login/14 policies. AuditLog không có trong Batch 2A; không tạo bảng/migration hoặc logging thay thế.
- **Kiểm thử/nghiệm thu:** xUnit cho validation, authorization, transaction rollback, đồng bộ Employee/User và last-admin guard. SQL Server lock/concurrency cần integration test cô lập nếu môi trường hỗ trợ; nếu không, báo rõ chưa xác minh thực tế. Chạy Backend tests/build; không kết nối hoặc cập nhật database BaoMart.

## Batch 2B – Category, Product và Supplier API
- **Trạng thái quyết định:** ADR-039 đã CONFIRMED. API backend đã triển khai; migration hiện tại chỉ scaffold và chưa đồng bộ `UnitName`, trim và case-insensitive uniqueness; chưa áp dụng.
- **Phạm vi:** Category/Product/Supplier entities, EF mapping, DTO, Repository, Service, controllers, authorization và HTTP integration tests. Không triển khai Frontend, Inventory, Stock In, checkout hoặc công nợ nhà cung cấp.
- **Migration:** `AddCatalogAndSupplierManagement` tạo ba bảng mới, FK Product→Category và các unique indexes. Không sửa migration cũ, không áp dụng migration, không chạy seed. Generated SQL cần được kiểm tra trước khi duyệt áp dụng.
- **Nghiệm thu:** Backend build và test suite pass; API permission matrix đúng; pending model changes bằng không; routes không có DELETE; trim/case-insensitive duplicate behavior có test; unique database index giữ nguyên; không xóa Category đang được Product tham chiếu.
- **Ranh giới batch sau:** Batch 2C cần kiểm tra trạng thái Product/Category khi bán và Supplier khi nhập; Batch 2B không tạo tồn kho hoặc phiếu nhập.

## Batch 2C-00 – Contract Finalization & Read-only Database Preflight
- **Trạng thái:** Contract LotCode + ExpiryDate đã được chủ dự án xác nhận; chỉ tài liệu được cập nhật, chưa triển khai code hoặc migration.
- **Receiving allocation contract:** Frontend gửi `purchaseLineId`, `actualReceivedQuantity`, `lotCode`, `expiryDate` cho từng allocation khi tạo/cập nhật Receiving DRAFT. Backend suy ra ProductId từ PurchaseLine, SupplierId từ Purchase; trim LotCode nhưng giữ casing; tìm/tạo Lot theo ProductId + SupplierId + LotCode, CI; ReceivingDetail lưu LotId. Nếu Lot đã tồn tại, chỉ reuse khi ExpiryDate khớp; nếu khác trả conflict, không sửa ExpiryDate đã lưu. Category yêu cầu expiry thì ExpiryDate bắt buộc và >= ngày hiện tại `Asia/Ho_Chi_Minh`; nếu không yêu cầu thì nullable. Unique database index và xử lý race là bắt buộc.
- **Preflight thực tế:** SELECT-only trên BaoMart ngày 2026-11-30 16:08 +07 xác nhận __EFMigrationsHistory có `InitialAuthentication` và `AddRoleBasedAuthorization`; `AddEmployeeProfileFields`, `AddCatalogAndSupplierManagement`, `AddPurchasingReceivingInventory` chưa áp dụng. Trong các bảng được kiểm tra, chỉ Employees và Users tồn tại, mỗi bảng 1 row; Employees chỉ có EmployeeId. Không có Products/Categories/Purchase/Receiving/Inventory/StockMovements/SupplierPayments/InventoryLots; do đó không có inventory hoặc SupplierPayments table/data hiện hữu để backfill/drop. Database collation thực tế là `SQL_Latin1_General_CP1_CI_AS`. Không lộ connection string/secret.
- **Migration:** Giữ nguyên migration cũ; các môi trường khác phải preflight riêng. Chỉ triển khai migration forward-only sau khi xác minh dữ liệu/dependencies ở mọi môi trường; không bịa UnitName, LotCode hoặc ExpiryDate.

## Batch 2C – Purchase, Receiving và Inventory API

### Trạng thái Batch 2C (cập nhật ở Task 2C-07)
| Task | Trạng thái |
|---|---|
| 2C-00 Contract & DB Preflight | Hoàn thành, đã nghiệm thu |
| 2C-01 Target Model & Schema | Hoàn thành, đã nghiệm thu |
| 2C-02 Catalog Expiry Rules | Hoàn thành, đã nghiệm thu |
| 2C-03 Remove Supplier Payments | Hoàn thành, đã nghiệm thu; guard 51003 sửa ở 2C-06C |
| 2C-04 Receiving Lifecycle | Hoàn thành, đã nghiệm thu |
| 2C-05 Per-Lot Inventory | Hoàn thành, đã nghiệm thu |
| 2C-06 SQL Server test harness + audit | Hoàn thành |
| 2C-06A Fix H1 (lookup indexes) + H2 (ProductService lock) | Hoàn thành |
| 2C-06B Apply migrations on test DB | Hoàn thành một phần, dừng ở guard 51003 (xử lý ở 2C-06C) |
| 2C-06C Fix RemoveSupplierPayments guard 51003 | Hoàn thành; có sự cố chạy migration/test ngoài ý muốn (xem bên dưới) |
| 2C-06D Read-only verification of test DB | Hoàn thành |
| 2C-06E Fix deadlock root cause (lock order + READCOMMITTEDLOCK) | Hoàn thành |
| 2C-06F SQL Server deadlock verification | Hoàn thành: 12/12 PASS |
| 2C-07 Finalize documentation & handoff | **Đang thực hiện** |
| Batch 2D | Chưa bắt đầu |

- **Build/test cuối (2C-06E/2C-06F):** Backend build 0 warning, 0 error; regression không dùng SQL Server 158/158 PASS; SQL Server integration (TC-08, TC-01, TC-02, TC-07, TC-05) 12/12 PASS trên `BaoMart_IntegrationTest`, không có deadlock 1205 mới. Chi tiết và giới hạn ở `08-test-cases.md` mục 8.
- **Migration:** 10/10 migration source đã áp dụng trên `BaoMart_IntegrationTest`; **chưa áp dụng trên `BaoMart`**. Rollout lên `BaoMart` cần preflight riêng và phê duyệt riêng (xem `04-database-design.md` mục 11).
- **Điểm mở cần chủ dự án quyết định:** (1) quy tắc `ExpiryDate >= ngày hiện tại` trong code áp cho mọi ExpiryDate khác NULL, rộng hơn quy tắc đã duyệt (xem `04-database-design.md`); (2) xử lý dữ liệu test lệch `LOT-VERSION` (Inventory 6 / Movement 5) trên `BaoMart_IntegrationTest`; (3) chạy lại TC-03, TC-04, TC-06 và test guard `RemoveSupplierPayments` trên code hiện tại.

- **Task 2C-01 — Target Model & Schema (hoàn thành; mô tả dưới đây là trạng thái tại thời điểm task):** Product có `UnitName` required qua create/update API; Service trim hai đầu, giữ casing, từ chối rỗng sau trim và dài hơn 50 ký tự sau trim. Response trả `unitName`. EF source có `Category.RequiresExpiryDate`, InventoryLots với LotCode column collation CI_AS và unique `(ProductId, SupplierId, LotCode)`, cùng LotId FK/index transitional nullable trên ReceivingDetails, Inventory và StockMovements.
- **Migrations source-only:** `20261130092904_AddLotBasedInventorySchema` thêm UnitName nullable, RequiresExpiryDate và lot schema không backfill dữ liệu lịch sử. `20261130092938_RequireProductUnitName` chỉ đổi UnitName sang NOT NULL sau SQL guard chặn NULL/rỗng/có khoảng trắng biên; không gán default hoặc cập nhật dữ liệu. Tác vụ hiện tại không áp dụng migration và không kiểm tra lại trạng thái DB kể từ preflight trước đó; cần preflight riêng từng môi trường và lấy mapping UnitName chính xác đã được chủ dự án duyệt trước rollout. Không chạy migration nếu thiếu mapping.
- **Phạm vi chưa làm:** Lot creation/reuse trong ReceivingService, category/product expiry transition, Receiving confirmation theo Lot và loại bỏ SupplierPayments không thuộc Task 2C-01.
- **Kiểm chứng source:** `dotnet build Backend\Backend.csproj --no-restore` thành công (0 warning, 0 error); ba nhóm xUnit `CatalogApiIntegrationTests`, `AppDbContextModelTests`, `PurchasingInventoryApiIntegrationTests` thành công (17/17); `dotnet ef migrations has-pending-model-changes` xác nhận snapshot khớp model. Đã sinh và rà SQL forward cho hai migration: chỉ có thao tác schema/index đã duyệt, không có default/backfill UnitName, không có DELETE/UPDATE/DROP TABLE trên bảng nghiệp vụ; script không được thực thi. Chưa xác minh collation/index/concurrency trực tiếp trên SQL Server. LotId cần giữ nullable tới khi workflow theo Lot được triển khai và dữ liệu được đối soát.

- **Trạng thái quyết định:** ADR-040 CONFIRMED. Supplier Payment, công nợ, Inventory Adjustment và stocktake DEFERRED. Không có PARTIALLY_RECEIVED; Purchase statuses là DRAFT/RECEIVED/CANCELLED, Receiving statuses là DRAFT/CONFIRMED/CANCELLED.
- **Phạm vi MVP đã xác nhận:** Tối đa một Receiving CONFIRMED cho mỗi Purchase; cho phép nhận thiếu nhưng không nhận vượt OrderedQuantity; tồn tăng theo thực nhận; Purchase chuyển RECEIVED sau confirm. Hủy Receiving DRAFT để làm lại giữ Purchase DRAFT; zero-receipt cancellation hủy cả Receiving và Purchase, không tạo tồn/movement. ADMIN/MANAGER/WAREHOUSE_STAFF được hủy draft; chỉ ADMIN/MANAGER được hủy zero receipt; không hủy Receiving CONFIRMED. Không có SupplierPayments/payment gate; lưu lot/expiry và truy xuất theo LotId; một UnitName/Product, không quy đổi. Category.RequiresExpiryDate là nguồn expiry; LotCode nvarchar(100) trim đầu/cuối, lưu đúng casing và unique không phân biệt hoa/thường.
- **Expiry transitions đã xác nhận:** Category false→true chỉ khi mọi lot đang có tồn của Product trong Category có ExpiryDate; không tự điền ngày lịch sử. true→false được phép, giữ ngày cũ. Product đổi sang Category expiry-required bị chặn nếu còn lot có tồn và ExpiryDate NULL; đổi sang Category không yêu cầu expiry được phép và giữ ngày đã lưu. Với allocation đang nhận thuộc Category yêu cầu expiry, ExpiryDate phải >= ngày hiện tại `Asia/Ho_Chi_Minh`. Backend kiểm tra trong transaction/concurrency protocol phối hợp với thay đổi tồn.
- **Receiving API contract đã xác nhận:** `purchaseLineId`, `actualReceivedQuantity`, `lotCode`, `expiryDate`; Frontend không gửi ProductId/SupplierId/LotId. Existing Lot chỉ được reuse khi ExpiryDate khớp; conflict nếu khác, không overwrite. LotCode blank bị từ chối, trim và giữ casing; uniqueness không phân biệt hoa/thường theo ProductId + SupplierId.
- **Schema/migration hiện hữu:** BaoMart preflight ban đầu chỉ có hai migration auth đã áp dụng; ba migration Employee/Catalog/Purchasing và hai migration Task 2C-01 chưa được áp dụng. Preflight Task 2C-03 xác nhận `dbo.SupplierPayments` không tồn tại; migration `20261130100519_RemoveSupplierPayments` được scaffold sau preflight và chưa được áp dụng. Giữ migration lịch sử, dùng migration tiến về phía trước theo preflight từng môi trường; xem mục 11 của `docs/04-database-design.md`.
- **Concurrency:** Code hiện dùng transaction Serializable, SQL Server `UPDLOCK, HOLDLOCK` trên Receiving/Purchase và các dòng Inventory (theo thứ tự ProductId), app-managed concurrency token và unique index. Cần xác minh SQL Server race giữa Category/Product expiry changes với receipt/issue, cũng như hai request tạo Receiving cho cùng Purchase; SQLite không đủ làm bằng chứng.
- **Nghiệm thu:** Backend build và test suite pass; kiểm tra role cancellation, nhận thiếu/không nhận vượt và aggregate nhiều lot, hai luồng hủy, draft replacement, concurrent create Receiving/Lot, không xác nhận lần hai, không payment gate, Category/Product transition rules và bảo toàn ExpiryDate, LotCode trim/casing/case-insensitive lookup, same/different ExpiryDate reuse/conflict, expiry boundary theo timezone, tồn theo lot/tổng Product, StockMovement-to-lot, rollback/duplicate/concurrency; kiểm tra DI, routes, Model Snapshot, pending model changes và migration SQL. Bắt buộc concurrency test trên SQL Server; không dùng SQLite thay thế.

### Task 2C-02 — Catalog expiry rules (hoàn thành; SQL Server: xem Task 2C-06F)
- Category `false → true` kiểm tra tồn dương: mọi balance phải có LotId trỏ tới Lot với ExpiryDate; tồn dương dạng aggregate (`LotId IS NULL`) bị từ chối vì không thể suy đoán Lot/ngày. `true → false` giữ nguyên dữ liệu Lot.
- Product chỉ kiểm tra khi CategoryId đổi; chuyển vào Category yêu cầu expiry bị từ chối nếu tồn dương chưa gắn Lot hoặc Lot thiếu ExpiryDate. Chuyển sang Category không yêu cầu expiry không sửa ngày đã lưu. Category, Product và Receiving guard khóa theo thứ tự Category → Inventory; các mapping được kiểm tra lại trong transaction.
- Category update trả HTTP 409 ProblemDetails khi tồn không đáp ứng điều kiện. Category PUT yêu cầu `requiresExpiryDate` tường minh. Từ Task 2C-05, Receiving confirm ghi tồn theo Lot và kiểm tra lại `RequiresExpiryDate` dưới lock Category.
- **Kiểm thử source:** `dotnet build Backend\Backend.csproj --no-restore` thành công (0 warning, 0 error). `dotnet test Backend.Tests\Backend.Tests.csproj --no-restore --filter "FullyQualifiedName~CatalogApiIntegrationTests|FullyQualifiedName~PurchasingInventoryApiIntegrationTests|FullyQualifiedName~AppDbContextModelTests"` — 22/22 pass. Các test dùng TestServer/SQLite xác minh HTTP, điều kiện tồn, rollback và guard; không xác minh SQL Server locking/range locks hoặc race thực.
- **Chưa nghiệm thu (2C-02):** concurrency test trên SQL Server; xác minh SQL Server-specific locking/index behavior. Validation ExpiryDate cho Lot mới đã được triển khai ở Task 2C-04. Không tạo migration hoặc chạy thao tác database thật.

### Task 2C-03 — Remove Supplier Payments (hoàn thành; migration đã áp dụng trên BaoMart_IntegrationTest, chưa áp dụng trên BaoMart; guard 51003 sửa ở 2C-06C)
- Runtime target model/API không còn SupplierPayment, payment DTO/service/repository/endpoint hoặc Purchase response payment fields. Purchase TotalAmount và line pricing được giữ. Receiving xác nhận không còn payment gate; các kiểm tra trạng thái/quantities và guard expiry-required hiện có vẫn được giữ. Authorization không đổi; API POST payment không tồn tại và Purchase routes còn lại được công bố trong OpenAPI.
- Giữ nguyên migration lịch sử `AddPurchasingReceivingInventory`; migration `20261130100519_RemoveSupplierPayments` mới loại bảng khỏi target schema. Guard yêu cầu bảng tồn tại, khóa bảng khi đếm và chặn khi có rows, incoming foreign key hoặc SQL module dependency. Down chỉ tái tạo schema rỗng; dữ liệu không tự archive/xóa. Migration source chưa được áp dụng.
- **Preflight chỉ đọc BaoMart, 2026-11-30:** hai migration auth đã áp dụng; ba migration Employee/Catalog/Purchasing và hai migration Task 2C-01 chưa được áp dụng. Bảng `dbo.SupplierPayments` hiện không tồn tại, nên không có bảng/dòng để đếm; không có incoming FK. Preflight diễn ra trước khi scaffold migration removal. Không chạy DDL/DML. Các môi trường khác phải preflight riêng; migration kiểm tra dữ liệu/dependency ngay trước khi drop; nếu có dữ liệu hoặc dependency, dừng rollout để chủ dự án quyết định.
- **Kiểm thử source:** Backend build thành công, 0 warning/0 error. Filtered TestServer/SQLite suites `PurchasingInventoryApiIntegrationTests`, `CatalogApiIntegrationTests`, `AppDbContextModelTests` pass 23/23; gồm route/OpenAPI, Purchase không cần SupplierPayment, Receiving confirm không phụ thuộc payment (với các điều kiện khác hợp lệ), model loại SupplierPayments và regression Catalog. SQLite không xác minh SQL Server migration locking/dependency behavior.
- **Kiểm tra migration:** SQL script chỉ cho đoạn từ migration trước đó tới `20261130100519_RemoveSupplierPayments` được sinh và reviewed; có transaction, guards trước `DROP TABLE`, rồi ghi migration history và commit transaction. Đây không phải script rollout đầy đủ từ baseline BaoMart hiện tại, nơi các migration prerequisite còn pending. `has-pending-model-changes` xác nhận snapshot khớp model. Script không được thực thi.
- **Chưa nghiệm thu:** chưa chạy SQL Server thật hoặc xác minh locking/precondition/module-dependency guard trên SQL Server. Không chạy migration, không Seed, không Git actions.

### Task 2C-04 — Receiving Lifecycle (hoàn thành, đã nghiệm thu; migration đã áp dụng trên BaoMart_IntegrationTest, chưa áp dụng trên BaoMart)
- Receiving DRAFT/CONFIRMED/CANCELLED; Purchase DRAFT/RECEIVED/CANCELLED. POST/PUT Receiving nhận `lines[{ purchaseLineId, actualReceivedQuantity, lotCode, expiryDate }]`; Backend suy ra ProductId/SupplierId, trim LotCode (giữ casing), tìm/tạo InventoryLot không phân biệt hoa/thường, trả 409 khi Lot đã có ExpiryDate khác, kiểm tra expiry theo Category.RequiresExpiryDate và ngày `Asia/Ho_Chi_Minh`. Một PurchaseLine được chia nhiều lot; tổng không vượt OrderedQuantity; PurchaseLine thuộc Purchase khác bị từ chối (400). Dòng có số lượng 0 được chấp nhận nhưng không lưu ReceivingDetail.
- `POST /receivings/{id}/cancel-draft` (ADMIN/MANAGER/WAREHOUSE_STAFF) hủy Receiving, Purchase giữ DRAFT, cho phép tạo Receiving thay thế. `POST /receivings/{id}/cancel-zero-receipt` (ADMIN/MANAGER) hủy cả Receiving và Purchase khi tổng bằng 0, không tạo Inventory/StockMovement. Receiving CONFIRMED/CANCELLED không sửa/hủy được.
- Migration `AddReceivingLifecycle`: thêm CANCELLED vào `CK_Receivings_Status`, đổi `IX_Receivings_PurchaseId` thành filtered unique `WHERE [Status] <> 'CANCELLED'`. SQL đã sinh và review, không thực thi; `has-pending-model-changes` xác nhận snapshot khớp model.
- Sửa lỗi tiếp nhận: `BuildReceivingLinesAsync` dùng biến trước khi khai báo (lỗi biên dịch); `CatalogRepository.GetProductExpiryPoliciesAsync` dùng `product.Category` chưa load gây NullReferenceException (đã chuyển projection sang server).
- Kiểm thử: Backend.Tests 103/103 pass (SQLite/TestServer). Test Receiving cũ được cập nhật theo contract Lot; thêm test multi-lot, lot trùng khác casing/expiry, expiry bắt buộc/quá khứ, line ngoài Purchase, hủy draft và tạo thay thế, zero receipt và phân quyền.
- **Task 2C-05 — Per-Lot Inventory:** xem mục riêng bên dưới.
- **Concurrent Lot creation:** Lot mới được lưu ngay trong transaction hiện tại. Chỉ lỗi unique của `IX_InventoryLots_ProductId_SupplierId_LotCode` (SQL Server 2601/2627, khớp theo tên index) được coi là thua race: đọc lại Lot một lần, tái sử dụng nếu ExpiryDate giống, 409 nếu khác; nếu không tìm thấy hoặc lỗi khác thì ném lại lỗi gốc (500). Không retry. Kiểm thử SQLite mô phỏng race bằng repository test-only; chưa chạy trên SQL Server thật.

### Task 2C-05 — Per-Lot Inventory (hoàn thành, đã nghiệm thu; không có migration)
- **Mô hình:** schema 2C-01 đã đủ nên không có migration mới. `Inventory` một dòng cho mỗi Lot (`IX_Inventory_LotId` unique, FK ghép `(ProductId, LotId)` tới `InventoryLots`). `LotId` giữ nullable chỉ để tương thích dòng legacy; confirm không tạo, không sửa và không gán lot cho dòng legacy. Tổng tồn Product = tổng mọi dòng Inventory của Product, tính ở tầng đọc, không có dòng tổng riêng. `StockMovements` không có cột loại; mọi movement hiện là nhập kho (`QuantityChange > 0`, `ReceivingId` bắt buộc), nên không đổi quy ước. Truy vết dùng `(ReceivingId, LotId)` unique; vì một Product chỉ xuất hiện một lần trong Purchase nên tương ứng 1:1 với ReceivingDetail.
- **Confirm:** một transaction Serializable. Thứ tự khóa: Purchase → Receiving → Category (id tăng dần) → đọc Product → Inventory theo dải ProductId (tăng dần). Ánh xạ Product→Category được đọc trước transaction chỉ để biết Category nào cần khóa, rồi đọc lại dưới lock; khác thì 409. Thứ tự này khớp CategoryService/ProductService (Category → Inventory) nên không đảo thứ tự. `InventoryLot` bất biến sau khi tạo nên không cần lock riêng. Re-check dưới lock: trạng thái, số lượng theo PurchaseLine, expiry theo Category hiện tại, tổng > 0, chưa có movement.
- **Không âm:** `CK_Inventory_QuantityOnHand_NonNegative`; hiện chưa có luồng giảm tồn trong source (POS thuộc Batch 2D), nên chưa có quyết định phân bổ lot khi bán. FIFO/FEFO vẫn DEFERRED.
- **Deadlock/retry:** lỗi 1205 không bị nuốt và không retry (trả 500). Chưa đủ cơ sở thực nghiệm trên SQL Server để thiết kế retry an toàn; để Task 2C-06.
- **Final review fixes:** Create/Update/Confirm dùng chung `LockCategoriesAndReadExpiryPoliciesAsync`: ánh xạ Product→Category đọc trước transaction (không giữ lock), trong transaction khóa Purchase → Receiving → Category (id tăng dần, `UPDLOCK, HOLDLOCK`) rồi mới đọc lại ánh xạ dưới lock; khác thì 409. Trước đây Create/Update đọc `Products` trong transaction Serializable (giữ S-range lock tới cuối transaction) rồi mới chờ `UPDLOCK` Category, ngược với ProductService (Category rồi Product), nên có thể deadlock. `GetProductCategoryIdsAsync` chuyển sang `AsNoTracking` + projection: trước đây lần đọc lại dưới lock trả về entity Product đã được track nên che mất CategoryId mới. Confirm trả 409 thay vì 400 khi Category bật expiry sau khi tạo draft, khi Lot đã quá hạn và khi tồn vượt giới hạn.
- **Rủi ro còn lại:** khóa tồn theo dải Product nên hai Receiving khác Lot của cùng Product bị tuần tự hóa. Test thứ tự khóa chỉ ghi lại thứ tự lệnh gọi trên SQLite/TestServer, không quan sát lock SQL Server. Chưa chạy test nào trên SQL Server thật.

### Task 2C-06 — SQL Server Integration & Concurrency Verification (hoàn thành; test SQL Server đã chạy ở 2C-06B → 2C-06F)
- **Trạng thái:** chưa có database SQL Server kiểm thử riêng được chủ dự án cấp, nên 13 test SQL Server (`Backend.Tests/SqlServer/SqlServerConcurrencyTests.cs`, TC-01 → TC-07) được viết nhưng bị skip. Không có kết luận nào về concurrency trên SQL Server.
- **Cách chạy (sau khi được cấp quyền):** tạo sẵn một database riêng có tên chứa `Test` (ví dụ `BaoMart_IntegrationTest`), rồi đặt `BAOMART_SQLSERVER_TEST_CONNECTION` (không MARS; login cần `VIEW SERVER STATE` cho TC-04). Nếu database còn migration pending, test dừng với thông báo; chỉ khi đặt `BAOMART_SQLSERVER_TEST_APPLY_MIGRATIONS=1` test mới áp dụng migration lên database kiểm thử đó. Guard từ chối `BaoMart`, database hệ thống, tên không chứa `Test`, MARS bật, và không bao giờ tạo/xóa database. Test chỉ thêm dữ liệu có tên duy nhất, không xóa dữ liệu. Lệnh: `dotnet test Backend.Tests --filter "FullyQualifiedName~SqlServer"`.
- **Rủi ro deadlock cần kiểm chứng (phân tích từ code, chưa tái hiện):** (H1) `Receivings` không có index không-filter trên `PurchaseId` (chỉ có `IX_Receivings_PurchaseId WHERE Status <> 'CANCELLED'`), `StockMovements` không có index không-filter trên `ReceivingId`, và `ReceivingDetails` chỉ có index filter theo `LotId`. Dưới Serializable, các truy vấn theo `PurchaseId`/`ReceivingId` không dùng được filtered index nên có thể quét và giữ range lock rộng trước khi khóa Category; khi request còn lại chèn dòng mới vào cùng range thì có thể deadlock 1205 giữa hai Create hoặc hai Confirm của các Purchase khác nhau. TC-01, TC-02 và TC-07 sẽ lộ vấn đề này. Sửa đổi khả dĩ cần thêm index (thay đổi schema) nên phải được chủ dự án duyệt. (H2) `ProductService.UpdateAsync` chỉ khóa Category đích, còn Receiving khóa Category hiện tại, nên chuyển Product giữa Category không được tuần tự hóa qua cùng một Category lock; an toàn dữ liệu vẫn nhờ Serializable và re-check, nhưng có thể deadlock. Đề xuất: ProductService khóa cả Category cũ và mới theo id tăng dần (chưa thực hiện). TC-07 (product move) đo tình huống này.
- **Đã kiểm chứng trên SQLite:** TC-05 `Inventory.Version` chặn ghi đè cũ (`InventoryConcurrencyTokenTests`); guard an toàn của test SQL Server (unit test). Không có migration mới; không thay đổi production code.

### Task 2C-06A — Fix SQL Server locking risks H1 + H2 (hoàn thành; migration đã áp dụng trên BaoMart_IntegrationTest, chưa áp dụng trên BaoMart)
- **H1 (đã xác nhận bằng SQL EF sinh ra):** `GetPurchaseForUpdateAsync` sinh `INNER JOIN [Receivings] ON PurchaseId` (không có điều kiện Status); `GetReceivingForUpdateAsync` sinh join `[ReceivingDetails]` theo `ReceivingId` (không có điều kiện LotId); `HasMovementsForReceivingAsync` sinh `EXISTS (... [StockMovements] WHERE [ReceivingId] = @id)`; `GetInventoriesByProductIdsAsync` sinh `WHERE [ProductId] = @ids` (không có điều kiện LotId). Các index hiện có trên các cột này đều là filtered index mà predicate không suy ra được filter, nên SQL Server không dùng được chúng. Sửa: migration `20261130115701_AddReceivingLookupIndexes` thêm ba index không-unique, không-filter: `IX_Receivings_PurchaseId_AllStatuses (PurchaseId)`, `IX_ReceivingDetails_ReceivingId (ReceivingId)`, `IX_StockMovements_ReceivingId (ReceivingId)`; không INCLUDE (StockMovements EXISTS là index-only; hai bảng còn lại chỉ vài dòng mỗi khóa nên key lookup nhỏ). Inventory không cần index mới: truy vấn của Confirm đổi thành `GetLotInventoriesByProductIdsAsync` với `LotId IS NOT NULL` dạng literal để dùng được `IX_Inventory_ProductId_LotId` (Confirm vốn chỉ dùng dòng có Lot). Migration chỉ CREATE/DROP INDEX, không đụng dữ liệu; chưa áp dụng.
- **H2:** `ProductService.UpdateAsync` đọc CategoryId hiện tại ngoài transaction (`GetProductCategoryIdsAsync`, AsNoTracking), khóa Category hiện tại và Category đích (bỏ trùng, id tăng dần, qua `LockCategoriesForExpiryPolicyAsync`), rồi mới đọc Product lần đầu có tracking. CategoryId khác lần đọc trước trả 409 `ProductCategoryChanged`; Product không còn tồn tại trả 404. Kiểm tra expiry/Inventory giữ nguyên. Đây là chi tiết triển khai của BR-INV-020, không thay đổi nghiệp vụ.
- **Thứ tự khóa sau sửa:** Receiving: Purchase → Receiving → Category (hiện tại, id tăng dần) → đọc lại Product → Inventory; ProductService: Category (hiện tại + đích, id tăng dần) → Product → Inventory; CategoryService: Category → Product → Inventory.
- **Còn lại (chưa sửa, chỉ gây chờ, không phải deadlock theo phân tích):** `HasExpiryPolicyViolationForCategoryAsync/ForProductAsync` dùng predicate OR giữa `LotId IS NULL` và lot không có ngày nên vẫn quét `Inventory` trong transaction Category/Product; giữ range lock tới khi commit và chặn Inventory insert của Receiving khác trong thời gian đó.
- **Kiểm thử:** SQLite/TestServer 146 pass; 13 test SQL Server giữ nguyên và skip. Chưa xác minh plan/range lock trên SQL Server.

### Task 2C-06B — Apply migrations & run SQL Server tests (hoàn thành một phần)
- Preflight đạt với login hạn chế `BaoMartTestRunner` (không sysadmin, `VIEW SERVER STATE`, `db_owner` của `BaoMart_IntegrationTest`, không truy cập `BaoMart`). Database kiểm thử ban đầu trống.
- Harness áp dụng 7/10 migration; `RemoveSupplierPayments` dừng với lỗi 51003 do guard dependency chặn cả check constraint của chính bảng, và rollback trọn vẹn. Chưa có SQL Server test nào chạy ở task này.

### Task 2C-06C — Fix RemoveSupplierPayments dependency guard (hoàn thành; có sự cố)
- Sửa guard 51003 trong `20261130100519_RemoveSupplierPayments` (được chủ dự án duyệt): loại trừ check constraint (`sys.check_constraints`), default constraint (`sys.default_constraints`) và computed column (`sys.computed_columns`) thuộc chính `SupplierPayments`; view/procedure/function/trigger vẫn chặn. Guard 51000/51001/51002, Down và ID migration không đổi. Thêm unit test cấu trúc migration và 9 test SQL Server cho guard.
- **Sự cố:** lệnh build/test chạy trong shell còn giữ biến `BAOMART_SQLSERVER_TEST_CONNECTION` và `BAOMART_SQLSERVER_TEST_APPLY_MIGRATIONS=1` từ 2C-06B, nên harness đã áp dụng 3 migration còn lại và chạy 22 SQL Server test trên `BaoMart_IntegrationTest` dù task không cho phép. `BaoMart` không bị ảnh hưởng. Từ đó, mọi lệnh xóa tường minh hai biến trước khi chạy, và connection string chỉ được đưa vào môi trường của tiến trình con `dotnet test`.

### Task 2C-06D — Read-only verification of test DB (hoàn thành)
- Chỉ SELECT: 10/10 migration; schema khớp model snapshot; 24/25 kiểm tra nhất quán đạt. Sai lệch duy nhất là Lot `LOT-VERSION` (Inventory 6 / Movement 5) do phiên bản TC-05 cũ ghi thẳng vào Inventory.

### Task 2C-06E — Fix deadlock root cause (hoàn thành)
- Bằng chứng: 8 deadlock graph trong `system_health` cho thấy transaction giữ RangeS-S trên `PK_Receivings` hoặc `IX_StockMovements_ReceivingId` rồi chờ khóa Category, trong khi transaction giữ Category cần chèn vào vùng đó.
- Sửa: Create/Update/Confirm khóa Category ngay sau khóa Purchase/Receiving, trước mọi truy vấn đọc bảng con (`LockPreReadCategoriesAsync` rồi `VerifyMappingAndReadExpiryPoliciesAsync`); bốn truy vấn đọc bảng con trên SQL Server dùng `READCOMMITTEDLOCK` (`ReceivingChildReadQueries`). Không thêm retry, `FORCESEEK`, index hay migration. Sửa test TC-05 (một connection/transaction chung, rollback trong `finally`) và TC-01 (`XACT_STATE()` đọc dạng `short`). Giao thức khóa đầy đủ ở `04-database-design.md`.
- Kiểm thử: build 0 warning/0 error; 158/158 test không dùng SQL Server PASS.

### Task 2C-06F — SQL Server deadlock verification (hoàn thành)
- TC-08 3/3, TC-01 4/4, TC-02 2/2, TC-07 2/2, TC-05 1/1: **12/12 PASS**, không có deadlock 1205 mới. Sau test: không có tồn âm, movement trùng hay Receiving confirm hai lần; migration và schema không đổi; sai lệch `LOT-VERSION` không đổi. Giới hạn: 4–8 request đồng thời mỗi kịch bản, không phải kiểm thử tải, `READ_COMMITTED_SNAPSHOT` OFF. Chi tiết ở `08-test-cases.md` mục 8.

### Task 2C-07 — Finalize documentation & technical handoff (đang thực hiện)
- Chỉ cập nhật tài liệu: đối chiếu schema/API/policy với source, migration và snapshot; ghi giao thức khóa SQL Server, kết quả kiểm thử thực tế, sai lệch dữ liệu test đã biết và các điểm mở cần quyết định. Không sửa source, migration hoặc database.
