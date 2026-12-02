# Dữ liệu demo BaoMart (Task 8.6.2, sửa sau review ở Task 8.6.3)

> **Trạng thái: CHƯA CHẠY.** Các script trong thư mục này mới chỉ được tạo và kiểm tra cú pháp offline. Chỉ chạy sau khi chủ dự án phê duyệt.

> **PHIÊN BẢN CHỈ DÀNH CHO TEST.**
> - Cả ba script chỉ chạy trong database **`BaoMart_DemoData_Test`**. Tên được so sánh chính xác (collation nhị phân) trước khi mở transaction; mọi database khác, kể cả `BaoMart` hay tên gần giống, đều bị từ chối.
> - **Chưa có phiên bản chạy trên BaoMart thật.**
> - **Không được sửa điều kiện kiểm tra database để chạy trên BaoMart.** Phiên bản production chỉ được tạo riêng, như một task mới, sau khi chủ dự án phê duyệt kết quả chạy trên database test.

## 1. Các file

| File | Mục đích | Ghi dữ liệu? |
|---|---|---|
| `01_demo_data_load.sql` | Nạp bộ dữ liệu demo vào các bảng nghiệp vụ đang **trống**. Một transaction duy nhất; kiểm tra V01–V24 trước COMMIT, lỗi là ROLLBACK. | Có (chỉ 14 bảng nghiệp vụ) |
| `02_demo_data_verify.sql` | Chạy lại các kiểm tra V01–V24 và in báo cáo (doanh thu theo ngày, theo phương thức, top sản phẩm, tồn kho, lô sắp hết hạn, nhập hàng). | Không (chỉ SELECT) |
| `03_demo_data_delete.sql` | Xóa đúng dữ liệu demo (GUID `DE300000-`). Từ chối nếu dữ liệu thật đang tham chiếu dữ liệu demo. | Có (chỉ xóa dòng demo) |

Cả ba script:

- Chỉ chạy trong `BaoMart_DemoData_Test` (phiên bản test).
- Script 01 và 03 bắt buộc login `BaoMartApp`. Không dùng `sa`, không dùng `BaoMartMigrationRunner`.
- Không ghi vào `Users`, `Employees`, `Roles`, `__EFMigrationsHistory`, schema, login hay quyền.
- Script 01 và 03 bảo vệ bốn bảng trên như sau:
  - Đầu transaction, chụp **toàn bộ** các cột của mọi dòng vào bảng tạm. Với `Users.PasswordHash`, chỉ lưu SHA2_256 của nó, không sao chép giá trị.
  - Đọc bốn bảng với `HOLDLOCK`, nên phiên khác không sửa được trong lúc script chạy.
  - Trước COMMIT, so sánh bằng `EXCEPT` theo cả hai chiều. Collation nhị phân và `DATALENGTH` giúp phát hiện cả thay đổi chỉ khác chữ hoa/thường hoặc khoảng trắng cuối. Nếu có khác biệt thì rollback.
- Không dùng dynamic SQL; không có `DROP`/`TRUNCATE` trên bảng thật (chỉ `DROP TABLE IF EXISTS` cho bảng tạm `#...`).

## 2. Nhận diện dữ liệu demo

Mọi khóa chính của dữ liệu demo có dạng:

```
DE300000-TTTT-4000-8000-NNNNNNNNNNNN
```

| TTTT | Bảng | TTTT | Bảng |
|---|---|---|---|
| `0001` | Categories | `0008` | InventoryLots |
| `0002` | Suppliers | `0009` | Inventory |
| `0003` | Products | `000A` | StockMovements (1–42 RECEIPT, 100001+ SALE) |
| `0004` | PurchaseOrders | `000B` | SalesOrders |
| `0005` | PurchaseOrderDetails | `000C` | SalesOrderLines |
| `0006` | Receivings | `000D` | SalesOrderLineLots |
| `0007` | ReceivingDetails | `000E` | Payments |

