# MoMo: ghi chú spec (API v2 gateway)

Ghi chú nội bộ để triển khai `VietPayments.Momo`. Đây là tóm tắt, không thay thế tài liệu chính thức.

## Nguồn và ngày đối chiếu

| Nguồn | Ghi chú |
|-------|---------|
| developers.momo.vn (v3 docs) | Ngày 2026-12-14 site lỗi chứng chỉ TLS (cert của `*.mservice.com.vn`) và trả 403, không đọc trực tiếp được. Đã đọc bản Wayback Machine chụp ngày **2026-08-08** của các trang: `payment/api/wallet/onetime`, `payment/api/result-handling/notification`, `payment/api/result-handling/resultcode`, `payment/api/payment-api/query`, `payment/api/payment-api/refund`, `payment/api/other/signature`, `payment/onboarding/test-instructions`. |
| [momo-wallet/java](https://github.com/momo-wallet/java) | SDK Java chính thức (cập nhật 2024-10). Dùng để đối chiếu chuỗi ký tạo đơn, query, refund và endpoint. |
| [momo-wallet/payment](https://github.com/momo-wallet/payment) | Mẫu chính thức nhiều ngôn ngữ. Dùng để đối chiếu chuỗi ký IPN/redirect. |

> Khi developers.momo.vn truy cập lại được, cần đọc lại các trang trên để chắc không có thay đổi sau 2026-08-08.

## Endpoint

| Môi trường | Base URL |
|------------|----------|
| Sandbox | `https://test-payment.momo.vn/v2/gateway/api` |
| Production | `https://payment.momo.vn/v2/gateway/api` |

| API | Method + path |
|-----|---------------|
| Tạo đơn | `POST /create` |
| Truy vấn trạng thái | `POST /query` |
| Hoàn tiền | `POST /refund` |
| Truy vấn hoàn tiền | `POST /refund/query` |

- Body request/response là JSON.
- Timeout khi gọi API **tối thiểu 30 giây**.

## Ký dữ liệu

- HMAC-SHA256, key là `secretKey`, dữ liệu mã hóa UTF-8, kết quả hex **chữ thường**.
- Chuỗi ký là `key=value` nối bằng `&`, key xếp a→z theo **danh sách cố định của từng API** (không phải mọi field trong body).
- Giá trị đưa vào chuỗi ký là giá trị thô, **không URL-encode**. Field rỗng vẫn phải có mặt (ví dụ `extraData=`, `description=`).
- `accessKey` có trong chuỗi ký nhưng **không** gửi trong body.

| API | Field trong chuỗi ký (đúng thứ tự) |
|-----|-------------------------------------|
| Tạo đơn | `accessKey, amount, extraData, ipnUrl, orderId, orderInfo, partnerCode, redirectUrl, requestId, requestType` |
| Truy vấn | `accessKey, orderId, partnerCode, requestId` |
| Hoàn tiền | `accessKey, amount, description, orderId, partnerCode, requestId, transId` |
| Truy vấn hoàn tiền | `accessKey, orderId, partnerCode, requestId` |
| IPN và redirect | `accessKey, amount, extraData, message, orderId, orderInfo, orderType, partnerCode, payType, requestId, responseTime, resultCode, transId` |

**Chữ ký trong response:** tài liệu có mẫu chuỗi ký cho response tạo đơn nhưng mẫu bị lỗi gõ (`payUrl=&payUrl`), ví dụ response không có `signature`, và SDK Java không kiểm tra chữ ký response. Quyết định: **không bắt buộc** kiểm tra chữ ký response của các API gọi đi (kênh đã là HTTPS tới MoMo).

## Tạo đơn (`/create`, `requestType=captureWallet`)

Field gửi đi chính:

| Field | Kiểu | Ghi chú |
|-------|------|---------|
| `partnerCode` | string(50) | |
| `requestId` | string(50) | Duy nhất mỗi request; MoMo dùng để chống xử lý trùng |
| `amount` | long | 1.000 – 50.000.000 VND |
| `orderId` | string(200) | Regex `^[0-9a-zA-Z]([-_.]*[0-9a-zA-Z]+)*$` |
| `orderInfo` | string(255) | |
| `redirectUrl` | string | WebLink hoặc AppLink |
| `ipnUrl` | string | Chỉ chứa path, không ký tự đặc biệt/unicode/khoảng trắng trong tham số |
| `requestType` | string | `captureWallet` |
| `extraData` | string(1000) | Base64 của JSON, mặc định `""` |
| `lang` | string | `vi` hoặc `en` |
| `signature` | string | |

Tùy chọn: `subPartnerCode`, `storeName`, `storeId`, `orderGroupId`, `items` (tối đa 50), `deliveryInfo`, `userInfo`, `referenceId`, `autoCapture`.

Response: `partnerCode, requestId, orderId, amount, responseTime, message, resultCode, payUrl, deeplink, qrCodeUrl, deeplinkMiniApp, userFee`.
`qrCodeUrl` là **dữ liệu** để tự sinh QR, không phải link ảnh. Ở production phải xin quyền mới có `qrCodeUrl`, `deeplink`, `deeplinkMiniApp`.

## IPN và redirect

- IPN: MoMo `POST` tới `ipnUrl`, `Content-Type: application/json`.
- Merchant phải trả **HTTP 204** trong vòng **15 giây**.
- Redirect: `GET redirectUrl?{params}`, cùng bộ field và cùng chuỗi ký với IPN. Redirect **không** phải nguồn sự thật.
- Trong JSON của IPN, `amount`, `transId`, `responseTime`, `resultCode` là **số**. Khi dựng chuỗi ký phải dùng đúng dạng text của số (không thêm `.0`, không định dạng hàng nghìn).
- Field **không nằm trong chuỗi ký** nên **không được tin**: `partnerUserId`, `storeId`, `paymentOption`, `userFee`, `promotionInfo`.
- Sau khi chữ ký đúng, ứng dụng vẫn phải đối chiếu `partnerCode`, `orderId`, `amount` với DB của mình.

## Truy vấn (`/query`)

Request: `partnerCode, requestId, orderId, lang, signature`.
Response: `partnerCode, requestId, orderId, extraData, amount, transId, payType, resultCode, refundTrans, message, responseTime, paymentOption, promotionInfo`.

## Hoàn tiền (`/refund`, `/refund/query`)

- Hoàn một phần hoặc toàn bộ.
- `orderId` của lệnh hoàn là mã **mới**, phải khác `orderId` của giao dịch gốc. Giao dịch gốc xác định bằng `transId`.
- `amount`: tối thiểu 1.000 VND (10.000 VND nếu trả bằng thẻ ATM nội địa); tối đa 50.000.000 VND (30.000.000 VND với Tokenization).
- Request: `partnerCode, orderId, requestId, amount, transId, lang, description, transGroup?, signature`.
- Response: `partnerCode, orderId, requestId, amount, transId, resultCode, message, responseTime, transGroup?`.
- `/refund/query` nhận `orderId` của **lệnh hoàn**, trả `refundTrans` (danh sách lệnh hoàn kèm `amount`, `resultCode`, `transId`, `createdTime`).
- `transGroup` chỉ dùng cho Buy Now Pay Later: chưa hỗ trợ.

## resultCode và trạng thái chuẩn hóa

Đề xuất quy đổi sang `PaymentStatus` (luôn giữ mã gốc trong `ProviderCode`):

| resultCode | Ý nghĩa (tóm tắt) | `PaymentStatus` |
|------------|-------------------|-----------------|
| `0` | Thành công | `Success` |
| `9000` | Đã ủy quyền; tài liệu nói thanh toán 1 bước thì coi là thành công | `Success` |
| `1000` | Đã khởi tạo, chờ người dùng xác nhận | `Pending` |
| `7000`, `7002` | Đang xử lý | `Pending` |
| `1003` | Bị hủy sau khi đã ủy quyền | `Cancelled` |
| `1006` | Người dùng từ chối xác nhận | `Cancelled` |
| `1017` | Merchant hủy | `Cancelled` |
| `1001, 1002, 1004, 1005, 1007, 1026, 4001, 4002, 4100, 98, 99` | Thất bại (final) | `Failed` |
| Mã khác | Chưa biết | `Unknown` |

Mã `10–47` (bảo trì, sai định dạng, xác thực merchant lỗi, trùng `requestId`/`orderId`, số tiền không hợp lệ...) là **lỗi của request**, không phải trạng thái giao dịch. Mã `1080, 1081, 1088` là lỗi hoàn tiền.

Request trả mã không phải "final" có thể gửi lại; mã "final" thì MoMo xử lý idempotent theo `requestId`.

## Test vector

Tài liệu có chữ ký mẫu cho tạo đơn, IPN, query, refund, refund query, nhưng **không công bố key** đã dùng. Đã thử cả 3 cặp key sandbox công bố trong repo GitHub chính thức của MoMo: không cặp nào tái tạo được chữ ký mẫu.

Cách làm thay thế (ghi trong CLAUDE.md):
1. Dùng đúng input của ví dụ trong tài liệu để dựng chuỗi ký; assert chuỗi ký khớp từng ký tự với mẫu trong bảng trên.
2. Chữ ký kỳ vọng tính bằng công cụ độc lập với một key giả cố định, ví dụ:
   ```bash
   printf '%s' "$RAW" | openssl dgst -sha256 -hmac "$KEY" | awk '{print $2}'
   ```
3. Không dùng key sandbox thật hay key trong repo MoMo làm key test.
