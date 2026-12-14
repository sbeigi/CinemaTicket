<div dir="rtl" lang="fa">

# فاز ۴: پرداخت، ابهام و تاب‌آوری درگاه

این راهنما مسیر پیاده‌سازی فعلی را در شاخهٔ فاز ۴ شرح می‌دهد. <span dir="ltr">Payments</span> یک تمرین مهندسی برای هویت عملیات خارجی، بازیابی و سازگاری توزیع‌شده است؛ این کد درگاه بانکی واقعی یا تضمین‌های <span dir="ltr">production</span> ارائه نمی‌کند. قیمت ثابت آزمایشی <span dir="ltr">`1000`</span> <span dir="ltr">minor units</span> برای <span dir="ltr">`USD`</span> (معادل ۱۰ دلار آزمایشی) و هویت <span dir="ltr">actor</span> از <span dir="ltr">`X-Actor-Id`</span> است؛ <span dir="ltr">header</span> هویت احراز‌شده نیست. هیچ پول واقعی جابه‌جا نمی‌شود.

## نقشهٔ کد

- <span dir="ltr">Domain</span> و قراردادهای مرزی: <span dir="ltr">`src/Modules/Payments/Payments.Domain/PaymentIntent.cs`</span> و <span dir="ltr">`Payments.Contracts/PaymentCapturedV1.cs`</span>.
- <span dir="ltr">Admission</span> و <span dir="ltr">query</span>ها: <span dir="ltr">`Payments.Application/PaymentRequests.cs`</span>؛ <span dir="ltr">endpoint</span>ها در <span dir="ltr">`Payments.Presentation/PaymentEndpoints.cs`</span>.
- جداول و <span dir="ltr">invariant</span>های <span dir="ltr">relational</span>: <span dir="ltr">`Payments.Infrastructure/PaymentsDbContext.cs`</span>؛ <span dir="ltr">migration</span> در <span dir="ltr">`Payments.Infrastructure/Persistence/Migrations/20261212202331_InitialPayments.cs`</span>.
- <span dir="ltr">Claim</span>، <span dir="ltr">lease</span>، <span dir="ltr">operation ID</span>، <span dir="ltr">complete</span> و <span dir="ltr">Outbox</span>: <span dir="ltr">`Payments.Infrastructure/PaymentStore.cs`</span>.
- سه <span dir="ltr">simulator</span> و <span dir="ltr">ledger</span> مستقل آن‌ها: <span dir="ltr">`Payments.Infrastructure/SimulatedGateways.cs`</span>.
- <span dir="ltr">Worker</span>، <span dir="ltr">timeout</span>، <span dir="ltr">backoff</span> و <span dir="ltr">circuit breaker</span>: <span dir="ltr">`Payments.Infrastructure/PaymentReconciliationWorker.cs`</span>.
- <span dir="ltr">Notification</span>های <span dir="ltr">simulator</span>: <span dir="ltr">`Payments.Infrastructure/GatewayWebhook.cs`</span>؛ <span dir="ltr">capture consumer</span> و <span dir="ltr">booking resolution</span> در <span dir="ltr">`PaymentCapturedConsumer.cs`</span>, <span dir="ltr">`PaymentBookingResolution.cs`</span>, <span dir="ltr">`Payments.Application/ResolveCapturedPayment.cs`</span>.
- <span dir="ltr">Booking adapter</span>: <span dir="ltr">`src/Modules/Booking/Booking.Infrastructure/ReservationPaymentWindowReader.cs`</span> و <span dir="ltr">`BookingStore.cs`</span>; قرارداد در <span dir="ltr">`Booking.Contracts/ReservationConfirmation.cs`</span>.
- <span dir="ltr">Queue</span> و <span dir="ltr">Outbox routing</span>: <span dir="ltr">`src/Hosts/CinemaTicket.Api/MessagingRegistration.cs`</span>.

## <span dir="ltr">State</span>، هویت و قواعد

سه شناسه معنای متفاوت دارند: <span dir="ltr">`PaymentId`</span> <span dir="ltr">intent</span> پایدار برای یک <span dir="ltr">reservation</span>؛ <span dir="ltr">`PaymentAttemptId`</span> تلاش در یک <span dir="ltr">gateway</span>؛ <span dir="ltr">`ProviderOperationId`</span> کلید پایدار اثر خارجی همان <span dir="ltr">gateway</span>. <span dir="ltr">Retry</span> در همان <span dir="ltr">gateway</span> همان <span dir="ltr">operation ID</span> را بازاستفاده می‌کند. تعویض <span dir="ltr">gateway</span> فقط پس از <span dir="ltr">`PermanentlyUnavailable`</span> قطعی در سطح <span dir="ltr">operation</span> مجاز است؛ <span dir="ltr">`Unknown`</span> هرگز به‌تنهایی <span dir="ltr">decline</span> یا مجوز <span dir="ltr">failover</span> نیست.

