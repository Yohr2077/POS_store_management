# Kiến trúc Docker của BaoMart

Tài liệu này mô tả kiến trúc Docker **đang chạy thực tế** của BaoMart, đã được xác minh trong các task DOCKER-06 đến DOCKER-08 (tháng 12/2026). Nguồn cấu hình chính: `compose.yaml`, `Backend/Dockerfile`, `Frontend/Dockerfile`, `Frontend/nginx.conf`.

Biến môi trường và secret: xem [ENVIRONMENT.md](ENVIRONMENT.md).

> **Cảnh báo bắt buộc**
>
> - Không bao giờ stop, restart, recreate, xóa hoặc sửa container `sql1` và các database trên đó (mục 6).
> - Không chạy `docker compose down -v`, `docker volume rm`, `docker volume prune` hoặc `docker system prune` khi chưa kiểm tra. Volume `baomart-sql-data` chứa toàn bộ dữ liệu BaoMart.
> - Backend không tự chạy EF Core migration hoặc `Backend.Seed` khi khởi động. Migration là thao tác thủ công, có phê duyệt riêng.
> - Không dùng `sa` làm tài khoản kết nối của ứng dụng.

## 1. Tổng quan

Docker Compose (project `baomart`) quản lý ba service trên cùng một network riêng `baomart-net`:

| Service | Công nghệ | Nhiệm vụ |
|---|---|---|
| `baomart-frontend` | Nginx (`nginx:stable`) phục vụ bundle React 18 + Vite | Điểm truy cập duy nhất từ trình duyệt. Trả file tĩnh của ứng dụng React và chuyển tiếp `/api/` tới Backend. |
| `baomart-backend` | ASP.NET Core 10 (`mcr.microsoft.com/dotnet/aspnet:10.0`) | Web API `/api/v1`, xác thực JWT, truy cập database qua EF Core 10. |
| `baomart-sql` | SQL Server 2022 (`mcr.microsoft.com/mssql/server:2022-CU27-GDR1-ubuntu-22.04`) | SQL Server riêng của BaoMart, chứa database `BaoMart`. |

Container `sql1` là một SQL Server **độc lập, nằm ngoài Compose**, dùng chung cho các dự án khác. BaoMart không còn dùng server này (mục 6).

## 2. Sơ đồ kiến trúc

```mermaid
flowchart LR
    browser["Trình duyệt<br/>http://localhost:8080"]

    subgraph host["Máy Windows (Docker Desktop)"]
        direction LR
        subgraph net["Docker network: baomart-net (bridge)"]
            direction LR
            fe["baomart-frontend<br/>Nginx :80<br/>React SPA + /api/ proxy"]
            be["baomart-backend<br/>ASP.NET Core :8080"]
            sql["baomart-sql<br/>SQL Server 2022 :1433"]
            dns(["Docker DNS<br/>127.0.0.11"])
        end
        vol[("Volume external<br/>baomart-sql-data<br/>→ /var/opt/mssql")]
        bak[/"E:\DEV\backups\BaoMart<br/>→ /backups (read-only)"/]
        sql1["sql1 (ngoài Compose)<br/>SQL Server dùng chung<br/>host port 1432"]
    end

    browser -- "127.0.0.1:8080 → :80" --> fe
    fe -- "/api/* → http://baomart-backend:8080" --> be
    fe -. "phân giải tên baomart-backend" .-> dns
    be -- "baomart-sql,1433<br/>login BaoMartApp" --> sql
    sql --- vol
    sql --- bak
    sql --> db[("Database BaoMart")]
```

`sql1` không có kết nối nào với ba service trên. Nó được vẽ trong sơ đồ chỉ để nhắc rằng nó tồn tại trên cùng máy và phải được giữ nguyên.

### 2.1. Luồng một request API

```mermaid
sequenceDiagram
    autonumber
    participant B as Trình duyệt
    participant N as baomart-frontend (Nginx)
    participant D as Docker DNS 127.0.0.11
    participant A as baomart-backend
    participant S as baomart-sql (BaoMart)

    B->>N: GET http://localhost:8080/api/v1/products (Bearer JWT)
    N->>D: baomart-backend là IP nào? (cache tối đa 10s)
    D-->>N: IP hiện tại của container Backend
    N->>A: GET /api/v1/products (giữ nguyên path và query)
    A->>S: SELECT ... (EF Core, login BaoMartApp, TLS)
    S-->>A: Kết quả
    A-->>N: 200 JSON
    N-->>B: 200 JSON (cùng origin, không cần CORS)
```

