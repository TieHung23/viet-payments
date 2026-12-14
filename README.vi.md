# VietPayments

[English](README.md) | **Tiếng Việt**

> **Không chính thức (Unofficial).** Dự án này không liên kết, không được bảo trợ hay hỗ trợ bởi MoMo, ZaloPay, VNPay hay bất kỳ nhà cung cấp thanh toán nào. Mọi thương hiệu thuộc về chủ sở hữu tương ứng.

Bộ thư viện .NET để tích hợp các cổng thanh toán Việt Nam qua một interface chung, giúp ứng dụng đổi hoặc thêm cổng mà không phải viết lại code nghiệp vụ.

**Trạng thái:** đang phát triển giai đoạn đầu. Chưa có package nào sẵn sàng cho production.

## Các package

| Package | Mô tả |
|---------|-------|
| `VietPayments.Core` | Abstraction dùng chung (`IPaymentGateway`), model, helper ký, lỗi |
| `VietPayments.Momo` | MoMo API v2 |
| `VietPayments.ZaloPay` | ZaloPay API v2 |
| `VietPayments.VnPay` | VNPay v2.1.0 |
| `VietPayments.AspNetCore` | Tích hợp dependency injection và helper xử lý callback cho ASP.NET Core |

Hỗ trợ `net8.0` và `net10.0`.

## Lưu ý bảo mật

- **Return URL không phải nguồn sự thật.** Redirect của trình duyệt sau khi thanh toán có thể bị giả mạo hoặc không bao giờ tới. Chỉ tin callback/IPN đã xác thực chữ ký, hoặc kết quả từ API truy vấn của cổng thanh toán.
- Luôn đối chiếu **số tiền** và **mã đơn** trong callback với dữ liệu trong database của bạn.
- Callback/IPN có thể được gửi nhiều lần. Hãy xử lý idempotent: đơn đã thanh toán thì xác nhận lại, không cập nhật lần nữa.
- Không commit thông tin xác thực của cổng thanh toán. Dùng `dotnet user-secrets` hoặc biến môi trường.

## Build

```bash
dotnet build
dotnet test --filter-not-trait "Category=Integration"
```

## Giấy phép

[MIT](LICENSE)