<div dir="ltr" align="left">

```mermaid
stateDiagram-v2
    [*] --> Pending: intent و job ثبت
    Pending --> Unknown: timeout / نتیجهٔ نامعلوم
    Unknown --> Unknown: همان gateway + همان operation ID
    Pending --> Captured: پاسخ قطعی capture
    Unknown --> Captured: reconcile همان operation
    Pending --> Declined: پاسخ قطعی decline
    Unknown --> Declined: reconcile پاسخ قطعی decline
    Pending --> Pending: permanently unavailable و gateway بعدی
    Unknown --> Pending: فقط پس از نتیجهٔ قطعی no-charge
    Pending --> Unavailable: gatewayها تمام / پنجره تمام
    Unknown --> Unavailable: پنجره منقضی و simulator عملیات را no-charge seal کند
```

</div>

<span dir="ltr">`Captured`</span>, <span dir="ltr">`Declined`</span>, <span dir="ltr">`Unavailable`</span> <span dir="ltr">terminal</span> هستند. <span dir="ltr">`PaymentJob`</span> از وضعیت <span dir="ltr">intent</span> جداست: <span dir="ltr">`NextRunAt`</span>, <span dir="ltr">`LeaseOwner`</span>, <span dir="ltr">`LeaseUntil`</span>, <span dir="ltr">`Fence`</span>, شمار <span dir="ltr">failure</span>، <span dir="ltr">capture message identity</span> و <span dir="ltr">`BookingDisposition`</span> را نگه می‌دارد. <span dir="ltr">Capture</span> ثبت‌شده <span dir="ltr">immutable</span> است؛ پاسخ <span dir="ltr">Booking</span> (<span dir="ltr">`Pending`</span>, <span dir="ltr">confirmed, late, conflicting, rejected</span>) در <span dir="ltr">job</span> جدا ثبت می‌شود تا <span dir="ltr">delivery</span> دیررس یا <span dir="ltr">retry</span> واقعیت <span dir="ltr">capture</span> را پاک نکند.

<span dir="ltr">`intents.reservation_id`</span> <span dir="ltr">unique</span> است؛ درخواست‌های تکراری یا هم‌زمان برای یک <span dir="ltr">reservation</span> به همان <span dir="ltr">intent</span> می‌رسند. مبلغ و <span dir="ltr">currency</span> از <span dir="ltr">validator</span> به <span dir="ltr">demo</span> ثابت محدودند. <span dir="ltr">Reader</span> در <span dir="ltr">Booking</span> مالکیت <span dir="ltr">actor</span>، وضعیت <span dir="ltr">Held</span> و <span dir="ltr">`expires_at_utc > clock_timestamp()`</span> را بررسی می‌کند. <span dir="ltr">Admission</span> ابتدا <span dir="ltr">intent</span> را با شرط زمان <span dir="ltr">DB</span> می‌نویسد و <span dir="ltr">job</span> را در <span dir="ltr">transaction</span> همان <span dir="ltr">DB</span> ثبت می‌کند. <span dir="ltr">POST admission</span> در <span dir="ltr">retry</span>، <span dir="ltr">DTO</span> پذیرش اصلی را از فیلدهای <span dir="ltr">immutable intent</span> بازسازی می‌کند: همان <span dir="ltr">`PaymentId`</span>, <span dir="ltr">`ReservationId`</span>, مبلغ و <span dir="ltr">currency</span>، با <span dir="ltr">`PaymentStatus.Pending`</span> و <span dir="ltr">`BookingDisposition.Pending`</span>. این پاسخ <span dir="ltr">replay</span> وضعیت <span dir="ltr">mutable</span> امروز را ادعا نمی‌کند؛ <span dir="ltr">`GET /api/v1/payments/{id}`</span> برای مشاهدهٔ وضعیت جاری است.

## مسیر اصلی

<div dir="ltr" align="left">

