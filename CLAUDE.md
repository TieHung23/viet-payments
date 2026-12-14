# CLAUDE.md

Hướng dẫn cho Claude khi làm việc trong repository này.

## Tổng quan dự án

**VietPayments** là bộ thư viện .NET (không chính thức) để tích hợp các cổng thanh toán Việt Nam: **MoMo**, **ZaloPay**, **VNPay**. Các cổng dùng chung một interface, nên ứng dụng có thể đổi hoặc thêm cổng mà không phải viết lại code nghiệp vụ.

Mục tiêu:
- Tạo link thanh toán (PayUrl / QR / deeplink) chỉ với một lời gọi.
- Ký và xác thực chữ ký **đúng tuyệt đối**. Đây là giá trị cốt lõi của thư viện.
- Xác thực callback/IPN an toàn, xử lý được việc gửi lặp.
- Hỗ trợ truy vấn trạng thái giao dịch và hoàn tiền (refund).
- Dễ cấu hình qua DI của ASP.NET Core.

Thứ tự triển khai: **MoMo → ZaloPay → VNPay**. VNPay đã có thư viện cộng đồng nên làm sau cùng.

> Đây là thư viện **không chính thức**. Không dùng logo hay tên thương hiệu theo cách khiến người dùng tưởng là SDK chính thức. README phải ghi rõ "Unofficial".

## Cấu trúc solution

```
VietPayments.sln
Directory.Build.props          # cấu hình chung: TFM, nullable, warnings, package metadata
Directory.Packages.props       # Central Package Management
src/
  VietPayments.Core/           # abstractions, models chung, helper ký/so sánh, lỗi
  VietPayments.Momo/
  VietPayments.ZaloPay/
  VietPayments.VnPay/
  VietPayments.AspNetCore/     # extension DI, helper đọc callback từ HttpRequest
tests/
  VietPayments.Core.Tests/
  VietPayments.Momo.Tests/
  VietPayments.ZaloPay.Tests/
  VietPayments.VnPay.Tests/
  VietPayments.IntegrationTests/   # gọi sandbox thật, chỉ chạy khi có biến môi trường
samples/
  VietPayments.Sample.Web/     # ASP.NET Core minimal API demo đủ luồng: tạo đơn → redirect → IPN
```

Mỗi cổng là **một package NuGet riêng**, chỉ phụ thuộc `VietPayments.Core`. Package `Core` không được phụ thuộc ASP.NET Core.

## Lệnh thường dùng

```bash
dotnet build
dotnet test --filter-not-trait "Category=Integration"   # chỉ unit test, không gọi mạng
dotnet test --filter-trait "Category=Integration"       # cần biến môi trường sandbox
dotnet pack -c Release -o ./artifacts
dotnet format --verify-no-changes
```

## Quy ước kỹ thuật

- **Target**: `net8.0;net10.0` (hai bản LTS). Chỉ thêm `netstandard2.0` khi có nhu cầu thật, và khi đó phải polyfill `CryptographicOperations.FixedTimeEquals`.
- Bật `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`, `<IsAotCompatible>true</IsAotCompatible>`.
- **JSON**: chỉ dùng `System.Text.Json` kèm source generator (`JsonSerializerContext`). Không dùng Newtonsoft, không dùng reflection-based serialization.
- **HTTP**: typed client qua `IHttpClientFactory`. Không tự `new HttpClient()`.
- **Async**: mọi API I/O là `async`, nhận `CancellationToken` làm tham số cuối, gọi `ConfigureAwait(false)` trong code thư viện.
- **Tiền**: dùng `long` (đơn vị VND, không có phần thập phân). Không dùng `decimal`/`double` cho số tiền gửi đi. Riêng VNPay yêu cầu nhân 100 khi gửi; việc này xử lý bên trong package VNPay, người dùng luôn truyền số tiền thật.
- **Thời gian**: múi giờ GMT+7 xử lý tường minh, không phụ thuộc múi giờ máy chủ. Inject `TimeProvider` để test được.
- **Cấu hình**: mỗi cổng có một class `XxxOptions`, validate bằng `IValidateOptions<T>` lúc khởi động (ValidateOnStart). Có enum `Environment { Sandbox, Production }` để chọn endpoint.
- Public API phải có XML doc comment, viết bằng tiếng Anh. Comment nội bộ có thể dùng tiếng Việt.
- Không thêm dependency ngoài `Microsoft.Extensions.*` nếu chưa thảo luận.

## Abstraction chung (Core)

```csharp
public interface IPaymentGateway
{
    string Name { get; }  // "momo", "zalopay", "vnpay"
    Task<CreatePaymentResult> CreatePaymentAsync(CreatePaymentRequest request, CancellationToken ct = default);
    Task<PaymentStatusResult> QueryAsync(string orderId, CancellationToken ct = default);
    Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken ct = default);
    CallbackVerificationResult VerifyCallback(IReadOnlyDictionary<string, string> data);
}
```