Cột `Version` (PurchaseOrders, Receivings, Inventory) cũng dùng GUID cố định (`00F4`, `00F6`, `00F9`).

Dấu hiệu dễ nhìn trên giao diện:

- SKU bắt đầu bằng `DEMO-`.
- Mã vạch dạng EAN-13 `20086000000xx` (dải mã nội bộ cửa hàng, không trùng mã vạch thật).
- Email nhà cung cấp dùng tên miền dành riêng `.example`.
- Mã đơn bán dạng `BM-de300000000b40008000000000xxxx`.

Truy vấn nhanh: `WHERE CONVERT(char(36), <khóa chính>) LIKE 'DE300000-%'`.

## 3. Nội dung và số lượng dự kiến

Số liệu bán hàng tính bằng mô phỏng offline đúng thuật toán của script. Script in số thực tế khi chạy, và kiểm tra V21/V22 bảo đảm số liệu nằm trong phạm vi đã duyệt.

| Bảng | Số dòng | Ghi chú |
|---|---|---|
| Categories | 6 | 4 danh mục bắt buộc hạn sử dụng; Hóa mỹ phẩm và Đồ gia dụng thì không |
| Suppliers | 5 | 1 nhà cung cấp ngừng hoạt động |
| Products | 30 | 28 đang bán, 2 ngừng kinh doanh (không có tồn); gạo bán theo kg (số lượng thập phân) |
| PurchaseOrders | 10 | 7 RECEIVED (1 nhận thiếu: mì gói 80/120), 2 DRAFT, 1 CANCELLED |
| PurchaseOrderDetails | 44 | Thành tiền = ROUND(số lượng × giá nhập, 2); tổng phiếu = tổng các dòng |
| Receivings | 8 | 7 CONFIRMED, 1 DRAFT |
| ReceivingDetails | 44 | Một dòng cho mỗi lô; một dòng nhập có thể tách thành 2 lô |
| InventoryLots | 44 | 42 lô đã xác nhận, 2 lô của phiếu nhận DRAFT (chưa có tồn, đúng như ứng dụng) |
| Inventory | 42 | Một dòng cho mỗi lô đã nhận; tồn = nhận − bán |
| StockMovements | 381 | 42 RECEIPT + 339 SALE |
| SalesOrders / Payments | 122 / 122 | 2026-11-02 → 2026-12-01, 07:00–21:00 giờ cửa hàng; 71 CASH, 51 QR |
| SalesOrderLines / SalesOrderLineLots | 339 / 339 | 1–5 dòng mỗi đơn, phân bổ lô theo FEFO |

Doanh thu dự kiến là 15.537.500 VND. Người thực hiện mọi nghiệp vụ là MANAGER hiện tại: User cho nhập hàng, nhận hàng và StockMovements; Employee cho đơn bán và thanh toán.

Tình huống demo có sẵn:

- Lô sữa và sữa chua hết hạn giữa kỳ, còn tồn nhưng không bán được.
- Lô bánh mì và sữa chua sắp hết hạn: 2026-12-05 và 2026-12-08.
- Sữa đặc bán hết, kèm phiếu đặt bổ sung đang ở trạng thái DRAFT.

## 4. Các kiểm tra trước COMMIT (V01–V24)

