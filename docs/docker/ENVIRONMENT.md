# Biến môi trường và secret của BaoMart (Docker)

Tài liệu này mô tả các biến môi trường mà Docker Compose của BaoMart sử dụng, cách cấu hình file `.env` và các quy tắc giữ secret an toàn. Tài liệu không chứa giá trị thật nào; mọi `<...>` là chỗ cần điền.

Kiến trúc container, network và volume: xem [ARCHITECTURE.md](ARCHITECTURE.md).

## 1. Tổng quan

```mermaid
flowchart LR
    envfile[".env<br/>(git-ignored, chỉ ở máy local)"]
    compose["compose.yaml<br/>${BAOMART_...:?...}"]
    be["baomart-backend<br/>ConnectionStrings__DefaultConnection<br/>Jwt__SigningKey"]
    sql["baomart-sql<br/>MSSQL_SA_PASSWORD"]
    fe["baomart-frontend<br/>bundle đã build với<br/>VITE_API_BASE_URL=/api/v1"]

    envfile -- "interpolation lúc chạy docker compose" --> compose
    compose -- "biến môi trường runtime" --> be
    compose -- "biến môi trường runtime" --> sql
    compose -- "build arg lúc build image" --> fe
```

- `compose.yaml` không chứa secret. Nó chỉ tham chiếu biến bằng cú pháp `${TÊN_BIẾN:?thông báo}`.
- Docker Compose đọc giá trị từ file `.env` ở thư mục gốc repository (cạnh `compose.yaml`) và đưa vào container lúc chạy.
- Nếu một biến bắt buộc bị thiếu hoặc rỗng, Compose dừng ngay với thông báo `Set <TÊN_BIẾN> (see .env.example)` và không tạo container nào.
- Biến đặt trong shell (PowerShell) **được ưu tiên hơn** `.env`. Nếu một cửa sổ PowerShell còn biến cùng tên, ví dụ `$env:BAOMART_DB_CONNECTION_STRING`, Compose sẽ dùng giá trị đó thay cho `.env`. Mở cửa sổ mới hoặc xóa biến (`Remove-Item Env:BAOMART_DB_CONNECTION_STRING`) trước khi chạy Compose.

## 2. Các biến trong `.env`

File `.env` hiện có đúng ba biến, khớp với `.env.example`.

### 2.1. `BAOMART_DB_CONNECTION_STRING`

| Mục | Nội dung |
|---|---|
| Chức năng | Connection string SQL Server của Backend |
| Đưa vào | `baomart-backend` dưới tên `ConnectionStrings__DefaultConnection` (tức `ConnectionStrings:DefaultConnection` trong ASP.NET Core) |
| Login | Chỉ `BaoMartApp`. Không bao giờ dùng `sa` hoặc `BaoMartMigrationRunner`. |
| Bắt buộc | Có |
| Là secret | Có (chứa mật khẩu `BaoMartApp`) |

Định dạng khi Backend chạy trong Docker:

```text
Server=baomart-sql,1433;Database=BaoMart;User ID=BaoMartApp;Password=<password>;Encrypt=True;TrustServerCertificate=True
```

Yêu cầu:

- `Server=baomart-sql,1433`: tên service trên `baomart-net`. Không dùng `localhost` hay `127.0.0.1` (trong container, đó là chính container Backend) và không dùng `host.docker.internal,1432` (đó là `sql1`). Không dùng IP cố định của container, vì IP đổi khi container được recreate.
- `Database=BaoMart`, `User ID=BaoMartApp`.
- `Encrypt=True;TrustServerCertificate=True`: kết nối luôn được mã hóa; chứng chỉ tự ký của SQL Server trong container được chấp nhận. Chỉ phù hợp cho môi trường local.
- Mật khẩu phải là mật khẩu hiện tại của login `BaoMartApp` trên `baomart-sql`. Đổi mật khẩu cần một task riêng: `ALTER LOGIN` trên server, cập nhật `.env`, recreate riêng `baomart-backend`.

> `.env.example` hiện còn ghi mẫu cũ `Server=host.docker.internal,1432` (giai đoạn Backend dùng `sql1`). Khi tạo `.env` mới, dùng định dạng `baomart-sql,1433` ở trên.