```mermaid
sequenceDiagram
    actor Client
    participant API as Payments API
    participant B as Booking reader
    participant DB as Payments PostgreSQL
    participant W as Reconciliation worker
    participant G as Simulator + operation ledger
    participant O as Outbox relay / RabbitMQ
    participant C as Payment capture consumer
    participant BK as Booking confirmation

    Client->>API: POST /api/v1/payments/reservations/{id}, amount/currency
    API->>B: actor-owned open reservation?
    B-->>API: expiry time or not payable
    API->>DB: unique intent + job, commit
    API-->>Client: 202 + payment ID
    W->>DB: claim due job FOR UPDATE SKIP LOCKED; persist attempt/op ID + lease/fence
    W->>G: execute(gateway, operation ID, amount, currency), no DB tx held
    G->>G: simulator_operations insert-or-replay in separate transaction
    G-->>W: Captured / Declined / PermanentUnavailable / Unknown
    W->>DB: verify owner+fence+lease; save state, schedule retry or capture Outbox
    O->>C: PaymentCapturedV1 on dedicated durable queue
    C->>DB: validate recorded capture identity
    C->>BK: Confirm(reservation ID, payment ID)
    BK-->>C: Confirmed / Expired / conflicting
    C->>DB: save disposition + receipt + resolution Outbox
```

</div>

<span dir="ltr">Capture event</span> و تغییر <span dir="ltr">intent</span> به <span dir="ltr">`Captured`</span> در یک <span dir="ltr">transaction Payments commit</span> می‌شوند. <span dir="ltr">Outbox</span> ارسال را <span dir="ltr">at-least-once</span> می‌کند، نه <span dir="ltr">exactly-once</span>. <span dir="ltr">Payment consumer queue</span> مجزا دارد؛ این <span dir="ltr">fan-out</span> را از <span dir="ltr">queue</span> با <span dir="ltr">competing consumers</span> جدا می‌کند. <span dir="ltr">Queue</span> قدیمی <span dir="ltr">reservation inspection</span> برای پیام‌های <span dir="ltr">Phase 3</span> سیاست <span dir="ltr">replay/retention</span> عملیاتی کامل ندارد؛ <span dir="ltr">routing</span> تازه نباید آن پیام‌های <span dir="ltr">pending</span> را بی‌صدا رها کند.

## <span dir="ltr">Transaction</span>ها و <span dir="ltr">SQL</span>های مهم

<span dir="ltr">Admission</span> عمداً <span dir="ltr">cross-module FK</span> ندارد. <span dir="ltr">Booking quote</span> از <span dir="ltr">contract/reader</span> خوانده می‌شود، سپس <span dir="ltr">Payments</span> مالک دادهٔ خود است. <span dir="ltr">Constraint</span>های <span dir="ltr">migration</span> مرزهای مهم را تقویت می‌کنند:

<div dir="ltr" align="left">

```sql
CREATE UNIQUE INDEX ... ON payments.intents (reservation_id);
CREATE UNIQUE INDEX ... ON payments.attempts (payment_id, gateway_index);
CREATE UNIQUE INDEX ... ON payments.attempts (operation_id);
PRIMARY KEY (gateway_index, operation_id) -- simulator_operations
PRIMARY KEY (gateway_index, notification_id) -- simulator_webhook_inbox
```

</div>

نام دقیق <span dir="ltr">constraint</span>ها را <span dir="ltr">migration</span> و <span dir="ltr">model</span> تعیین می‌کنند؛ <span dir="ltr">snippet</span> بالا شکل منطقی است. <span dir="ltr">Claim</span> از زمان <span dir="ltr">DB</span> و قفل ردیف استفاده می‌کند:

<div dir="ltr" align="left">

```sql
SELECT * FROM payments.jobs
WHERE next_run_at <= clock_timestamp()
  AND (lease_until IS NULL OR lease_until <= clock_timestamp())
ORDER BY next_run_at, payment_id
LIMIT 1 FOR UPDATE SKIP LOCKED;
```

</div>

همان <span dir="ltr">transaction</span>، <span dir="ltr">attempt/op identity</span> را در صورت نیاز ایجاد و <span dir="ltr">lease/fence</span> را افزایش می‌دهد. <span dir="ltr">Transaction commit</span> می‌شود پیش از فراخوانی <span dir="ltr">gateway</span>. بعد از <span dir="ltr">I/O</span>، <span dir="ltr">`CompleteAsync`</span> ردیف <span dir="ltr">job</span> را <span dir="ltr">lock</span> می‌کند و فقط <span dir="ltr">owner</span>، <span dir="ltr">fence</span> و <span dir="ltr">lease</span> معتبر می‌تواند <span dir="ltr">state</span> را ثبت کند. <span dir="ltr">Fence</span> جلوی <span dir="ltr">write</span> دیررس <span dir="ltr">worker</span> قدیمی را می‌گیرد، اما به‌تنهایی اثر خارجی را خنثی نمی‌کند؛ <span dir="ltr">idempotency</span> در <span dir="ltr">operation ledger</span> جدا این مسئولیت را در <span dir="ltr">simulator</span> مدل می‌کند.

