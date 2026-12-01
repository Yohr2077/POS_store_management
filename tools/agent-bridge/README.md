# BaoMart Agent Bridge

## Mục đích

Agent Bridge là công cụ độc lập dự kiến hỗ trợ điều phối tác vụ agent cho dự án BaoMart. Cấu trúc này dành riêng cho công cụ, không thêm `package.json` ở thư mục gốc repository.

## Trách nhiệm các thư mục

- `src/core/`: logic điều phối Agent Bridge.
- `src/protocol/`: quy ước trao đổi Task và Report.
- `src/adapters/`: tích hợp các dịch vụ ngoài, ví dụ OpenAI và GitHub.
- `src/storage/`: quản lý trạng thái và dữ liệu cục bộ.
- `src/cli/`: các lệnh chạy Agent Bridge.
- `tests/`: kiểm thử cho công cụ.
- `docs/`: tài liệu thiết kế riêng của Agent Bridge.

## Phạm vi hiện tại

Hiện chỉ có cấu trúc thư mục và tài liệu khởi đầu. Chưa có mã nguồn, giao thức được triển khai, tích hợp dịch vụ, lưu trữ, CLI, kiểm thử hay cấu hình package. Các tích hợp và hành vi cụ thể sẽ được xác định ở các bước tiếp theo.
