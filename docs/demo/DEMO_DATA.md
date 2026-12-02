# Đặc tả bộ dữ liệu demo BaoMart (DEMO-01)

> **Trạng thái: HOÀN THÀNH (DEMO-04).** Chạy bằng `docker compose -f compose.demo.yaml up -d --build`, xem `README.md` mục "Chạy bản demo". Công cụ `Backend.DemoSeed` tạo đúng dữ liệu mô tả ở đây; dữ liệu cố định nằm trong `Backend.DemoSeed/DemoCatalog.cs`. Muốn đổi dữ liệu thì sửa tài liệu này và `DemoCatalog.cs` cùng lúc, rồi chạy lại test `Backend.Tests/DemoSeed`.

> **Cảnh báo**
>
> - Bộ dữ liệu này **chỉ dành cho database demo** (tên bắt đầu bằng `BaoMartDemo`) trên SQL Server demo chạy trên máy local.
> - Mật khẩu tài khoản demo được **công khai** trong repository. Không bao giờ dùng lại mật khẩu này, hay chạy công cụ demo, trên database thật `BaoMart` hoặc trên `sql1`.

## 1. Mục tiêu

- Đồng đội clone repository, chạy một lệnh Docker và có ngay một BaoMart đầy đủ dữ liệu để demo mọi chức năng đã có: đăng nhập theo Role, danh mục, sản phẩm, nhà cung cấp, nhập hàng, nhận hàng theo lô, tồn kho, POS và lịch sử bán hàng.
- Dữ liệu **luôn mới**: mọi ngày tháng tính theo ngày chạy công cụ, nên các tình huống "sắp hết hạn" và "đã hết hạn" luôn đúng.
- Dữ liệu **đi qua quy tắc nghiệp vụ thật**: nhập hàng, nhận hàng và bán hàng được tạo bằng chính các service của Backend (`PurchasingService`, `ReceivingService`, `SalesService`), với một `TimeProvider` giả lùi về thời điểm trong quá khứ. Không ghi tay vào các bảng nghiệp vụ.
- Kết quả **giống nhau trên mọi máy** (cùng ngày chạy cho ra cùng dữ liệu), nhờ bộ sinh số ngẫu nhiên có seed cố định. Riêng các GUID do service tạo ra thì khác nhau giữa các lần chạy.

Bộ script SQL cũ trong `docs/database/demo-data/` vẫn giữ để tham khảo. Danh mục, nhà cung cấp và sản phẩm dưới đây lấy từ bộ script đó; ngày tháng và cách tạo dữ liệu thì thay đổi.

## 2. Nơi chạy và các chốt an toàn

| Mục | Quy định |
|---|---|
| Database | Tên phải bắt đầu bằng `BaoMartDemo` (so sánh phân biệt hoa thường, ví dụ `BaoMartDemo`). Mọi tên khác, kể cả `BaoMart`, bị từ chối trước khi ghi. |
| Trạng thái | Đã áp dụng mọi migration của code, không còn migration chờ (hiện là 11, mới nhất `20261201073833_AddSalesAndSaleStockMovements`). Có đủ 4 system role do migration tạo: ADMIN, MANAGER, CASHIER, WAREHOUSE_STAFF. Công cụ không tự chạy migration. |
| Bảng trống | `Users`, `Employees` và 14 bảng nghiệp vụ đều trống. Nếu không, công cụ dừng và không ghi gì. |
| Một lần duy nhất | Muốn tạo lại thì xóa database demo (với stack demo: `docker compose -f compose.demo.yaml down -v`) rồi chạy lại. Công cụ không có chế độ ghi đè hay xóa dữ liệu. |
| Transaction | Tài khoản và danh mục trong một transaction. Các bước nghiệp vụ dùng transaction của từng service. Nếu một bước lỗi, công cụ dừng và báo lỗi; database demo phải xóa và tạo lại. |
| Không đụng | Không tạo hay sửa `Roles`, `__EFMigrationsHistory`, login SQL hay quyền. Login `BaoMartApp` của stack demo do bước khởi tạo Docker tạo (DEMO-03), không do công cụ này. |