<span dir="ltr">Simulator</span> برای <span dir="ltr">operation key</span> موجود، همان تصمیم قبلی را بازمی‌گرداند و <span dir="ltr">fingerprint</span> مبلغ<span dir="ltr">/currency</span> را تطبیق می‌دهد. در <span dir="ltr">`TimeoutAfterEffects`</span> <span dir="ltr">ledger</span> در <span dir="ltr">transaction</span> خودش <span dir="ltr">capture</span> را <span dir="ltr">commit</span> می‌کند ولی اولین پاسخ را <span dir="ltr">`Unknown`</span> می‌سازد. <span dir="ltr">Worker</span> بعداً همان <span dir="ltr">gateway</span> و <span dir="ltr">operation ID</span> را <span dir="ltr">reconcile</span> می‌کند و <span dir="ltr">capture</span> واقعی <span dir="ltr">ledger</span> را می‌خواند. این <span dir="ltr">timeout</span> شبیه‌سازی‌شده است؛ نه قطع شبکهٔ واقعی بین سیستم‌های مستقل و نه تضمین <span dir="ltr">provider</span> واقعی.

<span dir="ltr">Expiry-seal</span>: اگر <span dir="ltr">simulator</span> برای <span dir="ltr">operation</span> جدید <span dir="ltr">`clock_timestamp() >= ExpiresAtUtc`</span> ببیند، به‌جای <span dir="ltr">capture</span> یک نتیجهٔ قطعی <span dir="ltr">no-charge</span> (<span dir="ltr">`PermanentlyUnavailable`</span>) را در <span dir="ltr">ledger immutable</span> ثبت می‌کند. <span dir="ltr">Retry</span> همان <span dir="ltr">operation</span> بعداً حق تبدیل این <span dir="ltr">seal</span> به <span dir="ltr">charge</span> را ندارد. این نمونهٔ آزمایشگاهی از مرزبندی زمانی است؛ رفتار واقعی <span dir="ltr">provider</span> الزاماً چنین نیست.

<span dir="ltr">Unknown</span> با <span dir="ltr">backoff</span> نمایی <span dir="ltr">capped</span> در شمار <span dir="ltr">failure</span> تا ۷ و <span dir="ltr">jitter</span> زمان‌بندی می‌شود. <span dir="ltr">Timeout</span> در <span dir="ltr">`CancellationTokenSource`</span> محدود است. <span dir="ltr">Circuit breaker</span> حافظه‌ای و <span dir="ltr">per-process</span> است: پس از آستانه، مدتی درخواست <span dir="ltr">gateway</span> را متوقف می‌کند و بعد یک درخواست <span dir="ltr">probe</span> می‌دهد. برای <span dir="ltr">operation</span> مبهم پس از <span dir="ltr">cooldown</span> نیز <span dir="ltr">reconcile</span> همان <span dir="ltr">gateway</span> لازم است. <span dir="ltr">breaker durable</span> یا <span dir="ltr">cluster-wide</span> نیست. <span dir="ltr">`PermanentlyUnavailable`</span> تنها نتیجه‌ای است که مسیر <span dir="ltr">gateway</span> بعدی را باز می‌کند؛ قطعی بودن این نتیجه فرض <span dir="ltr">simulator</span> است.

## <span dir="ltr">Crash</span> و <span dir="ltr">recovery lab</span>