- `CreatePaymentResult` chứa `PayUrl`, `QrCodeUrl?`, `DeepLink?`, `RawResponse`.
- Trạng thái chuẩn hóa thành enum `PaymentStatus { Pending, Success, Failed, Cancelled, Refunded, Unknown }`. Luôn giữ mã lỗi gốc của cổng trong `ProviderCode` / `ProviderMessage`.
- Mỗi cổng còn expose client riêng (`IMomoClient`, ...) cho các tính năng đặc thù mà interface chung không bao phủ.
- Lỗi: ném `PaymentGatewayException` (có `Gateway`, `ProviderCode`) cho lỗi giao tiếp hoặc lỗi cấu hình. Lỗi nghiệp vụ như giao dịch thất bại thì trả về qua kết quả, **không ném exception**.

## Ký dữ liệu: quy tắc theo từng cổng

> ⚠️ Mô tả dưới đây dùng để định hướng. **Luôn đối chiếu với tài liệu chính thức mới nhất** của từng cổng trước khi viết code, và cập nhật file này nếu có khác biệt. Mỗi thuật toán ký phải có test vector lấy từ tài liệu chính thức.

### MoMo (API v2, `/v2/gateway/api/*`)
> Chi tiết và nguồn đối chiếu: [docs/gateways/momo.md](docs/gateways/momo.md).
- HMAC-SHA256 với `secretKey`, kết quả là chuỗi hex chữ thường.
- `rawSignature` là chuỗi `key=value` nối bằng `&`, **theo đúng thứ tự alphabet cố định** của từng API, giá trị thô (không URL-encode):
  - Tạo đơn (`/create`): `accessKey, amount, extraData, ipnUrl, orderId, orderInfo, partnerCode, redirectUrl, requestId, requestType`
  - Truy vấn (`/query`) và truy vấn hoàn tiền (`/refund/query`): `accessKey, orderId, partnerCode, requestId`
  - Hoàn tiền (`/refund`): `accessKey, amount, description, orderId, partnerCode, requestId, transId`
  - IPN và redirect: `accessKey, amount, extraData, message, orderId, orderInfo, orderType, partnerCode, payType, requestId, responseTime, resultCode, transId`
- `extraData` là base64 của JSON, có thể rỗng nhưng vẫn phải có mặt trong chuỗi ký.
- IPN là `POST` JSON; trả lời bằng HTTP 204 trong vòng 15 giây. Field IPN không nằm trong chuỗi ký (`partnerUserId`, `storeId`, `paymentOption`, `userFee`, `promotionInfo`) thì không được tin.
- Lệnh hoàn tiền dùng `orderId` **mới**, giao dịch gốc xác định bằng `transId`.
- Không bắt buộc kiểm tra chữ ký response của API gọi đi (tài liệu không nhất quán, SDK chính thức cũng không kiểm tra).

### ZaloPay (API v2)
- Tạo đơn: `mac = HMAC-SHA256(key1, "app_id|app_trans_id|app_user|amount|app_time|embed_data|item")`.
- `app_trans_id` có dạng `yyMMdd_xxxx`, trong đó ngày tính theo GMT+7.
- Callback: body gồm `{ data, mac, type }`; xác thực bằng `mac == HMAC-SHA256(key2, data)`. **key2 chỉ dùng cho callback.**
- Phản hồi callback là JSON `return_code` / `return_message` (xem tài liệu để biết ý nghĩa từng mã: thành công, trùng, yêu cầu gọi lại).

### VNPay (v2.1.0)
- Gom các tham số `vnp_*`, **sắp xếp key tăng dần**, URL-encode giá trị **theo đúng kiểu VNPay yêu cầu** (khoảng trắng thành `+`), rồi ký HMAC-SHA512 với `HashSecret`.
- Khi xác thực callback/IPN, loại `vnp_SecureHash` và `vnp_SecureHashType` ra trước khi tính lại chữ ký.
- `vnp_Amount` = số tiền × 100. `vnp_CreateDate` / `vnp_ExpireDate` có dạng `yyyyMMddHHmmss`, theo GMT+7.
- IPN phản hồi JSON `{ "RspCode": "...", "Message": "..." }` theo bảng mã trong tài liệu (thành công, không tìm thấy đơn, đơn đã xác nhận, sai số tiền, sai chữ ký...).

## Quy tắc bảo mật (bắt buộc)

1. So sánh chữ ký **chỉ** bằng `CryptographicOperations.FixedTimeEquals`. Không dùng `==` hay `string.Equals`.
2. Callback/IPN: xác thực chữ ký **trước** khi đọc hoặc tin bất kỳ field nào khác.
3. Helper xử lý IPN phải bắt buộc ứng dụng kiểm tra lại **số tiền** và **mã đơn** với dữ liệu trong DB của họ. Thư viện cung cấp hook để kiểm tra, không tự cho qua.
4. **Idempotency**: IPN có thể bị gửi nhiều lần. Tài liệu và sample phải hướng dẫn xử lý trùng: đơn đã thành công thì trả mã "đã xác nhận", không cập nhật lần nữa.
5. Không bao giờ log `secretKey`, `key1`, `key2`, `HashSecret`, hay chữ ký đầy đủ. Log `orderId`, `requestId`, mã kết quả. Chỉ log raw body ở mức Debug, và phải mask field nhạy cảm.
6. Return URL (redirect của trình duyệt) **không phải** nguồn sự thật về trạng thái thanh toán. Chỉ IPN/callback đã xác thực chữ ký, hoặc API query, mới đáng tin. Ghi rõ điều này trong README và sample.
7. Không commit credential sandbox thật. Dùng `dotnet user-secrets` hoặc biến môi trường. `.gitignore` phải chặn `appsettings.*.local.json` và `.env`.