## 3. Mô hình thời gian

- **D** là ngày chạy công cụ, tính theo giờ cửa hàng `Asia/Ho_Chi_Minh` (UTC+7).
- Mọi mốc dưới đây ghi dạng `D-n` (n ngày trước D) hoặc `D+n`, kèm giờ cửa hàng. Công cụ chuyển sang UTC trước khi đặt vào `TimeProvider` giả, vì database lưu UTC.
- Giờ mở cửa: 07:00–21:00 giờ cửa hàng.
- Kỳ bán hàng: từ `D-30` đến `D-1`. Không tạo đơn bán trong ngày D, để người demo tự bán hàng trên POS.
- Hạn sử dụng (`ExpiryDate`) là ngày theo lịch cửa hàng.

## 4. Tài khoản demo

Mật khẩu chung của mọi tài khoản demo:

```text
BaoMart-Demo-2026!
```

(18 ký tự ASCII, không khoảng trắng, đạt chính sách `AccountCredentialPolicy`: 15–128 ký tự.)

| Email | Role | Nhân viên | Dùng để demo |
|---|---|---|---|
| `admin@demo.baomart.local` | ADMIN | Nguyễn Quản Trị | Trang Tài khoản: tạo, khóa/mở khóa, đổi Role, reset mật khẩu |
| `manager@demo.baomart.local` | MANAGER | Trần Thị Quản Lý | Toàn bộ nghiệp vụ, xác nhận nhập hàng, xem mọi đơn bán, quản lý nhân viên |
| `cashier1@demo.baomart.local` | CASHIER | Lê Văn Thu | POS; chỉ thấy đơn bán của mình |
| `cashier2@demo.baomart.local` | CASHIER | Phạm Thị Ngân | POS; so sánh với cashier1 để demo "chỉ xem đơn của mình" |
| `warehouse@demo.baomart.local` | WAREHOUSE_STAFF | Võ Văn Kho | Tạo đơn nhập, ghi nhận số lượng nhận; không xác nhận được |

Ngoài ra có thêm **1 nhân viên chưa có tài khoản**, "Đặng Minh Mới", để ADMIN demo việc tạo tài khoản từ danh sách nhân viên.

- Tất cả tài khoản và nhân viên đều đang hoạt động.
- Số điện thoại nhân viên dùng dải giả `0900 000 0xx`.
- Email dùng tên miền `.local` (không gửi được thư thật).
- Mật khẩu được hash bằng `PasswordHasher<User>`, giống `Backend.Seed`.

## 5. Danh mục

| # | Tên | Bắt buộc hạn sử dụng |
|---|---|---|
| 1 | Đồ uống | Có |
| 2 | Sữa và chế phẩm từ sữa | Có |
| 3 | Bánh kẹo và snack | Có |
| 4 | Gia vị và đồ khô | Có |
| 5 | Hóa mỹ phẩm | Không |
| 6 | Đồ gia dụng | Không |

Mô tả từng danh mục giữ như `01_demo_data_load.sql`. Cả 6 danh mục đều đang hoạt động.

## 6. Nhà cung cấp

| # | Tên | Hoạt động |
|---|---|---|
| 1 | Công ty TNHH Đồ uống Phương Nam | Có |
| 2 | Công ty CP Sữa Đồng Xanh | Có |
| 3 | Công ty TNHH Thực phẩm Hương Việt | Có |
| 4 | Công ty TNHH Hóa mỹ phẩm Ánh Dương | Có |
| 5 | Công ty TNHH Gia dụng Minh Phát | **Không** (demo nhà cung cấp ngừng hoạt động) |

- Người liên hệ, số điện thoại, địa chỉ giữ như `01_demo_data_load.sql`.
- Email dùng tên miền dành riêng `.example`.

## 7. Sản phẩm (30)

