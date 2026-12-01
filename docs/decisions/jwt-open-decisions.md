# JWT Signing Key Decisions – Nội dung đã chốt

## Mục đích và trạng thái

Tài liệu này ghi lại bối cảnh phân tích và các quyết định đã được chủ dự án chấp nhận cho bốn nội dung trước đây còn TBD. Các lựa chọn/nhược điểm bên dưới là phân tích lịch sử, không còn là câu hỏi mở. Nội dung chính thức nằm trong [ADR-030–ADR-033](../decision-log.md); nếu có khác biệt, Decision Log là nguồn quyết định.

Các nội dung đã được chốt trong ADR-015–029 vẫn giữ nguyên: Login Response Contract; HS256; User Secrets ở Local Development và Environment Variables ở Production; `iss` là `BaoMart`; `aud` là `BaoMart.Web`; claims `sub`, `email`, `iat`, `exp`, `iss`, `aud`; Access Token 30 phút; không có Refresh Token/blacklist trong MVP. UserId trong `sub` là GUID. ADR-030–033 chỉ bổ sung cấu hình key, validation, clock skew và rotation.

Không có Signing Key thật, token, mật khẩu hoặc giá trị bí mật nào được đưa vào tài liệu này.

## 1. Tên cấu hình Signing Key

### Các phương án

| Phương án | Ưu điểm | Nhược điểm |
|---|---|---|
| Một key chuẩn trong ASP.NET Core Configuration, dùng cùng tên trong User Secrets và ánh xạ bằng Environment Variables | Ít khác biệt giữa môi trường; dễ bind/validate; dễ hướng dẫn vận hành. | Cần thống nhất quy tắc ánh xạ tên biến môi trường và bảo đảm chỉ nguồn cấu hình được phép cung cấp giá trị. |
| Tên key khác nhau giữa Development và Production | Có thể phù hợp quy ước sẵn có của hạ tầng. | Tăng khả năng cấu hình lệch, cần mapping riêng và dễ nhầm tên. |

### Quyết định đã chấp nhận – ADR-030

Tên cấu hình ASP.NET Core là **`Jwt:SigningKey`**:

- Trong User Secrets (Development), lưu dưới key `Jwt:SigningKey`.
- Trong Production, dùng Environment Variable `Jwt__SigningKey`; ASP.NET Core Environment Variables Configuration Provider ánh xạ `__` thành dấu `:` để tạo cùng key logic `Jwt:SigningKey`.
- Không lưu Signing Key trong `appsettings.json`, Git, Frontend hoặc hardcode trong source code; không ghi giá trị key vào log.

### Lý do

Quy ước một key giúp Backend đọc Signing Key thống nhất qua configuration provider mà không cần nhánh xử lý riêng cho từng môi trường. ADR-030 đã chốt tên và nguồn cấu hình.

## 2. Định dạng, sinh và kiểm tra Signing Key

### Các phương án

| Phương án | Ưu điểm | Nhược điểm |
|---|---|---|
| Sinh 32 byte ngẫu nhiên bằng CSPRNG, lưu giá trị Base64 trong nguồn secret và giải mã thành bytes khi nạp | 256 bit entropy; đạt mức tối thiểu 256 bit cho khóa HS256; chuỗi Base64 thuận tiện truyền qua User Secrets/Environment Variables và không gây nhầm giữa ký tự và bytes. | Backend phải giải mã đúng Base64; nếu dùng nhầm bytes UTF-8 của chuỗi Base64 làm khóa thì bên phát hành và xác minh có thể không dùng cùng khóa dự kiến. |
| Dùng chuỗi văn bản do người vận hành tự đặt | Dễ nhập và đọc. | Khó bảo đảm ngẫu nhiên/entropy; dễ chọn chuỗi đoán được hoặc quá ngắn; độ dài ký tự không đảm bảo tương đương độ dài bytes của khóa. |
| Sinh khóa dài hơn 32 byte rồi mã hóa Base64 | Có thể tạo biên độ entropy cao hơn. | Không cần thiết cho mức bảo mật HS256 256-bit; làm giá trị cấu hình dài hơn và tăng nguy cơ lỗi sao chép mà không tăng đáng kể mức an toàn thực tế của HMAC-SHA256. |