## Kiểm thử

- Framework: xUnit v3 chạy trên Microsoft.Testing.Platform (bật trong `global.json`), assertion dùng **Shouldly** (không dùng FluentAssertions vì v8 đổi sang license thương mại). Filter dùng cú pháp xUnit v3: `--filter-trait` / `--filter-not-trait`.
- **Test vector**: với mỗi cổng, lấy ví dụ request và chữ ký từ tài liệu chính thức, rồi assert chữ ký sinh ra khớp từng ký tự.
  - Nếu tài liệu không công bố key đã dùng cho chữ ký mẫu (trường hợp MoMo): dùng đúng input ví dụ của tài liệu, assert **chuỗi ký** khớp từng ký tự với mẫu chuỗi ký trong tài liệu, và lấy chữ ký kỳ vọng từ công cụ độc lập (`openssl dgst -sha256 -hmac`) với một key giả cố định. Ghi lệnh đã dùng vào comment của test.
  - Không dùng key sandbox thật hay key công bố trong repo của cổng làm key test.
- Test cả trường hợp âm: chữ ký sai, thiếu field, sai thứ tự, số tiền bị sửa, chuỗi Unicode tiếng Việt có dấu trong `orderInfo`.
- Unit test **không gọi mạng**. Mock HTTP bằng `HttpMessageHandler` giả.
- Integration test gắn `[Trait("Category", "Integration")]` và tự skip (`Assert.SkipWhen`) khi thiếu biến môi trường (`VIETPAYMENTS_MOMO_PARTNER_CODE`, ...).
- Dùng `FakeTimeProvider` cho mọi logic liên quan thời gian và mã giao dịch.

## Quy tắc Git & phát hành

- `main` là nhánh chính. **Không push thẳng vào `main`**: mọi thay đổi đi qua PR.
- Tạo nhánh từ `main` theo loại thay đổi: `feat/…`, `fix/…`, `test/…`, `docs/…`, `chore/…`, `ci/…`, `build/…` (ví dụ `feat/momo-create-payment`).
- **Commit nhỏ, mỗi commit một thay đổi logic.** Không gộp nhiều tính năng hay nhiều loại thay đổi (code + CI + docs) vào một commit. PR cũng chỉ chứa một tính năng.
- Message commit và tiêu đề PR theo Conventional Commits (`feat(momo): ...`, `fix(vnpay): ...`, `test(zalopay): ...`, `ci: ...`).
- PR vào `main` chạy **CI** (`.github/workflows/ci.yml`): build, unit test (bỏ Integration), `dotnet format --verify-no-changes`. CI xanh mới được merge. Dùng **squash merge**.
- Merge vào `main` chạy **CD** (`.github/workflows/cd.yml`): build, test, pack, push lên NuGet với `--skip-duplicate`.
- **Phát hành bản mới**: trong PR, tăng `<Version>` ở `Directory.Build.props` (SemVer, prerelease dạng `0.x.y-alpha.n`) và ghi `CHANGELOG.md`. Không tăng version thì CD không phát hành gì mới.
- API key NuGet chỉ nằm trong GitHub Secret `NUGET_API_KEY`. Chưa có secret thì CD bỏ qua bước push.
- Repo hiện để **private** trong giai đoạn dev; chỉ chuyển public khi chủ repo yêu cầu.

## Cách làm việc với Claude

- Trước khi viết code cho một cổng mới, đọc tài liệu chính thức của cổng đó và tóm tắt endpoint, field, chuỗi ký. Nếu tài liệu khác với mô tả trong file này, báo lại.
- Thứ tự cho mỗi tính năng: model → hàm ký + test vector → client gọi HTTP → tích hợp DI → sample.
- Mỗi thay đổi phải qua `dotnet build` và `dotnet test`, không còn warning.
- Không tự ý đổi public API của `Core` khi đã có package phụ thuộc. Nếu cần đổi, đề xuất trước và ghi vào `CHANGELOG.md`.
- Commit theo Conventional Commits (`feat(momo): ...`, `fix(vnpay): ...`, `test(zalopay): ...`).

## Tài liệu tham khảo

- MoMo: https://developers.momo.vn
- ZaloPay: https://docs.zalopay.vn
- VNPay: https://sandbox.vnpayment.vn/apis/docs/
- Thư viện tham khảo cách thiết kế: payOS .NET (NuGet `payOS`), `VNPAY.NET`, `VNPay.NetCore`