### 2.2. `BAOMART_JWT_SIGNING_KEY`

| Mục | Nội dung |
|---|---|
| Chức năng | Khóa ký và xác minh JWT của Backend |
| Đưa vào | `baomart-backend` dưới tên `Jwt__SigningKey` (tức `Jwt:SigningKey`) |
| Định dạng | Chuỗi Base64, giải mã ra **ít nhất 32 byte** |
| Bắt buộc | Có |
| Là secret | Có |

Tạo một khóa mới (32 byte ngẫu nhiên) và chép thẳng vào clipboard, không in ra màn hình:

```powershell
$bytes = New-Object byte[] 32
[System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
[Convert]::ToBase64String($bytes) | Set-Clipboard
Remove-Variable bytes
# Dán vào .env, sau đó xóa clipboard:
Set-Clipboard -Value ' '
```

Đổi khóa làm mọi token đang dùng mất hiệu lực, nên tất cả người dùng phải đăng nhập lại.

### 2.3. `BAOMART_SQL_SA_PASSWORD`

| Mục | Nội dung |
|---|---|
| Chức năng | Mật khẩu `sa` của SQL Server `baomart-sql` |
| Đưa vào | `baomart-sql` dưới tên `MSSQL_SA_PASSWORD`; healthcheck của container cũng dùng biến này |
| Dùng cho | Chỉ quản trị đã được phê duyệt: backup, restore, tạo login. **Không bao giờ** dùng cho Backend hay migration. |
| Bắt buộc | Có |
| Là secret | Có |

Yêu cầu và lưu ý:

- Chính sách của SQL Server: tối thiểu 8 ký tự, có ít nhất 3 trong 4 nhóm (chữ hoa, chữ thường, chữ số, ký hiệu).
- Dùng mật khẩu khác với mật khẩu `sa` của `sql1`.
- `MSSQL_SA_PASSWORD` chỉ có tác dụng **khi SQL Server khởi tạo lần đầu** trên một volume trống. Sau đó mật khẩu `sa` được lưu trong database `master` trên volume `baomart-sql-data`. Sửa biến này trong `.env` **không** đổi mật khẩu `sa` đang có.
- Nếu `.env` và mật khẩu `sa` thật lệch nhau, healthcheck sẽ đăng nhập thất bại và `baomart-sql` chuyển sang `unhealthy`. Muốn đổi mật khẩu `sa`, dùng `ALTER LOGIN [sa]` trong một task quản trị được phê duyệt, rồi cập nhật `.env` cho khớp.

## 3. Credential và nguyên tắc least privilege

Mỗi credential chỉ có đúng quyền cần cho một việc. Khi một credential bị lộ, phạm vi thiệt hại vẫn nhỏ.

| Credential | Mục đích | Quyền trên `BaoMart` | Lưu ở đâu |
|---|---|---|---|
| `BaoMartApp` | Backend truy cập dữ liệu ứng dụng lúc chạy | `db_datareader`, `db_datawriter`; DENY INSERT/UPDATE/DELETE trên `dbo.__EFMigrationsHistory`. Không có DDL, không có `db_owner`, không có server role. | `.env` (`BAOMART_DB_CONNECTION_STRING`) |
| `sa` | Quản trị SQL Server, chỉ cho thao tác quản trị được phê duyệt | `sysadmin` | `.env` (`BAOMART_SQL_SA_PASSWORD`) |
| `BaoMartMigrationRunner` | Chạy EF Core migration thủ công (và `Backend.Seed` khi được phê duyệt) | `db_datareader`, `db_datawriter`, `db_ddladmin`. Không có `db_owner`, không có server role. | File DPAPI ngoài repository (mục 3.1). **Không** lưu trong `.env`. |

Hệ quả:

- Backend không thể tạo, sửa hay xóa bảng, và không thể sửa lịch sử migration.
- Migration không chạy được bằng tài khoản của Backend. Phải dùng `BaoMartMigrationRunner` một cách chủ động.
- `sa` không xuất hiện trong bất kỳ connection string nào của ứng dụng.
- Login `BaoMartApp` và `BaoMartMigrationRunner` trên `baomart-sql` được tạo với SID gốc, nên khớp với database user đã restore (DOCKER-07B-3).