### Quyết định đã chấp nhận – ADR-031

- Signing Key phải được sinh bằng CSPRNG với **ít nhất 32 byte** (256 bit).
- Lưu giá trị biểu diễn Base64 trong User Secrets/Environment Variable bên ngoài repository. Khi nạp, decode Base64 và dùng chính bytes đã decode làm Signing Key; không dùng chuỗi Base64 như bytes UTF-8.
- Backend fail-fast khi cấu hình thiếu, Base64 không hợp lệ hoặc dữ liệu sau decode ngắn hơn 32 byte.
- Lỗi validation chỉ nêu tên cấu hình và loại lỗi (thiếu, sai định dạng, quá ngắn); tuyệt đối không ghi giá trị key vào exception, log hoặc response.

Không tạo khóa thật hoặc ghi secret mẫu có thể bị hiểu nhầm là khóa sử dụng được.

### Lý do

HS256 dùng khóa đối xứng; 32 byte đáp ứng mức tối thiểu 256 bit. Base64 là cách biểu diễn/di chuyển bytes, không thay đổi yêu cầu Backend decode nhất quán trước khi ký/xác minh. Các quy tắc này đã được chốt tại ADR-031.

## 3. Clock Skew và giới hạn hết hạn

Clock skew là dung sai mà bộ xác thực có thể cộng/trừ khi so sánh thời điểm hiện tại với thời hạn trong token. Nó không thay đổi `exp` đã phát hành hay `ExpiresIn: 1800`, nhưng có thể khiến Backend tiếp tục chấp nhận token sau thời điểm `exp`.

### Các phương án

| Phương án | Ưu điểm | Nhược điểm |
|---|---|---|
| Không dung sai (`ClockSkew = 0`) | Giữ đúng ranh giới 30 phút theo ADR-022; token hết hạn thì bị từ chối ngay theo giờ của Backend; không kéo dài thời gian token bị đánh cắp còn dùng được. | Máy xác thực cần đồng hồ hệ thống ổn định; chênh thời gian hoặc bước nhảy đồng hồ có thể gây lỗi sát ranh giới. |
| Dung sai nhỏ, ví dụ 1 phút | Chịu được lệch đồng hồ nhỏ; giảm lỗi từ chối sát thời điểm hết hạn. | Token có thể được chấp nhận đến khoảng 31 phút từ lúc phát hành; tăng cửa sổ sử dụng token bị lộ tối đa bằng dung sai đó. |
| Dung sai mặc định của thư viện/framework | Không cần cấu hình riêng nếu mặc định phù hợp. | Có thể vô tình chấp nhận lâu hơn mong muốn; mặc định có thể thay đổi theo phiên bản, và cần kiểm chứng đúng phiên bản đang dùng. |

### Quyết định đã chấp nhận – ADR-032

**Clock Skew bằng 0 giây (`TimeSpan.Zero`)**; không cho phép dung sai sau `exp`. Backend cần dùng thời gian hệ thống ổn định. BaoMart MVP dùng một Backend instance theo ADR-020; đồng hồ máy khách không quyết định việc Backend xác minh JWT.

### Kiểm thử cần thực hiện

- Phát hành token với `exp` đúng bằng thời điểm phát hành cộng 1800 giây.
- Dùng thời gian xác minh có thể điều khiển trong test để xác minh token còn hạn ngay trước `exp` được chấp nhận.
- Xác minh token tại `exp` và ngay sau `exp` bị từ chối khi dung sai bằng 0.
- Kiểm tra Login Response vẫn trả `ExpiresIn = 1800`; không để dung sai làm thay đổi claim `exp`.
Kiểm thử trước, tại và sau thời điểm hết hạn là yêu cầu đã được chấp nhận tại ADR-032.

## 4. Xoay vòng và xử lý khi Signing Key bị lộ