| Mã | Nội dung |
|---|---|
| V01–V02 | Thành tiền từng dòng; Subtotal = tổng dòng, TotalAmount = Subtotal, Status = COMPLETED |
| V03–V04 | Mỗi đơn có đúng 1 Payment; Amount = TotalAmount; CASH/QR; PaidAt = CreatedAt; người xác nhận = người bán |
| V05 | Tổng phân bổ lô = số lượng dòng; lô thuộc đúng sản phẩm |
| V06 | Database không có ràng buộc UNIQUE trên (SalesOrderId, LotId) của SalesOrderLineLots. Vì vậy phân bổ được gộp theo khóa này bằng `SUM(Quantity)`. Mỗi khóa có đúng 1 SALE movement (`COUNT` = 1, phát hiện cả bản trùng giống hệt mọi cột); không có SALE movement thiếu hoặc thừa. Movement phải đúng ProductId của lô, đúng tổng số lượng, CreatedAt = giờ đơn, không có ReceivingId; mọi dòng dùng lô phải cùng sản phẩm với lô. |
| V07 | Đếm thực tế theo khóa (ReceivingId, LotId). Mỗi lô của phiếu nhận CONFIRMED có đúng 1 RECEIPT movement; không có RECEIPT thừa hoặc trùng; không có RECEIPT tham chiếu phiếu nhận thiếu hoặc chưa CONFIRMED. Đúng QuantityChange, CreatedAt = ConfirmedAt, ProductId của lô; không có SalesOrderId. |
| V08 | Tồn theo lô không âm tại mọi thời điểm |
| V09–V10 | Inventory = RECEIPT − SALE theo lô và theo sản phẩm; không có dòng tồn thiếu LotId |
| V11–V12 | Không bán lô hết hạn (theo ngày giờ cửa hàng); không bán trước khi lô được xác nhận nhập |
| V13–V14 | FEFO đúng; không có hai lô cùng hạn và cùng thời điểm tạo |
| V15–V16 | PurchaseOrder và Receiving hợp lệ: tổng tiền, snapshot, trạng thái, nhận ≤ đặt, lô đúng sản phẩm và nhà cung cấp, quy tắc hạn sử dụng |
| V17–V18 | Snapshot và giá dòng bán khớp sản phẩm; OrderCode đúng định dạng; thời gian bán trong kỳ và giờ mở cửa |
| V19 | Mọi nghiệp vụ demo ghi nhận bởi MANAGER |
| V20 | Chỉ có dòng demo trong bảng nghiệp vụ (ở script verify, đây là mục INFO) |
| V21–V22 | Số lượng bản ghi đúng như bảng trên |
| V23 (script 01) | Users/Employees/Roles/__EFMigrationsHistory giống hệt bản chụp đầu transaction (`EXCEPT` hai chiều, mọi cột, cùng số dòng) |
| V23 (script 02) | Quy tắc cố định, không gắn với bản backup. Bốn bảng bảo vệ không chứa GUID demo. **Từng** role ADMIN, MANAGER, CASHIER, WAREHOUSE_STAFF được kiểm tra riêng: phải tồn tại với RoleCode đúng chính xác (so sánh `Latin1_General_100_BIN2`), `IsSystemRole = 1` và `IsActive = 1`. Thiếu hoặc sai bất kỳ role nào thì FAIL. Script in thêm bảng chi tiết theo từng role. |
| V24 | MANAGER được ghi nhận vẫn hợp lệ: User active, Employee active, role active, là system role, và RoleCode đúng chính xác `MANAGER` (so sánh `Latin1_General_100_BIN2`). |

Mọi so sánh RoleCode trong ba script đều dùng `Latin1_General_100_BIN2`, kể cả bước tìm MANAGER ở đầu script 01 và các dòng INFO của bảng `BASELINE-ONLY`.

### 4.1 Quy tắc nghiệp vụ và dữ kiện của bản backup

- **Quy tắc nghiệp vụ (PASS/FAIL):** V01–V19 và V21–V24 phải luôn đúng với dữ liệu demo.
- **Dữ kiện chỉ đúng với bản backup 2026-12-02 (INFO):** V20 và bảng `BASELINE-ONLY` của script 02. Khác biệt ở đây là lý do để xem xét, không tự động là lỗi; chúng sẽ thay đổi khi tạo thêm tài khoản hoặc áp dụng migration.

