# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed
- MoMo: refund ids must have 1 to 50 characters. Unclear refund results (codes `40`, `41`, `43`, `99` and unlisted ones) are now `Unknown` instead of `Failed`.
- AspNetCore: `MapPaymentNotification` logs `Unknown` results as warnings.

### Fixed
- MoMo: retrying a refund with the same `RefundId` sends the same `requestId`, so MoMo returns the first result instead of a duplicate error.
- MoMo: `MomoOptions.RedirectUrl` accepts app links.
- VNPay: a callback's `ProviderCode` is the transaction status when the response code is `00`, as in query and refund results.

## [0.1.0-alpha.1] - 2026-12-22

### Added
- Solution scaffold: `VietPayments.Core`, `.Momo`, `.ZaloPay`, `.VnPay`, `.AspNetCore`, test projects and sample web app.
- CI on pull requests to `main`; CD publishing NuGet packages on push to `main`.
- Core: `IPaymentGateway`, normalized `PaymentStatus`, request/result models, `PaymentGatewayException`.
- Core: `PaymentSignature` helpers for HMAC-SHA256/512 and constant-time signature comparison.
- MoMo: API v2 wire models and signature strings for create, query, refund and IPN (internal; no public API yet).
- Core: `PaymentEnvironment` (`Sandbox`, `Production`).
- MoMo: `MomoOptions` with startup validation, and `IMomoClient` implementing `IPaymentGateway` (create, query, refund, callback verification).
- MoMo: `services.AddMomo(...)` registers a typed HTTP client, resolvable as `IMomoClient` or `IPaymentGateway`, with options validated at startup.
- AspNetCore: `PaymentCallbackReader` and `MapPaymentNotification`, an IPN endpoint that verifies the signature, checks order id and amount through `IPaymentNotificationHandler`, and skips orders that are already completed.
- VNPay: `AddVnPay(...)` and `IVnPayClient` for PAY v2.1.0: signed payment URL, callback verification, query and refund. The sandbox query API was failing when this was written, so query and refund are only covered by unit tests.
- AspNetCore: `MapPaymentNotification` supports VNPay: `GET` notifications answered with `RspCode` JSON.

### Changed
- Core: `IPaymentGateway.QueryAsync` takes a `QueryPaymentRequest` instead of an order id, so gateways that also need the creation time (VNPay) fit the shared interface.
- Core: optional `CreatePaymentResult.CreatedAt`, `RefundRequest.PaymentCreatedAt` and `RefundRequest.PaymentAmount`, for gateways that need them to query or refund. MoMo ignores them.