Các request không bắt đầu bằng `/api/` được Nginx phục vụ trực tiếp từ `/usr/share/nginx/html`:

| Đường dẫn | Xử lý |
|---|---|
| `/assets/...` | File build có hash; cache 1 năm (`immutable`); thiếu file trả 404. |
| `/index.html` | `Cache-Control: no-cache`, để trình duyệt luôn nhận bundle mới sau khi cập nhật. |
| Đường dẫn khác (ví dụ `/products`, `/sales/123`) | Trả `index.html` để React Router (BrowserRouter) xử lý. |

### 2.2. Docker DNS resolver `127.0.0.11`

Trên một user-defined network như `baomart-net`, Docker cung cấp DNS nội bộ tại `127.0.0.11` bên trong mỗi container. DNS này phân giải **tên service/container** (ví dụ `baomart-backend`, `baomart-sql`) thành IP hiện tại của container đó trên network.

`Frontend/nginx.conf` dùng DNS này có chủ đích:

```nginx
resolver 127.0.0.11 valid=10s ipv6=off;

location /api/ {
    set $baomart_backend http://baomart-backend:8080;
    proxy_pass $baomart_backend;
    ...
}
```

- Vì `proxy_pass` dùng **biến**, Nginx không phân giải tên lúc khởi động mà phân giải theo request qua `resolver`, và cache kết quả tối đa 10 giây.
- Nhờ vậy Nginx vẫn khởi động được khi Backend chưa tồn tại, và tự theo kịp khi Backend được recreate với IP mới (đã xác nhận ở DOCKER-08: Backend recreate, Frontend không cần restart).
- Nếu ghi `proxy_pass http://baomart-backend:8080;` trực tiếp (không qua biến), Nginx chỉ phân giải một lần lúc khởi động và sẽ giữ IP cũ sau khi Backend được recreate.
- `127.0.0.11` chỉ tồn tại bên trong container. Máy Windows không phân giải được tên `baomart-backend` hay `baomart-sql`.

Backend cũng dùng cùng DNS này để phân giải `baomart-sql` khi mở kết nối SQL.

## 3. Các container

| Container | Vai trò | Port | Restart policy |
|---|---|---|---|
| `baomart-frontend` | Nginx phục vụ React và proxy `/api/` | Host `127.0.0.1:8080` → container `80` | `unless-stopped` |
| `baomart-backend` | ASP.NET Core API | Chỉ nội bộ `8080`, **không publish ra host** | `unless-stopped` |
| `baomart-sql` | SQL Server 2022 cho BaoMart | Host `127.0.0.1:1433` → container `1433` | `unless-stopped` |
| `sql1` (ngoài Compose) | SQL Server dùng chung của các dự án khác | Host `0.0.0.0:1432` → container `1433` | `no` (không do BaoMart quản lý) |

Nguyên tắc:

- **Frontend là điểm truy cập duy nhất từ trình duyệt**: `http://localhost:8080` (hoặc `http://127.0.0.1:8080`). Trình duyệt gọi API qua cùng origin (`/api/v1`), nên không cần CORS. Cấu hình CORS của Backend (chỉ `http://localhost:5173`) chỉ áp dụng khi chạy Frontend dev server.
- **Backend không có cổng trên host.** Muốn gọi API từ máy Windows, đi qua Frontend: `http://localhost:8080/api/v1/...`.
- **Các port publish chỉ bind `127.0.0.1`**, nên máy khác trong mạng LAN không truy cập được Frontend hay `baomart-sql`.
- **Các service liên lạc với nhau qua `baomart-net`** bằng tên service. `baomart-net` là bridge network thường (không `internal`).

### 3.1. baomart-frontend