Dữ kiện chuẩn, kiểm tra read-only bằng `BaoMartApp` ngày 2026-12-02 (Task 8.6.1). Bản restore `BaoMart_DemoData_Test` phải khớp nếu được tạo từ backup của ngày này.

| Mục | Giá trị chuẩn |
|---|---|
| Users | 3 (2 ADMIN, 1 MANAGER, cả ba đang hoạt động) |
| Employees | 4 (1 Employee chưa có User) |
| Roles | 4 system role đang hoạt động: ADMIN, MANAGER, CASHIER, WAREHOUSE_STAFF |
| __EFMigrationsHistory | 11, mới nhất `20261201073833_AddSalesAndSaleStockMovements` |
| 14 bảng nghiệp vụ | 0 dòng |

### 4.2 Fingerprint SHA2_256 (thông tin bổ sung)

- Script 01 in `BASELINE` (lúc bắt đầu, trước khi ghi), script 02 in `CURRENT` (bảng R0). Cả hai dùng cùng một biểu thức: SHA2_256 trên chuỗi tuần tự hóa xác định của mọi cột.
- Cách tuần tự hóa: dòng sắp theo khóa chính; NULL ghi là `~`; chuỗi ghi dạng `<độ dài byte>:<giá trị>`; `PasswordHash` chỉ đưa vào dưới dạng SHA2_256 của chính nó.
- Fingerprint giống nhau là bằng chứng mạnh rằng dữ liệu không đổi, **nhưng không phải bằng chứng tuyệt đối** và không dùng làm điều kiện PASS/FAIL. Điều kiện PASS/FAIL là phép so sánh `EXCEPT` của V23 trong script 01 và 03.
- Muốn so với bản backup gốc: ghi lại bảng `BASELINE` khi chạy script 01 trên database test vừa restore.

Ràng buộc FK, UNIQUE và CHECK do SQL Server kiểm tra trực tiếp khi INSERT; vi phạm làm lỗi và rollback toàn bộ. Trước khi bắt đầu, script cũng kiểm tra mọi FK và CHECK trên bảng nghiệp vụ đang bật và được tin cậy.

## 5. Quy trình (chủ dự án thực hiện; agent không chạy)

Lưu ý chung:

- Không dùng ứng dụng (POS, nhập hàng) trong lúc chạy script.
- Nhập mật khẩu tại dấu nhắc của `sqlcmd`. Không truyền `-P` trên dòng lệnh, không dùng `-e`.
- Luôn dùng `-I` (QUOTED_IDENTIFIER ON, cần cho filtered index), `-b` (dừng khi lỗi) và `-f 65001` (file UTF-8 có tiếng Việt).

### 5.1 Backup BaoMart (cần login quản trị của chủ dự án)

`BaoMartApp` không có quyền backup. Bước này do chủ dự án tự thực hiện bằng SSMS hoặc `sqlcmd` với login quản trị của mình.

```powershell
docker exec sql1 mkdir -p /var/opt/mssql/backup
```

```sql
BACKUP DATABASE [BaoMart]
    TO DISK = N'/var/opt/mssql/backup/BaoMart_pre_demo_20261202.bak'
    WITH COPY_ONLY, CHECKSUM, INIT, STATS = 10;
RESTORE VERIFYONLY
    FROM DISK = N'/var/opt/mssql/backup/BaoMart_pre_demo_20261202.bak'
    WITH CHECKSUM;
```

### 5.2 Copy file backup ra khỏi container

Container `sql1` không gắn volume, nên xóa container là mất file backup bên trong.

```powershell
New-Item -ItemType Directory -Force E:\Backups\BaoMart | Out-Null
docker cp sql1:/var/opt/mssql/backup/BaoMart_pre_demo_20261202.bak E:\Backups\BaoMart\
docker exec sql1 sha256sum /var/opt/mssql/backup/BaoMart_pre_demo_20261202.bak
Get-FileHash E:\Backups\BaoMart\BaoMart_pre_demo_20261202.bak -Algorithm SHA256
```