MVP hiện không có Refresh Token, blacklist/revoke hoặc cơ chế nhiều Signing Key. Vì vậy, với thiết kế một khóa đang hoạt động, thay khóa đồng nghĩa token được ký bằng khóa cũ không còn xác minh được khi Backend chuyển sang khóa mới.

### Các phương án

| Phương án | Ưu điểm | Nhược điểm |
|---|---|---|
| Thay khóa ngay, chỉ chấp nhận khóa mới | Cắt nhanh khả năng dùng khóa bị lộ; đơn giản, không cần blacklist hay nhiều key. | Tất cả Access Token cũ bị từ chối trước `exp`; mọi nhân viên phải đăng nhập lại. |
| Chuyển tiếp xác minh khóa cũ trong thời gian token cũ còn hạn | Ít gián đoạn cho người dùng. | Cần xác minh bằng nhiều key/định danh key và quản lý thời điểm ngừng tin khóa cũ; đây là cơ chế nhiều khóa chưa được chấp nhận và làm tăng phạm vi MVP. |
| Không xoay khóa và chờ token 30 phút tự hết hạn | Tránh gián đoạn tức thời trong tình huống không có sự cố. | Không phù hợp khi khóa đã lộ: kẻ có khóa có thể tiếp tục ký token mới cho đến khi khóa bị thay. |

### Quyết định đã chấp nhận – ADR-033

1. Khi Signing Key bị lộ, thay khóa ngay và triển khai cấu hình mới trên Backend.
2. Mỗi lần xoay vòng, Backend chuyển ngay sang khóa mới và chỉ xác minh bằng khóa hiện tại; không hỗ trợ xác minh chuyển tiếp bằng khóa cũ.
3. Tất cả Access Token ký bằng khóa cũ mất hiệu lực, kể cả token chưa hết hạn; mọi nhân viên phải đăng nhập lại.
4. Không triển khai multi-key, blacklist hoặc Refresh Token trong MVP.

Với xoay vòng định kỳ, token cũ cũng mất hiệu lực tại thời điểm chuyển khóa. Có thể lên lịch và thông báo trước để nhân viên chủ động đăng nhập lại; không có giai đoạn tin cậy song song trong MVP.

### Tác động đến ADR-021, ADR-022 và ADR-023

- **ADR-021:** khi tài khoản bị vô hiệu hóa trong vận hành bình thường, token đã cấp vẫn được chấp nhận đến `exp`. ADR-033 bổ sung trường hợp thay Signing Key làm toàn bộ token ký bằng key cũ không còn xác minh được; đây không phải thu hồi riêng token theo tài khoản.
- **ADR-022:** token mới vẫn có thời hạn 30 phút và `ExpiresIn` vẫn là 1800 giây. Token cũ sau đổi key bị từ chối trước hạn; điều này không thay đổi thời hạn token được phát hành mà thay đổi khả năng xác minh chữ ký.
- **ADR-023:** logout vẫn chỉ xóa token trên Frontend; không gọi revoke API. Sau khi đổi key, token cũ còn lưu trong sessionStorage không còn được Backend chấp nhận; người dùng đăng nhập lại. Không có blacklist hoặc Refresh Token.

## Tóm tắt các quyết định đã chấp nhận

| Chủ đề | Quyết định | Trạng thái |
|---|---|---|
| Tên cấu hình | `Jwt:SigningKey`; Development User Secrets; Production Environment Variable `Jwt__SigningKey`. | Đã chấp nhận – ADR-030 |
| Signing Key | CSPRNG, tối thiểu 32 byte; Base64; decode và fail-fast nếu thiếu, Base64 sai hoặc dưới 32 byte. Không log key, không tạo secret mẫu. | Đã chấp nhận – ADR-031 |
| Clock skew | `TimeSpan.Zero`; không dung sai sau `exp`; kiểm thử trước, tại và sau hạn. | Đã chấp nhận – ADR-032 |
| Xoay vòng/lộ khóa | Chuyển ngay sang key mới; chỉ xác minh bằng key hiện tại; mọi token cũ mất hiệu lực và nhân viên đăng nhập lại. Không multi-key, blacklist hoặc Refresh Token. | Đã chấp nhận – ADR-033 |