- SKU bắt đầu bằng `DEMO-`.
- Mã vạch EAN-13 dải nội bộ `20086000000xx`, không trùng mã vạch thật.
- Giá nhập (`UnitCost`) chỉ dùng cho đơn nhập hàng, không lưu ở sản phẩm.
- Nhóm bán chạy dùng để sinh đơn bán (mục 10): **A** bán rất chạy, **B** bán vừa, **C** bán chậm. Riêng gạo là **K**: bán theo kg, số lượng thập phân.

| # | SKU | Tên | Đơn vị | Giá bán | Giá nhập | Nhóm | Ghi chú |
|---|---|---|---|---:|---:|---|---|
| 1 | DEMO-DU-001 | Nước suối đóng chai 500ml | chai | 5.000 | 3.500 | A | |
| 2 | DEMO-DU-002 | Nước suối đóng chai 1,5L | chai | 10.000 | 7.000 | B | |
| 3 | DEMO-DU-003 | Trà xanh đóng chai 455ml | chai | 10.000 | 7.500 | B | |
| 4 | DEMO-DU-004 | Nước ngọt có ga lon 330ml | lon | 10.000 | 7.600 | A | |
| 5 | DEMO-DU-005 | Cà phê sữa đóng lon 180ml | lon | 14.000 | 10.500 | B | |
| 6 | DEMO-SU-001 | Sữa tươi tiệt trùng có đường 180ml | hộp | 8.000 | 6.200 | A | Có lô đã hết hạn còn tồn (mục 9) |
| 7 | DEMO-SU-002 | Sữa tươi tiệt trùng không đường 1L | hộp | 36.000 | 28.500 | B | |
| 8 | DEMO-SU-003 | Sữa chua ăn có đường 100g | hộp | 7.000 | 5.200 | A | Có lô sắp hết hạn (mục 9) |
| 9 | DEMO-SU-004 | Sữa đặc có đường 380g | lon | 26.000 | 20.500 | B | Bán hết, có đơn đặt bổ sung DRAFT |
| 10 | DEMO-SU-005 | Phô mai miếng 120g (8 miếng) | hộp | 38.000 | 30.000 | C | |
| 11 | DEMO-BK-001 | Bánh quy bơ hộp 300g | hộp | 55.000 | 42.000 | C | |
| 12 | DEMO-BK-002 | Snack khoai tây vị tự nhiên 52g | gói | 12.000 | 8.800 | B | |
| 13 | DEMO-BK-003 | Kẹo dẻo trái cây 70g | gói | 15.000 | 11.000 | B | |
| 14 | DEMO-BK-004 | Bánh mì sandwich 280g | túi | 22.000 | 16.500 | C | Có lô sắp hết hạn (mục 9) |
| 15 | DEMO-BK-005 | Sô-cô-la sữa thanh 40g | thanh | 18.000 | 13.500 | – | **Ngừng kinh doanh**, không có tồn |
| 16 | DEMO-GV-001 | Gạo thơm ST25 (bán theo kg) | kg | 32.000 | 25.000 | K | Số lượng bán 0,5–5 kg, bước 0,5 |
| 17 | DEMO-GV-002 | Nước mắm cá cơm 500ml | chai | 42.000 | 33.000 | C | |
| 18 | DEMO-GV-003 | Dầu ăn đậu nành 1L | chai | 58.000 | 47.000 | C | |
| 19 | DEMO-GV-004 | Mì gói tôm chua cay 75g | gói | 4.500 | 3.300 | A | Có đơn nhập nhận thiếu |
| 20 | DEMO-GV-005 | Đường cát trắng 1kg | gói | 25.000 | 19.500 | C | |
| 21 | DEMO-HM-001 | Kem đánh răng 180g | tuýp | 35.000 | 26.500 | B | |
| 22 | DEMO-HM-002 | Dầu gội 650ml | chai | 115.000 | 89.000 | C | |
| 23 | DEMO-HM-003 | Nước rửa chén 750g | chai | 32.000 | 24.000 | C | |
| 24 | DEMO-HM-004 | Bột giặt 3kg | túi | 165.000 | 129.000 | C | |
| 25 | DEMO-HM-005 | Giấy vệ sinh 10 cuộn | lốc | 75.000 | 58.000 | C | |
| 26 | DEMO-GD-001 | Túi đựng rác 3 cuộn | gói | 25.000 | 18.000 | C | |
| 27 | DEMO-GD-002 | Khăn giấy rút 180 tờ | gói | 18.000 | 13.000 | B | |
| 28 | DEMO-GD-003 | Pin AA (vỉ 4 viên) | vỉ | 32.000 | 23.500 | C | |
| 29 | DEMO-GD-004 | Hộp nhựa đựng thực phẩm 1L | cái | 45.000 | 32.000 | C | |
| 30 | DEMO-GD-005 | Bóng đèn LED 9W | cái | 39.000 | 28.000 | – | **Ngừng kinh doanh**, không có tồn |