| نقطهٔ <span dir="ltr">crash/fault</span> | وضعیت پایدار | اقدام امن بعدی |
|---|---|---|
| پیش از <span dir="ltr">admission commit</span> | <span dir="ltr">intent/job</span> نداریم | <span dir="ltr">client</span> همان درخواست را دوباره می‌فرستد؛ <span dir="ltr">unique reservation</span> از <span dir="ltr">duplicate</span> جلوگیری می‌کند |
| بعد از <span dir="ltr">admission</span>، پیش از <span dir="ltr">worker call</span> | <span dir="ltr">job due</span> مانده | <span dir="ltr">worker claim</span> می‌کند و <span dir="ltr">operation ID</span> را پیش از تماس پایدار می‌سازد |
| پس از <span dir="ltr">claim</span>، پیش از <span dir="ltr">call</span> | <span dir="ltr">lease</span> باقی می‌ماند | پس از انقضای <span dir="ltr">lease</span>، <span dir="ltr">worker</span> دیگر <span dir="ltr">takeover</span> می‌کند؛ همان <span dir="ltr">attempt/op identity</span> ادامه می‌یابد |
| اثر <span dir="ltr">capture</span> در <span dir="ltr">simulator</span>، پاسخ <span dir="ltr">timeout</span> | <span dir="ltr">ledger</span> می‌گوید <span dir="ltr">Captured</span>، <span dir="ltr">intent</span> هنوز <span dir="ltr">Unknown</span> | <span dir="ltr">reconcile</span> همان <span dir="ltr">gateway/key</span>؛ <span dir="ltr">operation</span> جدید یا <span dir="ltr">failover</span> ممنوع |
| <span dir="ltr">timeout</span> پیش از <span dir="ltr">effects</span> | <span dir="ltr">ledger</span> خالی، <span dir="ltr">intent Unknown</span> | همان <span dir="ltr">operation retry</span> می‌شود؛ اگر هنوز پنجره باز باشد <span dir="ltr">simulator</span> می‌تواند اثر ثبت کند |
| <span dir="ltr">lease</span> منقضی و <span dir="ltr">worker</span> قدیمی برمی‌گردد | <span dir="ltr">worker</span> جدید <span dir="ltr">fence</span> بالاتر دارد | <span dir="ltr">worker</span> قدیمی حق <span dir="ltr">local complete</span> ندارد؛ هر دو <span dir="ltr">call</span> در <span dir="ltr">simulator</span> به همان <span dir="ltr">key dedupe</span> می‌شوند |
| <span dir="ltr">intent capture</span> و <span dir="ltr">Outbox transaction</span> نامعلوم | <span dir="ltr">commit</span> کامل یا <span dir="ltr">rollback</span> کامل | <span dir="ltr">query/replay</span> از <span dir="ltr">DB</span>؛ <span dir="ltr">Outbox</span> در صورت <span dir="ltr">commit</span> منتشر می‌شود، <span dir="ltr">external operation</span> مستقل همچنان با همان <span dir="ltr">key reconcile</span> می‌شود |
| <span dir="ltr">reservation</span> پیش از <span dir="ltr">capture</span> منقضی | <span dir="ltr">Booking seats</span> آزاد می‌شوند | <span dir="ltr">capture</span> دیررس به <span dir="ltr">Booking</span> می‌رسد، <span dir="ltr">`Late`</span> <span dir="ltr">disposition durable</span> می‌شود؛ جبران<span dir="ltr">/refund</span> در <span dir="ltr">Phase 5</span> است |
| <span dir="ltr">capture event</span> تکراری یا <span dir="ltr">disorder</span> | <span dir="ltr">event</span> با <span dir="ltr">payment/message identity</span> بررسی می‌شود | <span dir="ltr">receipt</span> و <span dir="ltr">job disposition</span> از <span dir="ltr">replay</span> جلوگیری می‌کنند؛ <span dir="ltr">source capture immutable</span> است |

<span dir="ltr">Worker cancellation</span> را حفظ می‌کند. <span dir="ltr">`Unknown`</span> پاسخ شکست قطعی نیست و نباید به کاربر به‌عنوان <span dir="ltr">decline</span> تعبیر شود. <span dir="ltr">API status endpoint</span> امکان مشاهدهٔ <span dir="ltr">state</span> را می‌دهد. <span dir="ltr">Webhook simulator</span> تنها <span dir="ltr">notification identity</span> را <span dir="ltr">dedupe</span> و <span dir="ltr">validate</span> می‌کند؛ <span dir="ltr">notification</span> خودش تصمیم <span dir="ltr">charge</span> نمی‌شود و <span dir="ltr">authoritative</span> جواب از <span dir="ltr">operation ledger/reconciliation</span> می‌آید.

## <span dir="ltr">Booking</span>، <span dir="ltr">queue</span> و مرز <span dir="ltr">Phase 5</span>