Hai giá trị SHA256 phải giống nhau (so sánh không phân biệt hoa thường).

### 5.3 Restore thành BaoMart_DemoData_Test (login quản trị)

```sql
RESTORE FILELISTONLY FROM DISK = N'/var/opt/mssql/backup/BaoMart_pre_demo_20261202.bak';
-- Thay <DataLogicalName>/<LogLogicalName> bằng cột LogicalName ở kết quả trên.
RESTORE DATABASE [BaoMart_DemoData_Test]
    FROM DISK = N'/var/opt/mssql/backup/BaoMart_pre_demo_20261202.bak'
    WITH MOVE N'<DataLogicalName>' TO N'/var/opt/mssql/data/BaoMart_DemoData_Test.mdf',
         MOVE N'<LogLogicalName>'  TO N'/var/opt/mssql/data/BaoMart_DemoData_Test_log.ldf',
         CHECKSUM, RECOVERY, STATS = 10;
```

User `BaoMartApp` trong bản restore tự gắn với login `BaoMartApp` (cùng instance, cùng SID) và giữ nguyên quyền `db_datareader`/`db_datawriter`. Kiểm tra bằng login `BaoMartApp`:

```sql
SELECT DB_NAME() AS Db, ORIGINAL_LOGIN() AS Login;   -- trong BaoMart_DemoData_Test
```

### 5.4 Chạy trên database test (sau khi được phê duyệt)

```powershell
cd E:\DEV\projects\POS_store_management\docs\database\demo-data
# 1) Nạp dữ liệu. Kỳ vọng: V01–V24 PASS, bảng số lượng, "Demo data loaded and committed."
sqlcmd -S localhost,1432 -d BaoMart_DemoData_Test -U BaoMartApp -C -I -b -f 65001 -i 01_demo_data_load.sql -o load-test.log
# 2) Kiểm tra lại và xem báo cáo. Kỳ vọng: V01–V24 PASS (V20 INFO = 0)
sqlcmd -S localhost,1432 -d BaoMart_DemoData_Test -U BaoMartApp -C -I -b -f 65001 -i 02_demo_data_verify.sql -o verify-test.log
# 3) Chạy lại script nạp. Kỳ vọng: lỗi 52010 "business tables are not empty", không ghi thêm gì
sqlcmd -S localhost,1432 -d BaoMart_DemoData_Test -U BaoMartApp -C -I -b -f 65001 -i 01_demo_data_load.sql -o reload-test.log
# 4) Thử xóa. Kỳ vọng: R01–R11 OK, số dòng đã xóa, "Demo data deleted and committed."
sqlcmd -S localhost,1432 -d BaoMart_DemoData_Test -U BaoMartApp -C -I -b -f 65001 -i 03_demo_data_delete.sql -o delete-test.log
```

`-C` tin cậy chứng chỉ tự ký của container; bỏ nếu instance có chứng chỉ hợp lệ. Sau bước 4, các bảng nghiệp vụ của database test phải trống trở lại. Có thể nạp lại bằng bước 1 nếu muốn giữ database test có dữ liệu.

Các file `*.log` chỉ chứa kết quả kiểm tra, không chứa mật khẩu. Repository đã bỏ qua `*.log` (xem `.gitignore`).

Ở bước 1, ghi lại bảng `BASELINE` (fingerprint) để so với bảng `CURRENT` của bước 2. Script 02 cũng in bảng `BASELINE-ONLY`; với bản restore từ backup ngày 2026-12-02, mọi dòng phải là `MATCH`.

### 5.5 BaoMart thật: chưa có phiên bản

Chưa có script cho BaoMart thật. Các script trong thư mục này sẽ dừng ngay (lỗi 52001, 52201 hoặc 53001) nếu chạy trong bất kỳ database nào khác `BaoMart_DemoData_Test`. Không sửa điều kiện này.

