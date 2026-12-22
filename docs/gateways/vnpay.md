# VNPay: spec notes (PAY v2.1.0)

Internal notes for implementing `VietPayments.VnPay`. This is a summary; it does not replace the official documentation.

## Sources and review date

Read on **2026-12-22**:

| Source | Used for |
|--------|----------|
| [thanh-toan-pay/pay.html](https://sandbox.vnpayment.vn/apis/docs/thanh-toan-pay/pay.html) | Payment URL, IPN, return URL, codes |
| [truy-van-hoan-tien/querydr&refund.html](https://sandbox.vnpayment.vn/apis/docs/truy-van-hoan-tien/querydr&refund.html) | Query and refund |
| [vnpay-demo](https://sandbox.vnpayment.vn/apis/vnpay-demo/) | Test cards |

## Endpoints

| | Sandbox | Production |
|-|---------|------------|
| Payment page (browser `GET`) | `https://sandbox.vnpayment.vn/paymentv2/vpcpay.html` | `https://pay.vnpay.vn/vpcpay.html` |
| Query and refund (`POST` JSON) | `https://sandbox.vnpayment.vn/merchant_webapi/api/transaction` | `https://merchant.vnpay.vn/merchant_webapi/api/transaction` |

> The public docs only list the sandbox URLs. The production hosts answer like the gateway does, but **confirm them with the URLs VNPay sends when the merchant goes live**.

Test credentials come by email after registering at <https://pay.vnpaytest.vn/dev-registration>. That email names the host `sandbox.vnpaytest.vn`; both hosts accepted the same credentials.

## Signing

HMAC-SHA512 with `HashSecret`, lowercase hex.

**Payment URL, IPN and return URL:** take the non-empty `vnp_*` parameters, sort by name (ordinal), URL-encode values (space becomes `+`), join as `key=value` with `&`. For callbacks, first remove `vnp_SecureHash` and `vnp_SecureHashType`.

**Query and refund:** raw values joined with `|`, in this order:

| Message | Fields |
|---------|--------|
| Query request | `RequestId, Version, Command, TmnCode, TxnRef, TransactionDate, CreateDate, IpAddr, OrderInfo` |
| Query response | `ResponseId, Command, ResponseCode, Message, TmnCode, TxnRef, Amount, BankCode, PayDate, TransactionNo, TransactionType, TransactionStatus, OrderInfo, PromotionCode, PromotionAmount` |
| Refund request | `RequestId, Version, Command, TmnCode, TransactionType, TxnRef, Amount, TransactionNo, TransactionDate, CreateBy, CreateDate, IpAddr, OrderInfo` |
| Refund response | `ResponseId, Command, ResponseCode, Message, TmnCode, TxnRef, Amount, BankCode, PayDate, TransactionNo, TransactionType, TransactionStatus, OrderInfo` |

(All names carry the `vnp_` prefix.) Responses with code `00` are verified before their fields are used.

## Create payment (`vnp_Command=pay`)

There is no API call: the merchant builds a signed URL and redirects the browser to it. A bad request only shows up on VNPay's error page (code `70` wrong signature, `71` website not approved).

- `vnp_Amount` = VND × 100.
- `vnp_CreateDate`, `vnp_ExpireDate`: `yyyyMMddHHmmss` in GMT+7. `vnp_ExpireDate` is mandatory.
- `vnp_TxnRef`: up to 100 characters, unique within a day.
- `vnp_OrderInfo`: up to 255 characters, Vietnamese **without diacritics** and without special characters.
- `vnp_IpAddr` (customer's IP) and `vnp_ReturnUrl` are mandatory.
- The **IPN URL is not a parameter**: it is registered with VNPay.
- The payment page needs cookies; clients without them land on an error page.

## IPN and return URL

Both are `GET` with the same signed fields. The IPN must be served over HTTPS and answered with JSON:

| `RspCode` | Meaning | VNPay |
|-----------|---------|-------|
| `00` | Recorded | stops |
| `02` | Order already confirmed | stops |
| `01` | Order not found | retries |
| `04` | Invalid amount | retries |
| `97` | Invalid signature | retries |
| `99` | Other error (or timeout) | retries |

Retries: up to 10 calls, 5 minutes apart. The return URL is **not** a source of truth.

A payment succeeded only when `vnp_ResponseCode` **and** `vnp_TransactionStatus` are both `00`.

| Codes | `PaymentStatus` |
|-------|-----------------|
| response `00` + status `00` | `Success` |
| response `24` | `Cancelled` |
| response `07`, or status `04` / `07` | `Unknown`: the customer was charged but the payment is suspicious or reversed, so a person must check |
| status `01` | `Pending` |
| response `09, 10, 11, 12, 13, 51, 65, 75, 79, 99`, or status `02` | `Failed` |
| anything else | `Unknown` |

## Query and refund

- Both need `vnp_TransactionDate`, the `vnp_CreateDate` of the original payment, so the application must store it (`CreatePaymentResult.CreatedAt`).
- Query: when `vnp_ResponseCode` is not `00` the request itself failed and the status is `Unknown`. `vnp_TransactionType` `01` is a payment, `02` a full refund, `03` a partial refund.
- Refund: `vnp_TransactionType` is `02` for a full refund and `03` for a partial one. `94` means a refund was already requested and is being processed. `99` does not prove that nothing was refunded, so it maps to `Unknown`.
- `vnp_RequestId`: up to 32 characters, unique within a day.

> The API answers HTTP 403 to requests **without a `User-Agent` header**, which `HttpClient` does not send by default.

> On 2026-12-22 the sandbox answered **every** query with `99 Unexpected error`, even for a paid order and even with a wrong signature. Query and refund follow the docs but have **not been confirmed against the live sandbox**.

## Test vectors

The docs show example URLs with signatures but do not publish the key. As for MoMo, the tests assert that the signature string matches the docs' example character for character, and take the expected signature from `openssl` with a fixed fake key.