- Build từ `Frontend/Dockerfile`, hai stage: `node:24-bookworm-slim` chạy `npm ci` và `npm run build`, sau đó `nginx:stable` phục vụ thư mục `dist/`.
- `VITE_API_BASE_URL=/api/v1` được đưa vào bundle lúc build (xem [ENVIRONMENT.md](ENVIRONMENT.md), mục 4).
- Nginx chạy bằng user không phải root `nginx`. Binary `nginx` chỉ được cấp capability `cap_net_bind_service` để mở cổng 80; pid và file tạm nằm trong `/tmp`.
- Cấu hình `Frontend/nginx.conf` thay hoàn toàn `/etc/nginx/nginx.conf`. Có `server_tokens off`, gzip, và `nginx -t` chạy ngay lúc build.
- Proxy `/api/`: timeout kết nối 5s, đọc/gửi 60s, `client_max_body_size 2m`. Header chuyển tiếp: `Host`, `X-Real-IP`, `X-Forwarded-For`, `X-Forwarded-Proto`, `X-Forwarded-Host`.
- Không chứa secret.
- `depends_on: baomart-backend (service_started)`: Compose khởi động Backend trước Frontend, nhưng không chờ Backend sẵn sàng.

### 3.2. baomart-backend

- Build từ `Backend/Dockerfile`, hai stage: `dotnet/sdk:10.0` chạy `restore` và `publish` (Release), sau đó `dotnet/aspnet:10.0` chạy `Backend.dll`.
- Image runtime có cài thêm `tzdata` cho múi giờ IANA `Asia/Ho_Chi_Minh` mà các service bán hàng và nhập hàng sử dụng. Đồng hồ hệ thống của container (và của `baomart-sql`) là UTC.
- Chạy bằng user không phải root `$APP_UID` của image .NET chính thức; chỉ HTTP trong container, `ASPNETCORE_HTTP_PORTS=8080`.
- Môi trường: `ASPNETCORE_ENVIRONMENT=Production`.
- Connection string và JWT signing key chỉ được truyền lúc chạy qua biến môi trường. Không có trong image (xem [ENVIRONMENT.md](ENVIRONMENT.md)).
- **Không** gọi `Database.Migrate()` hay `EnsureCreated()` và không chạy `Backend.Seed`.
- `GET /api/v1/health` trả `{"success":true,"status":"healthy"}` nhưng **không truy cập database**, nên không dùng làm bằng chứng kết nối SQL.
- `extra_hosts: host.docker.internal:host-gateway` vẫn còn trong `compose.yaml` từ giai đoạn Backend dùng `sql1`. Connection string hiện tại không dùng tên này.
- Hai cảnh báo xuất hiện khi khởi động và đã được ghi nhận là không chặn hoạt động:
  - DataProtection: key lưu trong `/home/app/.aspnet/DataProtection-Keys` bên trong container, mất khi container được recreate.
  - HttpsRedirection: không xác định được cổng HTTPS, vì container chỉ chạy HTTP sau Nginx.

### 3.3. baomart-sql

- Image ghim theo tag `2022-CU27-GDR1-ubuntu-22.04` (SQL Server 16.0.4305.5). Không dùng tag trôi như `2022-latest`. Digest của image tại thời điểm triển khai là `sha256:cf8f0ab2ebe61feec2eed2629061a07d247f791c2a8ddda74a4ac9f06a291718`, cùng digest với image mà `sql1` đang chạy.
- Edition: `MSSQL_PID=Developer`. Edition Developer chỉ được phép dùng cho phát triển và kiểm thử, không dùng cho môi trường production thương mại.
- Healthcheck mỗi 10 giây: `sqlcmd` đăng nhập `sa` và chạy `SELECT 1`. Mật khẩu chỉ được mở rộng bên trong container qua `SQLCMDPASSWORD` (Compose ghi `$$MSSQL_SA_PASSWORD`), không xuất hiện trong `compose.yaml` hay trên dòng lệnh.
- Port `127.0.0.1:1433` chỉ để quản trị từ máy này (SSMS, sqlcmd) và để Backend chạy trực tiếp trên Windows (mục 7).

## 4. Network

| Thuộc tính | Giá trị |
|---|---|
| Tên | `baomart-net` (đặt cố định bằng `name:`, không có tiền tố project) |
| Driver | `bridge` |
| `internal` | Không |
| Thành viên | `baomart-frontend`, `baomart-backend`, `baomart-sql` |
| Không thuộc network này | `sql1` (nằm trên network `bridge` mặc định của Docker) |