<span dir="ltr">`BookingStore.ConfirmAsync(reservationId, paymentId)`</span>، <span dir="ltr">row-lock</span> می‌گیرد. <span dir="ltr">Held</span> و نگذشته را <span dir="ltr">confirm</span> و <span dir="ltr">`confirming_payment_id`</span> را ذخیره می‌کند؛ تکرار همان <span dir="ltr">payment</span> پس از <span dir="ltr">Confirmed</span> موفقیت <span dir="ltr">idempotent</span> می‌دهد؛ <span dir="ltr">payment</span> متفاوت <span dir="ltr">Conflict</span> می‌گیرد. <span dir="ltr">Unique constraint</span> روی <span dir="ltr">payment identity</span> از اتصال همان <span dir="ltr">payment</span> به چند <span dir="ltr">reservation</span> جلوگیری می‌کند. در وضعیت <span dir="ltr">Expired</span> پاسخ <span dir="ltr">`Expired`</span> است و <span dir="ltr">seat</span> دیگر به <span dir="ltr">reservation</span> تعلق ندارد. <span dir="ltr">Payments</span> بعد از <span dir="ltr">capture</span>، نتیجهٔ <span dir="ltr">Booking</span> را مستقل از <span dir="ltr">capture</span> ثبت کرده و <span dir="ltr">`PaymentBookingResolvedV1`</span> را در <span dir="ltr">Outbox</span> می‌گذارد.

<span dir="ltr">Queue capture</span> یک <span dir="ltr">subscription</span> پایدار جداست. <span dir="ltr">Consumer</span>، <span dir="ltr">message metadata</span> و تطابق <span dir="ltr">capture</span> با <span dir="ltr">intent</span> ثبت‌شده را چک می‌کند. <span dir="ltr">Resolution</span> در <span dir="ltr">transaction Payments</span> ثبت می‌شود اما فراخوانی <span dir="ltr">Booking</span> و ذخیره <span dir="ltr">receipt</span> در دو <span dir="ltr">module transaction</span> اتمیک نیستند؛ <span dir="ltr">crash</span> بین آن‌ها با <span dir="ltr">delivery</span> مجدد و <span dir="ltr">confirmation idempotent</span> بازیابی می‌شود. <span dir="ltr">Phase 5</span> باید <span dir="ltr">process manager/Saga</span> و <span dir="ltr">compensation</span> دیررس را اضافه کند: <span dir="ltr">policy</span> برای <span dir="ltr">void/refund</span> یا جایگزین، <span dir="ltr">retry</span> و <span dir="ltr">reconciliation</span> آن، و <span dir="ltr">idempotency</span> جبران. این فاز فقط <span dir="ltr">late capture</span> را <span dir="ltr">durable</span> و قابل تشخیص می‌کند؛ خودکار <span dir="ltr">refund</span> یا <span dir="ltr">ticket issuance</span> ندارد.

## محدودیت‌های آزمایشگاه

<span dir="ltr">Actor header</span> قابل جعل است؛ <span dir="ltr">auth</span> در <span dir="ltr">scope</span> نیست. قیمت <span dir="ltr">demo</span> ثابت است، <span dir="ltr">tax/refund/partial capture</span> موجود نیست. سه <span dir="ltr">gateway deterministic simulator</span> هستند و <span dir="ltr">ledger</span>شان در همان <span dir="ltr">PostgreSQL schema</span> ولی <span dir="ltr">transaction/context</span> مستقل قرار دارد؛ <span dir="ltr">independence</span> از <span dir="ltr">provider</span> واقعی را ثابت نمی‌کند. <span dir="ltr">Circuit breaker</span> در حافظه است. زمان‌های <span dir="ltr">booking/payment</span> با <span dir="ltr">DB clock</span> سنجیده می‌شوند؛ <span dir="ltr">registry breaker</span> از ساعت <span dir="ltr">process</span> استفاده می‌کند. <span dir="ltr">Webhook interface trusted simulator</span> است، امضای <span dir="ltr">provider</span> یا <span dir="ltr">endpoint</span> عمومی ندارد. <span dir="ltr">Test/build gate</span> فاز هنوز نهایی نشده؛ این راهنما هیچ ادعای <span dir="ltr">passing test</span>، پوشش کامل یا <span dir="ltr">measurement</span> ندارد. پیش از اعلام تکمیل باید <span dir="ltr">acceptance matrix</span> فاز و کیفیت‌گیت واقعی بازبینی شود.

## پرسش‌های مصاحبه و پاسخ

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ <span dir="ltr">[Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md)</span> دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

</div>