Giá tính bằng VND. Mô tả sản phẩm và mã vạch cụ thể giữ như `01_demo_data_load.sql`.

## 8. Nhập hàng và nhận hàng

Thứ tự và người thực hiện theo đúng phân quyền (`docs/07-roles-permissions.md`): WAREHOUSE_STAFF tạo đơn nhập và phiếu nhận nháp, MANAGER xác nhận. Giờ ghi theo giờ cửa hàng.

| Đơn | Nhà cung cấp | Tạo đơn | Nhận hàng | Kết quả |
|---|---|---|---|---|
| PO-1 | Phương Nam | D-35 09:00 | Nhận đủ, xác nhận D-34 08:00 | RECEIVED |
| PO-2 | Đồng Xanh | D-35 09:30 | Nhận đủ, xác nhận D-34 08:30 | RECEIVED |
| PO-3 | Hương Việt | D-34 10:00 | Nhận đủ, xác nhận D-33 08:00 | RECEIVED |
| PO-4 | Ánh Dương | D-34 14:00 | Nhận đủ, xác nhận D-33 09:00 | RECEIVED |
| PO-5 | Đồng Xanh | D-20 09:00 | Nhận đủ, xác nhận D-20 15:00 | RECEIVED |
| PO-6 | Hương Việt | D-19 09:00 | **Nhận thiếu**: mì gói 80/120; xác nhận D-19 15:00 | RECEIVED |
| PO-7 | Phương Nam | D-12 10:00 | Nhận đủ, xác nhận D-12 15:00 | RECEIVED |
| PO-8 | Ánh Dương | D-4 15:00 | Phiếu nhận nháp do WAREHOUSE_STAFF tạo, **chưa xác nhận** | DRAFT (chờ MANAGER xác nhận khi demo) |
| PO-9 | Đồng Xanh | D-1 10:00 | Chưa nhận; đặt bổ sung sữa đặc và phô mai | DRAFT |
| PO-10 | Minh Phát | D-37 10:00 | MANAGER hủy trước khi nhận; sau đó nhà cung cấp chuyển sang ngừng hoạt động | CANCELLED |

Dòng hàng và số lượng đặt của từng đơn giữ như bảng `#POLine` trong `01_demo_data_load.sql` (44 dòng). Giá nhập theo cột "Giá nhập" ở mục 7.

- Phiếu nhận nháp được tạo 20 phút trước giờ xác nhận ghi trong bảng.
- Mỗi dòng nhận tạo đúng một lô: 38 lô của 7 phiếu đã xác nhận và 2 lô của phiếu nháp PO-8, tổng 40 lô.
- Mã lô dạng `L<SKU>-<số đơn nhập>`, ví dụ `LDEMO-SU-001-02` là lô sữa tươi của PO-2.

## 9. Hạn sử dụng và các tình huống demo

Sản phẩm thuộc 4 danh mục bắt buộc hạn sử dụng luôn có `ExpiryDate`. Hóa mỹ phẩm và đồ gia dụng không có hạn. Các lô thường có hạn từ `D+60` đến `D+365`.

Các lô mang tình huống demo:

