# Hướng dẫn vận hành Seed tài khoản ADMIN

Tài liệu này hướng dẫn operator chạy công cụ cấp tài khoản một cách chủ động. Không chạy Seed tự động khi Backend khởi động. Chỉ thực hiện sau khi migration Role được phê duyệt và đã được áp dụng bởi quy trình database riêng.

## Điều kiện trước khi chạy

1. Xác nhận change/migration `AddRoleBasedAuthorization` đã được phê duyệt và có trong migration history của đúng database đích. Seed không áp dụng migration.
2. Cấu hình `ConnectionStrings:DefaultConnection` cho project `Backend.Seed`:
   - Development đọc User Secrets của chính project `Backend.Seed` (UserSecretsId riêng; không mặc định dùng User Secrets của `Backend`).
   - Staging/Production đọc cấu hình môi trường an toàn, ví dụ `ConnectionStrings__DefaultConnection`.
   - Không đưa connection string, username/password database hoặc Signing Key vào source, Git, lệnh có secret literal, log hay báo cáo.
3. Có sẵn Role `ADMIN` trong database, với `IsActive = true` và `IsSystemRole = true`. Seed chỉ tra cứu bằng `RoleCode = ADMIN`; không tạo hoặc sửa Role.
4. Bảo đảm quyền truy cập tới SQL Server/database đích và xác nhận quy trình sao lưu/vận hành phù hợp.

## Chạy thủ công

Mở terminal tương tác tại workspace, đặt đúng một environment đã cấu hình (`Development`, `Staging` hoặc `Production`) rồi chạy:

```powershell
$env:DOTNET_ENVIRONMENT = 'Development'
dotnet run --project .\Backend.Seed\Backend.Seed.csproj
```

Nếu `ASPNETCORE_ENVIRONMENT` cũng được đặt, giá trị phải khớp với `DOTNET_ENVIRONMENT`. Thay `Development` bằng môi trường thực tế sau khi đã cấu hình secrets tương ứng. Chạy trực tiếp trong terminal; không redirect stdin/stdout, vì password reader yêu cầu interactive console và nhập password không echo ký tự.

Trước khi nhập dữ liệu, command hiển thị Environment, SQL Server và Database. Đối chiếu cả ba với phiếu vận hành. Chỉ tiếp tục bằng chuỗi xác nhận chính xác được command yêu cầu:

- Development/Staging: `CREATE:<database-name>`
- Production: `CREATE PRODUCTION:<database-name>`

Chọn dùng Employee hiện có hoặc tạo Employee mới theo hướng dẫn tương tác. Nhập và xác nhận password tại prompt hidden; không truyền password qua command-line arguments. Tuân thủ ADR-019: 15–128 ký tự, chỉ ASCII chữ/số/ký tự đặc biệt, không whitespace và không tự chuẩn hóa password.

## Bảo đảm và kết quả

- Backend.Seed là console command độc lập, không được gọi khi Backend khởi động.
- Environment/database phải được xác định và operator xác nhận tường minh trước khi tạo tài khoản.
- Repository tra cứu ADMIN và validate `RoleCode`, `IsActive`, `IsSystemRole` trong cùng transaction `Serializable` với kiểm tra trùng và thao tác insert.
- Email được trim/lowercase invariant; password được hash bằng `PasswordHasher<User>`. Không ghi password hoặc PasswordHash ra log/output.
- Email đã tồn tại, Employee không hợp lệ/đã liên kết, schema chưa sẵn sàng hoặc ADMIN thiếu/inactive/không phải System Role đều làm Seed từ chối, không tự sửa dữ liệu hiện có và không tạo Role.
- Nếu chọn tạo Employee mới, Employee và User được insert cùng transaction. Lỗi sẽ rollback; không để Employee mồ côi.
- Thành công trả EmployeeId/UserId. Lỗi vận hành chỉ hiển thị thông báo chung; kiểm tra database trước khi thử lại sau lỗi không xác định.

## Trạng thái hiện tại của BaoMart

Tại lần preflight chỉ đọc ngày 2026-11-30, BaoMart đang online, chỉ có migration `20261130050124_InitialAuthentication`, và hiện không có Users/Employees. Migration `20261130053147_AddRoleBasedAuthorization` chưa được áp dụng; do đó chưa chạy Seed trên BaoMart. Chỉ chạy sau khi có phê duyệt và trạng thái migration đã được xác nhận lại ngay trước thao tác.