### 3.1. Credential migration (DPAPI)

- Mật khẩu `BaoMartMigrationRunner` của `baomart-sql` được lưu tại:

  ```text
  %USERPROFILE%\.baomart\BaoMartMigrationRunner.baomart-sql.cred.xml
  ```

- File được tạo bằng `Export-Clixml` (PSCredential) và mã hóa bằng Windows DPAPI. Chỉ đúng tài khoản Windows đã tạo file, trên đúng máy đó, mới giải mã được.
- File nằm ngoài repository, không commit, không copy sang máy khác. Trên máy khác, file sẽ không giải mã được.
- Chỉ đọc file khi thực sự chạy một migration đã được phê duyệt, và chỉ giữ mật khẩu trong bộ nhớ của tiến trình đó. Không in mật khẩu ra, không đưa vào tham số dòng lệnh.
- Khi chạy migration từ Windows, kết nối tới `baomart-sql` qua `127.0.0.1,1433` (xem [ARCHITECTURE.md](ARCHITECTURE.md), mục 7).
- Nếu mất file, người quản trị đặt lại mật khẩu bằng `ALTER LOGIN [BaoMartMigrationRunner] WITH PASSWORD = ...` (dùng `sa`, có phê duyệt) và lưu lại bằng DPAPI.
- File cũ `%USERPROFILE%\.baomart\baomart-migration.connection` (nhắc tới trong `AGENT.md`) được tạo trước khi chuyển đổi, cho server cũ. Chưa xác minh nó trỏ tới server nào. Không dùng file này cho `baomart-sql` khi chưa kiểm tra.

## 4. Biến build-time và runtime

| Biến | Loại | Nơi đặt | Giá trị hiện tại | Đổi giá trị bằng cách |
|---|---|---|---|---|
| `VITE_API_BASE_URL` | **Build-time** (Frontend) | `compose.yaml` → `build.args`; mặc định trong `Frontend/Dockerfile` | `/api/v1` | Rebuild image Frontend |
| `ConnectionStrings__DefaultConnection` | Runtime (Backend) | `.env` → `BAOMART_DB_CONNECTION_STRING` | Secret | Sửa `.env`, recreate riêng `baomart-backend` |
| `Jwt__SigningKey` | Runtime (Backend) | `.env` → `BAOMART_JWT_SIGNING_KEY` | Secret | Sửa `.env`, recreate riêng `baomart-backend` |
| `ASPNETCORE_ENVIRONMENT` | Runtime (Backend) | `compose.yaml` | `Production` | Sửa `compose.yaml` (cần review) |
| `ASPNETCORE_HTTP_PORTS` | Runtime (Backend) | `compose.yaml` và `Backend/Dockerfile` | `8080` | Không đổi: Nginx proxy tới cổng này |
| `MSSQL_SA_PASSWORD` | Runtime (SQL Server) | `.env` → `BAOMART_SQL_SA_PASSWORD` | Secret | Xem mục 2.3 |
| `ACCEPT_EULA`, `MSSQL_PID` | Runtime (SQL Server) | `compose.yaml` | `Y`, `Developer` | Sửa `compose.yaml` (cần review) |

### 4.1. `VITE_API_BASE_URL` là biến build-time

- Vite thay giá trị `VITE_API_BASE_URL` vào mã JavaScript **lúc `npm run build`** bên trong `Frontend/Dockerfile`. Image Frontend chỉ chứa file tĩnh đã build.
- Giá trị Docker hiện tại là `/api/v1` (đường dẫn tương đối). Trình duyệt gọi API trên cùng origin `http://localhost:8080/api/v1/...`, và Nginx chuyển tiếp `/api/` tới Backend.
- Biến này **không** nằm trong `.env`, và sửa `.env` hay biến môi trường của container sau khi image đã build **không** thay đổi được nó. Muốn đổi, sửa `build.args` trong `compose.yaml` rồi rebuild image Frontend.
- `Frontend/.env.example` (giá trị `https://localhost:7033/api/v1`) chỉ dành cho Vite dev server khi chạy Frontend trực tiếp trên Windows (`npm run dev`), không liên quan tới image Docker.