## 5. Database và volume

### 5.1. Database BaoMart

| Thuộc tính | Giá trị (xác minh ở DOCKER-07B-4) |
|---|---|
| Server | `baomart-sql` |
| Database | `BaoMart` |
| Compatibility level | 160 |
| Recovery model | FULL |
| Collation | `SQL_Latin1_General_CP1_CI_AS` |
| File | `/var/opt/mssql/data/BaoMart.mdf`, `/var/opt/mssql/data/BaoMart_log.ldf` |
| Migration | 11 migration, mới nhất `20261201073833_AddSalesAndSaleStockMovements` |
| Service Broker | Tắt (mặc định sau restore; Backend không dùng) |
| Nguồn | Restore từ `BaoMart_pre_migration_20261202.bak` (full, COPY_ONLY) của `sql1` |

Login và quyền của database được mô tả trong [ENVIRONMENT.md](ENVIRONMENT.md), mục 3.

### 5.2. Volume dữ liệu `baomart-sql-data`

- Là **named volume external**: tạo một lần bằng tay (`docker volume create baomart-sql-data`), có label `com.baomart.purpose=sql-data`. `compose.yaml` khai báo:

  ```yaml
  volumes:
    baomart-sql-data:
      external: true
      name: baomart-sql-data
  ```

- Gắn vào `baomart-sql` tại `/var/opt/mssql` (đọc/ghi). Thư mục này chứa toàn bộ trạng thái SQL Server: database hệ thống (`master` giữ các login), `BaoMart.mdf`/`.ldf`, log lỗi và thư mục backup nội bộ.
- Vì là external, Compose không bao giờ tạo hoặc xóa volume này; kể cả `docker compose down -v` cũng không xóa được nó. Dù vậy, **không** chạy `down -v`, `docker volume rm` hoặc `docker volume prune` khi chưa kiểm tra.
- Xóa hoặc recreate container `baomart-sql` không làm mất dữ liệu, miễn là volume còn.
- Volume nằm trong máy ảo của Docker Desktop, không phải một thư mục Windows nhìn thấy trực tiếp. Volume **không phải là backup**.

### 5.3. Bind mount backup `/backups`

- Thư mục Windows `E:\DEV\backups\BaoMart` được mount **chỉ đọc** vào `baomart-sql` tại `/backups`.
- Mục đích: cho SQL Server đọc file `.bak` đã được xác minh khi restore (`RESTORE ... FROM DISK = N'/backups/...'`).
- Vì là read-only, SQL Server **không ghi được** backup vào `/backups`. Lệnh `BACKUP DATABASE ... TO DISK = N'/backups/...'` sẽ lỗi.
- Không nhầm hai khái niệm:

  | | `baomart-sql-data` | `/backups` |
  |---|---|---|
  | Loại | Named volume (external) | Bind mount thư mục Windows |
  | Đường dẫn trong container | `/var/opt/mssql` | `/backups` |
  | Quyền | Đọc/ghi | Chỉ đọc |
  | Nội dung | Dữ liệu SQL Server đang chạy | File `.bak` đã xác minh |
  | Mất khi nào | Chỉ khi volume bị xóa | Khi file trên Windows bị xóa |

## 6. SQL Server cũ `sql1`

| Thuộc tính | Giá trị |
|---|---|
| Container | `sql1` |
| Quản lý bởi | Không thuộc Compose của BaoMart |
| Port | Host `0.0.0.0:1432` → container `1433` |
| Image | `mcr.microsoft.com/mssql/server:2022-latest` (cùng digest với image của `baomart-sql` tại thời điểm triển khai) |
| Volume | Không gắn volume: dữ liệu nằm trong lớp ghi của container |
| Restart policy | `no` |
| Vai trò hiện tại | SQL Server độc lập, dùng chung cho các dự án khác |

**Quy tắc vĩnh viễn:**