| Tình huống | Sản phẩm | Lô | Hạn | Kết quả mong đợi trên giao diện |
|---|---|---|---|---|
| Đã hết hạn nhưng còn tồn | Sữa tươi có đường 180ml | Lô từ PO-2 | `D-5` | Tồn kho còn 15 hộp ở lô hết hạn. POS không bán lô này; FEFO chọn lô còn hạn từ PO-5. |
| Sắp hết hạn | Bánh mì sandwich 280g | Lô từ PO-6 | `D+3` | Hiện là lô hết hạn sớm nhất trong tồn kho; bán trước theo FEFO |
| Sắp hết hạn | Sữa chua ăn 100g | Lô từ PO-5 | `D+6` | Như trên |
| Bán hết | Sữa đặc có đường 380g | Lô từ PO-2 | `D+120` | Tồn bằng 0; có PO-9 DRAFT đặt bổ sung |
| Nhận thiếu | Mì gói tôm chua cay | Lô từ PO-6 | `D+150` | Đơn nhập ghi đặt 120, nhận 80 |
| Chưa có tồn | Nước rửa chén, giấy vệ sinh | Lô của phiếu nhận DRAFT (PO-8) | – | Có lô nhưng chưa có tồn cho đến khi MANAGER xác nhận |

Công cụ bảo đảm các tình huống trên bằng hai loại quy tắc khi sinh đơn bán (`DemoCatalog.ReserveRules` và `DemoCatalog.DrainRules`):

| Quy tắc | Lô | Cách làm |
|---|---|---|
| Giữ tồn | Sữa tươi PO-2 | Đến hết `D-5`, không bán lô này xuống dưới 15 hộp |
| Giữ tồn | Sữa chua PO-5 | Đến hết `D-1`, không bán xuống dưới 12 hộp |
| Giữ tồn | Bánh mì PO-6 | Đến hết `D-1`, không bán xuống dưới 8 túi |
| Xả tồn | Sữa tươi PO-2 | Từ `D-9` đến `D-5`, đơn đầu tiên mỗi ngày mua thêm để lô còn đúng 15 hộp khi hết hạn |
| Xả tồn | Sữa đặc PO-2 | Từ `D-6` đến `D-1`, đơn đầu tiên mỗi ngày mua thêm để bán hết |

Kết quả: lô sữa tươi hết hạn luôn còn đúng 15 hộp. Lô của phiếu nhận DRAFT không có tồn nên không đơn bán nào chạm vào.

## 10. Đơn bán

| Mục | Quy định |
|---|---|
| Số đơn | Đúng 120 trong kỳ `D-30` → `D-1`, khoảng 3–6 đơn mỗi ngày. Ngày thứ Bảy và Chủ nhật được chia gấp 1,5 lần ngày thường. |
| Giờ bán | Ngẫu nhiên trong 07:00–21:00 giờ cửa hàng, tăng dần trong ngày, không có hai đơn trùng thời điểm |
| Số dòng mỗi đơn | 1–5 |
| Số lượng mỗi dòng | Nhóm A: 1–6; B: 1–4; C: 1–2; K: 0,5–5 kg (bước 0,5) |
| Chọn sản phẩm | Theo trọng số nhóm A > B > C. Chỉ sản phẩm đang bán và còn tồn ở lô còn hạn vào lúc bán. |
| Thanh toán | Khoảng 60% CASH, 40% QR. Mỗi đơn thanh toán đủ một lần, đúng như checkout MVP. |
| Người bán | Khoảng 45% cashier1, 35% cashier2, 20% manager |
| Cách tạo | Gọi `SalesService.CheckoutAsync` với `TimeProvider` giả đặt đúng thời điểm của đơn. Service tự làm FEFO, tạo `SalesOrderLineLots`, `Payments`, `StockMovements` (SALE) và trừ tồn. |
| Doanh thu | Khoảng 14 triệu VND (13.984.500 VND với D = 2026-12-02). Con số chính xác được công cụ in ra khi chạy. |

Bộ sinh số ngẫu nhiên dùng seed cố định `20261202`, nên cùng một ngày D luôn cho ra cùng các đơn bán.

## 11. Bất biến phải kiểm tra (test của DEMO-02)

