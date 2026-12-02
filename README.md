# BaoMart – POS và quản lý cửa hàng

BaoMart là hệ thống bán hàng (POS) và quản lý một cửa hàng, một kho. Repository gồm bộ tài liệu nghiệp vụ/thiết kế và mã nguồn MVP (Backend, Seed, Frontend, kiểm thử).

Bộ tài liệu trong `docs/` là cơ sở thống nhất để phân tích, thiết kế, phát triển và kiểm thử. Khi có thay đổi nghiệp vụ, cập nhật tài liệu trước hoặc cùng lúc với code.

## Công nghệ

| Thành phần | Công nghệ |
|---|---|
| Frontend | React 18, TypeScript, Vite, Tailwind CSS 4, React Router, Axios; kiểm thử Vitest + Testing Library; lint oxlint |
| Backend | ASP.NET Core Web API (.NET 10), JWT Bearer, kiến trúc Controller → Service → Repository |
| ORM | Entity Framework Core 10 (SQL Server provider) |
| Database | SQL Server 2022 |
| Kiểm thử Backend | xUnit, SQLite in-memory (offline) và bộ test SQL Server riêng |

> **Trạng thái Database:** SQL Server + Entity Framework Core đã được chủ dự án xác nhận.

## Phạm vi đã thống nhất

- Một cửa hàng, một kho hàng.
- Nhiều tài khoản nhân viên sử dụng hệ thống.
- Có quản lý sản phẩm, khách hàng, nhà cung cấp, nhập hàng một lần, tồn kho, POS, thanh toán tiền mặt/QR, hóa đơn, trả hàng/hoàn tiền, ca thu ngân, khuyến mãi và báo cáo.
- QR được thu ngân xác minh thủ công; hoàn tiền theo tỷ lệ và phương thức thanh toán gốc; trả hàng do lỗi cửa hàng trong 72 giờ phải có ảnh/bằng chứng.
- Không xây dựng quản lý nhiều cửa hàng hoặc nhiều kho.
- Không tạo bảng `Stores`, `Warehouses`, `POSTerminals` nếu không có yêu cầu mới được phê duyệt.

## Trạng thái triển khai (MVP)

| Nhóm chức năng | Backend API (`/api/v1`) | Frontend |
|---|---|---|
| Đăng nhập JWT, phân quyền theo Role (ADMIN, MANAGER, CASHIER, WAREHOUSE_STAFF) | `auth` (gồm `auth/me`), `health` | Trang đăng nhập; menu và route theo Role (trang 403) |
| Hồ sơ nhân viên (MANAGER) | `employees` | Trang Nhân viên (`/employees`) |
| Tài khoản đăng nhập (ADMIN) | `accounts`, `accounts/available-employees` | Trang Tài khoản (`/accounts`), chọn nhân viên từ danh sách khi tạo tài khoản |
| Danh mục, sản phẩm, nhà cung cấp | `categories`, `products`, `suppliers` | Có |
| Nhập hàng, nhận hàng theo lô (hạn sử dụng) | `purchases`, `receivings` | Có |
| Tồn kho theo lô, lịch sử nhập/xuất | `inventory` | Có |
| POS, checkout CASH / QR (xác nhận thủ công), xuất kho FEFO, chống bán vượt tồn | `pos`, `sales/checkout` | Có |
| Lịch sử bán hàng, chi tiết đơn, in hóa đơn | `sales` | Có |
| Khách hàng, trả hàng/hoàn tiền, ca thu ngân, khuyến mãi, báo cáo | Chưa triển khai | Chưa triển khai |

Database có **11 migration**, mới nhất là `20261201073833_AddSalesAndSaleStockMovements` (bảng `SalesOrders`, `SalesOrderLines`, `SalesOrderLineLots`, `Payments`; `StockMovements` có `MovementType` RECEIPT/SALE). `QuantityChange` luôn dương; chiều nhập/xuất do `MovementType` quyết định.

## Phân quyền tóm tắt

Chi tiết trong `docs/07-roles-permissions.md`.

| Role | Được làm |
|---|---|
| `ADMIN` | Chỉ quản lý tài khoản đăng nhập: tạo tài khoản, đổi email, đổi Role, khóa/mở khóa, reset mật khẩu người khác. Không có quyền nghiệp vụ và không xem trang Nhân viên. |
| `MANAGER` | Quản lý hồ sơ nhân viên (họ tên, số điện thoại, khóa/mở khóa hồ sơ) và toàn bộ nghiệp vụ cửa hàng. Không xem email, Role hay mật khẩu. |
| `CASHIER` | POS và lịch sử bán hàng của mình; xem sản phẩm. |
| `WAREHOUSE_STAFF` | Nhập hàng (nháp, ghi nhận số lượng thực nhận), xem tồn kho; không xác nhận nhập hàng. |

Quy trình thêm nhân viên mới:

1. MANAGER tạo hồ sơ trên trang Nhân viên (chỉ họ tên và số điện thoại).
2. ADMIN mở trang Tài khoản → "Tạo tài khoản", chọn nhân viên trong danh sách (chỉ gồm hồ sơ đang hoạt động và chưa có tài khoản, tối đa 100), nhập email, mật khẩu và Role.

Quy tắc:

- Một Employee có thể chưa có User; một User luôn gắn với đúng một Employee; mỗi Employee có tối đa một User.
- Trạng thái hồ sơ (`Employees.IsActive`) và trạng thái tài khoản (`Users.IsActive`) độc lập. Đăng nhập chỉ xét trạng thái tài khoản; nhân viên có hồ sơ bị khóa vẫn đăng nhập được nhưng không dùng được POS.
- Không được khóa hoặc hạ Role ADMIN cuối cùng đang hoạt động.

## Cấu trúc repository

| Thư mục | Nội dung |
|---|---|
| `Backend/` | ASP.NET Core Web API, `AppDbContext`, migrations (`Backend/Data/Migrations`) |
| `Backend.Seed/` | Công cụ console tạo tài khoản ADMIN đầu tiên (xem `docs/10-seed-admin-operations.md`) |
| `Backend.Tests/` | Kiểm thử Backend (offline và SQL Server) |
| `Frontend/` | Ứng dụng React (Vite) |
| `docs/` | Tài liệu nghiệp vụ, thiết kế, quyết định và script database |
| `diagrams/` | Sơ đồ luồng nghiệp vụ (draw.io) |

## Yêu cầu môi trường

- .NET SDK 10 và công cụ `dotnet-ef` 10.
- Node.js và npm (cho Frontend).
- SQL Server 2022. Môi trường phát triển hiện dùng Docker container `sql1`, cổng host `1432`.
- HTTPS dev certificate đã được tin cậy: `dotnet dev-certs https --check --trust`.

> **Lưu ý:** container `sql1` hiện không gắn volume. Xóa container sẽ mất toàn bộ database và login SQL. Luôn giữ bản sao backup ở ngoài container.

## Tài khoản SQL Server

| Login | Quyền | Mục đích |
|---|---|---|
| `BaoMartApp` | `db_datareader`, `db_datawriter`; DENY INSERT/UPDATE/DELETE trên `dbo.__EFMigrationsHistory` | Backend khi chạy (runtime). Không có quyền DDL. |
| `BaoMartMigrationRunner` | `db_datareader`, `db_datawriter`, `db_ddladmin` | Chạy migration và Backend.Seed. |
| `sa` | sysadmin | Chỉ cho tác vụ quản trị (backup, restore, tạo login). Không dùng cho Backend hoặc Seed. |

Script tạo login ứng dụng: `docs/database/baomart_app_login_setup.sql` (không chứa mật khẩu; mật khẩu truyền qua biến sqlcmd `BaoMartAppPassword` lúc chạy).

## Cấu hình và bí mật

Không đặt connection string, mật khẩu hoặc khóa JWT trong repository. `Backend/appsettings.json` để trống `DefaultConnection`.

Backend User Secrets (`dotnet user-secrets --project Backend\Backend.csproj`):

| Key | Ý nghĩa |
|---|---|
| `ConnectionStrings:AppConnection` | Kết nối bằng login `BaoMartApp`. Dùng khi chạy Backend. |
| `ConnectionStrings:DefaultConnection` | Giá trị cũ, hiện dùng `sa`. **Không để Backend dùng trực tiếp giá trị này.** |
| `Jwt:SigningKey` | Khóa ký JWT, Base64, tối thiểu 32 byte. |

Kết nối cho migration và Seed (login `BaoMartMigrationRunner`) nằm ngoài repository, tại `%USERPROFILE%\.baomart\baomart-migration.connection`.

Biến môi trường được đọc sau User Secrets, nên `ConnectionStrings__DefaultConnection` đặt cho riêng một tiến trình sẽ ghi đè giá trị trong User Secrets. Chỉ đặt biến này ở phạm vi tiến trình, không đặt ở phạm vi User hoặc Machine.

## Chạy Backend

Chạy trong một cửa sổ PowerShell riêng tại thư mục gốc repository. Connection string chỉ nằm trong bộ nhớ và biến môi trường của tiến trình, không in ra màn hình:

```powershell
dotnet build Backend\Backend.csproj
$secrets = (dotnet user-secrets list --json --project Backend\Backend.csproj |
    Where-Object { $_ -notmatch '^//(BEGIN|END)$' }) -join "`n" | ConvertFrom-Json
$env:ConnectionStrings__DefaultConnection = $secrets.'ConnectionStrings:AppConnection'
Remove-Variable secrets
try {
    dotnet run --project Backend\Backend.csproj --launch-profile https --no-build
} finally {
    Remove-Item Env:ConnectionStrings__DefaultConnection -ErrorAction SilentlyContinue
}
```

- HTTPS: `https://localhost:7033`, HTTP: `http://localhost:5204`.
- Kiểm tra: `GET https://localhost:7033/api/v1/health` trả `{"success":true,"status":"healthy"}` (endpoint này không truy cập database).
- CORS chỉ cho phép `http://localhost:5173`.
- Dừng Backend bằng Ctrl+C.