### 4.2. Connection string và JWT key là biến runtime

- Hai giá trị này được truyền vào container `baomart-backend` lúc tạo container, không nằm trong image, Dockerfile hay build arg.
- ASP.NET Core đọc biến môi trường có `__` thành khóa cấu hình có `:`. Biến môi trường ghi đè `appsettings.json`; `Backend/appsettings.json` để trống `DefaultConnection`.
- Container đọc biến môi trường **một lần khi được tạo**. Sau khi sửa `.env`, phải recreate container thì giá trị mới mới có hiệu lực: `docker compose up -d --no-deps --force-recreate baomart-backend`. Restart container không đủ.

## 5. Cấu hình `.env`

### 5.1. Tạo `.env` từ `.env.example`

Tại thư mục gốc repository:

```powershell
if (Test-Path .env) { Write-Warning '.env đã tồn tại, không ghi đè.' } else { Copy-Item .env.example .env }
```

Mở `.env` bằng editor và điền ba giá trị. Không dán giá trị vào terminal hay chat.

```text
BAOMART_DB_CONNECTION_STRING='Server=baomart-sql,1433;Database=BaoMart;User ID=BaoMartApp;Password=<password>;Encrypt=True;TrustServerCertificate=True'
BAOMART_JWT_SIGNING_KEY=<base64-32-byte-trở-lên>
BAOMART_SQL_SA_PASSWORD='<sa-password>'
```

Quy tắc khi điền:

- Mỗi biến xuất hiện **đúng một lần**. Không để giá trị rỗng.
- Không để khoảng trắng hoặc ký tự lạ thừa trước/sau giá trị. Dấu nháy phải đóng mở đủ cặp.
- Không có dòng nào khác ngoài comment (`#`) và ba biến trên.

### 5.2. Ký tự đặc biệt và quy tắc interpolation