Các kiểm tra dưới đây lấy từ V01–V24 của bộ script SQL cũ, bỏ những mục chỉ có ý nghĩa với bản backup.

- Mục 1–9 nằm trong `Backend.DemoSeed/DemoDataVerifier.cs`, gồm 14 kiểm tra C01–C14. Công cụ chạy bộ kiểm tra này ngay sau khi nạp và trả exit code 1 nếu có kiểm tra không đạt.
- Mục 10–11 là test trong `Backend.Tests/DemoSeed/DemoDataSeederTests.cs`.
- FEFO (mục 6) được kiểm tra bằng cách chạy lại toàn bộ dòng nhập và xuất theo thời gian, rồi so từng lần phân bổ lô với `FefoAllocator` của Backend.

1. Số lượng bản ghi nằm trong phạm vi của mục 4–10.
2. Thành tiền dòng, Subtotal, TotalAmount và Payment khớp nhau; mỗi đơn có đúng 1 Payment.
3. Tổng phân bổ lô của mỗi dòng bán bằng số lượng dòng.
4. Tồn kho mỗi lô bằng tổng RECEIPT trừ tổng SALE, và không âm tại mọi thời điểm.
5. Không đơn bán nào dùng lô đã hết hạn tại thời điểm bán, hoặc lô chưa được xác nhận nhập.
6. FEFO đúng: mỗi lần bán dùng lô còn hạn có hạn sớm nhất.
7. Đơn nhập và phiếu nhận hợp lệ: số nhận không vượt số đặt; lô thuộc đúng sản phẩm và nhà cung cấp; có hạn khi danh mục yêu cầu.
8. Đủ 6 tình huống ở mục 9.
9. Người thực hiện đúng Role: nhập hàng bởi WAREHOUSE_STAFF hoặc MANAGER, xác nhận bởi MANAGER, bán hàng bởi CASHIER hoặc MANAGER.
10. Chạy lần thứ hai trên cùng database bị từ chối và không ghi gì.
11. Chạy trên database có tên khác `BaoMartDemo*` bị từ chối và không ghi gì.

## 12. Kịch bản demo gợi ý

| Bước | Tài khoản | Thao tác |
|---|---|---|
| 1 | admin | Mở Tài khoản; tạo tài khoản cho "Đặng Minh Mới"; khóa rồi mở khóa cashier2 |
| 2 | manager | Xem Tồn kho: lô sữa tươi hết hạn, bánh mì và sữa chua sắp hết hạn, sữa đặc hết hàng |
| 3 | warehouse | Mở PO-8, xem phiếu nhận nháp; thử xác nhận và thấy bị từ chối |
| 4 | manager | Xác nhận phiếu nhận của PO-8; tồn nước rửa chén và giấy vệ sinh tăng |
| 5 | cashier1 | Bán hàng trên POS bằng mã vạch hoặc tìm kiếm; thanh toán CASH và QR; in hóa đơn |
| 6 | cashier1 / cashier2 | Lịch sử bán hàng: mỗi người chỉ thấy đơn của mình |
| 7 | manager | Lịch sử bán hàng: thấy mọi đơn; mở chi tiết đơn và lô đã xuất |

## 13. Ngoài phạm vi

- Khách hàng, trả hàng và hoàn tiền, ca thu ngân, khuyến mãi, báo cáo doanh thu: các chức năng này chưa được triển khai.
- Dữ liệu cho database thật `BaoMart`.
- Thay đổi schema, migration hay quyền.

## 14. Các bước tiếp theo

| Task | Nội dung |
|---|---|
| DEMO-02 | Project `Backend.DemoSeed` và bộ test offline theo mục 11 |
| DEMO-03 | `compose.demo.yaml`: project `baomart-demo`, Frontend `127.0.0.1:8081`, SQL Server `127.0.0.1:1434`, volume demo riêng (không external), service khởi tạo chạy migration, tạo login `BaoMartApp` cho demo và chạy công cụ |
| DEMO-04 | Chạy thử toàn bộ, kiểm tra trên trình duyệt theo mục 12, bổ sung mục "Chạy bản demo" vào `README.md` |