Không chạy Backend bằng `dotnet run` hoặc F5 mà không có bước ghi đè ở trên, vì khi đó Backend sẽ dùng `DefaultConnection` (`sa`).

## Chạy Frontend

```powershell
cd Frontend
npm ci
npm run dev
```

- Địa chỉ: `http://localhost:5173`.
- API base URL lấy từ `VITE_API_BASE_URL` (mẫu trong `Frontend/.env.example`), mặc định `https://localhost:7033/api/v1`.

## Database và migration

Áp dụng migration bằng EF Core CLI với login `BaoMartMigrationRunner`, truyền kết nối qua biến môi trường của riêng tiến trình (không đưa vào tham số dòng lệnh):

```powershell
dotnet ef database update <MigrationId> --project Backend\Backend.csproj --startup-project Backend\Backend.csproj --context AppDbContext --no-build
```

- Luôn backup database trước khi migration và kiểm tra trên một bản restore trước khi áp dụng cho `BaoMart`.
- Script idempotent đã sinh cho migration 10 → 11: `docs/database/baomart_migration_11_idempotent.sql` (chỉ để review; script không có `SET XACT_ABORT ON`, nên ưu tiên EF CLI).
- `Down()` của migration 11 từ chối rollback khi đã có dữ liệu bán hàng; phương án khôi phục là restore từ backup.

## Tạo tài khoản ADMIN

Dùng `Backend.Seed` theo `docs/10-seed-admin-operations.md`, với kết nối `BaoMartMigrationRunner` ghi đè qua `ConnectionStrings__DefaultConnection` của riêng tiến trình.

- Seed hỏi xác nhận `CREATE:<database>`, email, chọn Employee (E/N) và mật khẩu hai lần (ẩn).
- Mật khẩu: 15–128 ký tự ASCII in được, không có khoảng trắng.
- Seed không bao giờ ghi đè tài khoản có email đã tồn tại.
- Khi nhập mật khẩu: tắt Caps Lock, bật NumLock, dùng hàng số phía trên (không dùng numpad), chuyển bộ gõ tiếng Việt sang English, chỉ sửa bằng Backspace. Trình đọc mật khẩu của Seed bỏ qua phím không tạo ký tự và phím điều hướng.
- Không sửa `PasswordHash` trực tiếp trong SQL. Mật khẩu của một tài khoản được ADMIN khác đặt lại trên trang Tài khoản (`POST /api/v1/accounts/{userId}/password-reset`); ADMIN không tự đặt lại mật khẩu của chính mình qua endpoint này và chưa có chức năng tự đổi mật khẩu.

## Kiểm thử

Backend (offline, không cần SQL Server):

```powershell
dotnet test Backend.Tests\Backend.Tests.csproj --filter "FullyQualifiedName!~Backend.Tests.SqlServer"
```

Bộ test SQL Server chỉ chạy khi đặt `BAOMART_SQLSERVER_TEST_CONNECTION` (trỏ tới database kiểm thử riêng, ví dụ `BaoMart_IntegrationTest`) và `BAOMART_SQLSERVER_TEST_APPLY_MIGRATIONS`. Không trỏ tới `BaoMart`. Xóa hai biến này sau khi chạy.

Frontend:

```powershell
cd Frontend
npm run build
npm run lint
npm run test
```

Kết quả gần nhất (Task 8.5.15.1): Backend offline 227/227 (bộ SQL Server bị bỏ qua vì không đặt biến kết nối), Frontend 141/141 (19 file test); Backend build, Frontend build và lint không có cảnh báo. Bộ test SQL Server (50/50) chưa chạy lại kể từ khi tách quyền ở Task 8.5.13.

Lưu ý: khi Backend đang chạy, file trong `Backend\bin` bị khóa nên `dotnet build`/`dotnet test` sẽ lỗi. Dừng Backend trước, hoặc build test vào thư mục riêng trong repository, ví dụ `--artifacts-path Backend.Tests\bin\artifacts`.

## Danh mục tài liệu

1. `docs/01-project-overview.md` – Tổng quan dự án.
2. `docs/02-functional-requirements.md` – Yêu cầu chức năng.
3. `docs/03-business-rules.md` – Quy tắc nghiệp vụ.
4. `docs/04-database-design.md` – Thiết kế dữ liệu.
5. `docs/05-api-specification.md` – Đặc tả API.
6. `docs/06-ui-ux-specification.md` – Đặc tả giao diện.
7. `docs/07-roles-permissions.md` – Vai trò và phân quyền.
8. `docs/08-test-cases.md` – Kiểm thử và nghiệm thu.
9. `docs/09-implementation-plan.md` – Kế hoạch triển khai.
10. `docs/10-seed-admin-operations.md` – Vận hành Seed tạo ADMIN.
11. `docs/decision-log.md` và `docs/decisions/` – Nhật ký quyết định.
12. `docs/database/` – Script SQL (migration idempotent, tạo login ứng dụng).