Theo [quy tắc file `.env` của Docker Compose](https://docs.docker.com/compose/how-tos/environment-variables/variable-interpolation/):

| Cách viết | Interpolation | Ghi chú |
|---|---|---|
| `KEY=value` (không nháy) | Có | `$X` hoặc `${X}` bị thay bằng giá trị biến `X`. `#` đứng sau một khoảng trắng bắt đầu comment. |
| `KEY="value"` (nháy kép) | Có | Hỗ trợ escape `\n`, `\t`, `\\`, `\"`. |
| `KEY='value'` (nháy đơn) | **Không** | Giá trị được dùng nguyên văn: `'$OTHER'` cho ra `$OTHER`. |

Vì vậy:

- **Nếu mật khẩu có ký tự `$`, đặt toàn bộ giá trị trong nháy đơn.** Ví dụ `KEY='Pass$word'` cho ra đúng `Pass$word`; còn `KEY=Pass$word` khiến Compose hiểu `$word` là một biến và thay bằng chuỗi rỗng, nên mật khẩu bị sai mà không có thông báo lỗi.
- Nếu giá trị trong nháy đơn có chứa dấu nháy đơn, escape bằng `\'`, ví dụ `KEY='Let\'s go!'`.
- Nháy đơn cũng giữ nguyên `;`, `=`, `#` và khoảng trắng bên trong connection string. Nên dùng nháy đơn cho cả `BAOMART_DB_CONNECTION_STRING` và `BAOMART_SQL_SA_PASSWORD`.
- `$$` là cách escape `$` **bên trong `compose.yaml`** (ví dụ healthcheck `$$MSSQL_SA_PASSWORD`). Không dùng cách này trong `.env`; dùng nháy đơn.
- Chỉ áp dụng các quy tắc trên khi viết `.env`. **Không tự ý đổi mật khẩu đang dùng** chỉ để tránh ký tự đặc biệt: đổi mật khẩu là một task quản trị riêng (mục 2.1 và 2.3).

### 5.3. Kiểm tra định dạng connection string mà không in giá trị

Đoạn PowerShell dưới đây đọc `.env` trong bộ nhớ và chỉ in `True`/`False`. Nó không in giá trị nào ra.

```powershell
$line = @(Get-Content .env | Where-Object { $_ -match '^\s*BAOMART_DB_CONNECTION_STRING\s*=' })
"so_dong=$($line.Count)"   # phải là 1
$val = ($line[0] -split '=', 2)[1].Trim()
if ($val.StartsWith("'") -and $val.EndsWith("'")) { $val = $val.Substring(1, $val.Length - 2) }
$b = New-Object System.Data.Common.DbConnectionStringBuilder
$b.set_ConnectionString($val)
$s = $null; $d = $null; $u = $null; $e = $null; $t = $null; $p = $null
[void]$b.TryGetValue('Server', [ref]$s); [void]$b.TryGetValue('Database', [ref]$d)
[void]$b.TryGetValue('User ID', [ref]$u); [void]$b.TryGetValue('Encrypt', [ref]$e)
[void]$b.TryGetValue('TrustServerCertificate', [ref]$t); [void]$b.TryGetValue('Password', [ref]$p)
"server_baomart_sql=" + ($s -eq 'baomart-sql,1433')
"database_BaoMart=" + ($d -eq 'BaoMart')
"user_BaoMartApp=" + ($u -eq 'BaoMartApp')
"encrypt_true=" + ($e -eq 'True')
"trust_cert_true=" + ($t -eq 'True')
"password_co_gia_tri=" + (-not [string]::IsNullOrEmpty($p))
Remove-Variable line, val, b, s, d, u, e, t, p
```

Kết quả mong đợi: `so_dong=1` và tất cả các dòng còn lại là `True`.

### 5.4. Kiểm tra cấu hình Compose

```powershell
docker compose config --quiet
"exit=$LASTEXITCODE"   # phải là 0
```

- `--quiet` chỉ kiểm tra cú pháp và biến bắt buộc, **không in** cấu hình. Exit code `0` nghĩa là hợp lệ. Nếu thiếu biến, lệnh in thông báo `Set <TÊN_BIẾN> (see .env.example)`.
- **Không chạy `docker compose config`** (không có `--quiet`) hoặc `docker compose config --environment`. Hai lệnh này in cấu hình đã thay biến, gồm cả connection string và mật khẩu, ra terminal.
- `config --quiet` không kiểm tra được mật khẩu đúng hay sai. Đăng nhập SQL chỉ được xác nhận khi Backend thực sự truy cập database (xem log Backend hoặc session SQL của `BaoMartApp`).

## 6. Quy tắc bảo mật

1. **`.env` không được commit lên Git.** `.gitignore` đã loại `.env` và `.env.*`, chỉ giữ lại `.env.example`. `.dockerignore` loại `.env` khỏi build context, nên `.env` không bao giờ nằm trong image.
2. **Chỉ commit `.env.example`**, và file này chỉ chứa tên biến, mô tả và mẫu có `<password>`, không bao giờ chứa giá trị thật.
3. **Không in connection string hay secret** ra terminal, log, báo cáo hay chat. Chỉ in kết quả kiểm tra dạng `True`/`False` (mục 5.3). Không dùng `docker compose config` không có `--quiet`, không dùng `docker inspect` để xem toàn bộ biến môi trường, và không dùng `printenv` trong container.
4. **Không hardcode secret** trong source code, `appsettings*.json`, Dockerfile, build arg hoặc `compose.yaml`.
5. **Không dùng `sa`** làm tài khoản kết nối của ứng dụng.
6. **Backend chỉ kết nối bằng `BaoMartApp`.**
7. **Migration chỉ dùng `BaoMartMigrationRunner`**, chạy thủ công và có phê duyệt. Backend không tự migration khi khởi động.
8. **Không đưa mật khẩu migration vào `.env`.** Credential này chỉ nằm trong file DPAPI (mục 3.1).
9. **Không truyền mật khẩu qua tham số dòng lệnh** (ví dụ `sqlcmd -P`), vì tham số có thể nằm lại trong lịch sử shell hoặc danh sách tiến trình. Truyền qua biến môi trường của riêng tiến trình hoặc stdin.
10. **Bản sao `.env` dùng cho rollback** phải nằm ngoài repository và được bảo vệ, ví dụ mã hóa DPAPI trong `%USERPROFILE%\.baomart\`.