Sau khi chủ dự án phê duyệt kết quả trên database test, một task riêng sẽ tạo phiên bản production. Task đó gồm: backup mới ngay trước khi nạp, guard riêng cho `BaoMart`, và checklist kiểm tra trên trình duyệt.

## 6. Rollback

| Tình huống | Cách khôi phục |
|---|---|
| Script nạp lỗi giữa chừng | Không cần làm gì: transaction đã rollback và không có dòng nào được ghi |
| Muốn bỏ dữ liệu demo, chưa có dữ liệu thật dùng tới nó | Chạy `03_demo_data_delete.sql` |
| Giai đoạn test, muốn làm lại từ đầu | Restore lại `BaoMart_DemoData_Test` từ cùng file backup (mục 5.3, thêm `WITH REPLACE`); không ảnh hưởng BaoMart |
| Script xóa từ chối (R01–R11 ≠ 0) | Dữ liệu thật đã dùng sản phẩm, lô hoặc phiếu demo, không thể tách riêng. Hoặc giữ nguyên, hoặc restore backup mục 5.1. Restore cần dừng Backend, dùng login quản trị và `WITH REPLACE`, và **làm mất mọi dữ liệu phát sinh sau thời điểm backup**. |

## 7. Rủi ro còn lại

- **Thuật toán viết lại bằng T-SQL:** script tái hiện quy tắc FEFO, làm tròn và hạn sử dụng của Backend. Các kiểm tra V01–V24 phát hiện sai lệch và rollback. Script chưa từng được chạy trên SQL Server thật, nên lần chạy đầu tiên phải trên database test.
- **Dữ liệu demo và dữ liệu thật dùng chung:** sau khi bán hàng thật từ lô demo, hoặc xác nhận phiếu nhận DRAFT demo trên ứng dụng, script xóa sẽ từ chối. Khi đó chỉ còn cách restore backup.
- **Hạn sử dụng theo thời gian thực:** các lô hết hạn dần theo ngày thực tế. Từ 2026-12-05 bánh mì, và từ 2026-12-08 sữa chua lô mới, sẽ không còn bán được.
- **Chỉ MANAGER:** mọi đơn bán được ghi cho MANAGER. Không thể demo "chỉ xem đơn của mình" của CASHIER nếu chưa tạo tài khoản CASHIER qua giao diện.
- **Chưa có báo cáo doanh thu:** Dashboard hiện chưa có API hoặc giao diện doanh thu. Dữ liệu demo hiển thị qua Lịch sử bán hàng, Tồn kho, Nhập hàng, và báo cáo R2–R7 của `02_demo_data_verify.sql`.
- **Khóa bảng trong lúc chạy:** script khóa (TABLOCKX) 14 bảng nghiệp vụ trong vài giây. Thao tác của ứng dụng lúc đó sẽ chờ, hoặc lỗi nếu hết thời gian chờ.
- **Thời điểm chạy:** script phải chạy khi các bảng nghiệp vụ còn trống. Nếu đã có dữ liệu thật, script dừng với lỗi 52010 và không ghi gì.
- **Parse thành công chưa phải thực thi thành công:** ScriptDom chỉ xác nhận cú pháp SQL Server 2022 và tên bảng/cột. Lỗi chỉ xuất hiện khi thực thi (chuyển kiểu, quyền, thứ tự đánh giá) chỉ lộ ra khi chạy trên database test.
- **Bản chụp bảng bảo vệ:** bảng tạm `#SnapUsers` chứa email người dùng (không chứa password hash) trong tempdb trong lúc script chạy, và bị xóa ở cuối script hoặc khi phiên kết thúc.
- **Khóa bảng tài khoản:** `HOLDLOCK` trên Users/Employees/Roles chặn việc sửa tài khoản trong vài giây (đăng nhập vẫn đọc được).
- **Fingerprint không phải bằng chứng tuyệt đối:** xem mục 4.2.
