#!/usr/bin/env bash
# Sends the IPN that VNPay would send for a paid order to your local application.
# Usage: HASH_SECRET=practice-secret ./send-ipn.sh <order id> <amount in VND>
set -euo pipefail

order_id=$1
amount=$2
url=${URL:-http://localhost:5000/payments/vnpay/ipn}

# VNPay signs the parameters sorted by name. Its amounts are multiplied by 100.
query="vnp_Amount=$((amount * 100))&vnp_BankCode=NCB&vnp_OrderInfo=Practice&vnp_ResponseCode=00&vnp_TmnCode=PRACTICE&vnp_TransactionNo=14000001&vnp_TransactionStatus=00&vnp_TxnRef=$order_id"
signature=$(printf %s "$query" | openssl dgst -sha512 -hmac "$HASH_SECRET" | sed 's/^.* //')

curl -sS "$url?$query&vnp_SecureHash=$signature"
echo