- `sql1` chứa database của các dự án khác, nên phải được giữ nguyên vĩnh viễn.
- Tuyệt đối không stop, restart, recreate, delete hoặc prune `sql1`. Không đổi cấu hình, network, port của nó, và không sửa bất kỳ database nào trên đó.
- Vì `sql1` không gắn volume, xóa container đồng nghĩa với mất vĩnh viễn toàn bộ database và login trên đó.
- BaoMart không còn đọc hay ghi `sql1`. Database `BaoMart` trên `sql1` giữ nguyên trạng thái tại thời điểm chuyển đổi (2026-12-02 14:40 UTC) và **không** được đồng bộ với dữ liệu mới trên `baomart-sql`.
- Một số database kiểm thử của BaoMart (ví dụ `BaoMart_IntegrationTest`, `BaoMart_DemoData_Test`) vẫn nằm trên `sql1`. Mọi thao tác với chúng tuân theo quy trình riêng và không được ảnh hưởng tới các database khác trên server.

## 7. Backend chạy trên Windows và trong Docker

Hostname trong connection string được phân giải **tại nơi tiến trình Backend chạy**, nên giá trị `Server=` khác nhau:

| Backend chạy ở đâu | `Server=` | Lý do |
|---|---|---|
| Trong Docker (`baomart-backend`) | `baomart-sql,1433` | Tên service được Docker DNS (`127.0.0.11`) phân giải trên `baomart-net`. Kết nối đi thẳng giữa hai container. |
| Trực tiếp trên Windows (`dotnet run`, Visual Studio) | `127.0.0.1,1433` | Windows không biết tên `baomart-sql`; port 1433 của container được publish lên `127.0.0.1` của máy. |

Phần còn lại của connection string giống nhau: `Database=BaoMart;User ID=BaoMartApp;Password=<password>;Encrypt=True;TrustServerCertificate=True`.

```mermaid
flowchart LR
    subgraph win["Windows"]
        local["Backend local<br/>dotnet run"]
    end
    subgraph net["baomart-net"]
        dockerbe["baomart-backend"]
        sql["baomart-sql :1433"]
    end
    local -- "127.0.0.1,1433<br/>(port publish)" --> sql
    dockerbe -- "baomart-sql,1433<br/>(Docker DNS)" --> sql
```

Các lỗi thường gặp:

- **`localhost` trong container trỏ về chính container đó**, không phải máy Windows. Backend trong Docker không được dùng `localhost` hay `127.0.0.1` để tìm SQL Server.
- **`host.docker.internal,1432` là `sql1`**, không phải `baomart-sql`.
- **Cấu hình local cũ vẫn có thể trỏ tới `sql1`.** Trước DOCKER-08, Backend chạy trên Windows dùng User Secret `ConnectionStrings:AppConnection` trỏ tới `localhost,1432` (`sql1`). Nếu chưa cập nhật giá trị này sang `127.0.0.1,1433`, Backend local sẽ ghi dữ liệu vào `sql1` trong khi bản Docker ghi vào `baomart-sql`, và dữ liệu bị tách ở hai nơi. Kiểm tra `Server=` trước khi chạy Backend local, không in toàn bộ connection string.
- **TLS:** `Encrypt=True` bắt buộc mã hóa. `TrustServerCertificate=True` chấp nhận chứng chỉ tự ký của SQL Server trong container; cấu hình này chỉ phù hợp cho môi trường local.

## 8. Lịch sử chuyển đổi (tóm tắt)

| Task | Kết quả |
|---|---|
| DOCKER-03 / 04 | Image Backend (`baomart-backend:local`) và Frontend (`baomart-frontend:local`) |
| DOCKER-05 / 06 | `compose.yaml`; smoke test Frontend, proxy và Backend (lúc đó Backend dùng `sql1` qua `host.docker.internal,1432`) |
| DOCKER-07B-1 | Tạo volume external `baomart-sql-data` và service `baomart-sql` |
| DOCKER-07B-2A / 2B | Full COPY_ONLY backup mới của `BaoMart` trên `sql1`, restore vào `baomart-sql` |
| DOCKER-07B-3 | Tạo lại login `BaoMartApp` và `BaoMartMigrationRunner` với SID gốc |
| DOCKER-07B-4 | Kiểm tra toàn vẹn: CHECKDB, cấu trúc, fingerprint dữ liệu, quyền |
| DOCKER-08 | Backend chuyển sang `baomart-sql,1433`; xác minh bằng session SQL từ IP Backend và dữ liệu tạo qua giao diện |
