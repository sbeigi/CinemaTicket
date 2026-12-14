<div dir="rtl" lang="fa">

# <span dir="ltr">Phase 5</span> — <span dir="ltr">Saga</span>، جبران و <span dir="ltr">Ticketing</span>

این راهنما رفتار فعلی <span dir="ltr">Phase 5</span> را بر اساس [مشخصات فاز](../phases/PHASE-05-SAGA-TICKETING.md) و کد <span dir="ltr">repository</span> توضیح می‌دهد. <span dir="ltr">Saga</span> در این پیاده‌سازی یک <span dir="ltr">process manager</span> پایدار در ماژول <span dir="ltr">Fulfillment</span> است؛ تراکنش سراسری میان <span dir="ltr">Booking</span>، <span dir="ltr">Payments</span>، <span dir="ltr">Ticketing</span> و <span dir="ltr">Fulfillment</span> وجود ندارد. هر ماژول واقعیت‌های خودش را در دیتابیس خودش ثبت می‌کند و پیام‌رسانی و <span dir="ltr">retry</span> فاصله‌های بین آن‌ها را پوشش می‌دهد.

## نقشهٔ کد

| مسئولیت | مسیرهای اصلی |
| --- | --- |
| <span dir="ltr">state</span> و <span dir="ltr">transition</span>های <span dir="ltr">Saga</span> | <span dir="ltr">`src/Modules/Fulfillment/Fulfillment.Domain/FulfillmentProcess.cs`</span> |
| دریافت <span dir="ltr">facts</span>، <span dir="ltr">Inbox</span>، <span dir="ltr">lock</span> و <span dir="ltr">job lease</span> | <span dir="ltr">`src/Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs`</span>, <span dir="ltr">`FulfillmentStore.cs`</span>, <span dir="ltr">`FulfillmentWorker.cs`</span> |
| اجرای <span dir="ltr">effect</span> و نگاشت نتیجه | <span dir="ltr">`src/Modules/Fulfillment/Fulfillment.Application/FulfillmentCommands.cs`</span> |
| <span dir="ltr">refund durable</span> و <span dir="ltr">simulator receipt</span> | <span dir="ltr">`src/Modules/Payments/Payments.Infrastructure/PaymentRefunds.cs`</span> |
| اعلام <span dir="ltr">capture</span> و ثبت <span dir="ltr">disposition</span> | <span dir="ltr">`src/Modules/Payments/Payments.Infrastructure/PaymentStore.cs`</span>, <span dir="ltr">`PaymentBookingResolution.cs`</span> |
| اعتبارسنجی هویت و <span dir="ltr">seats</span> برای <span dir="ltr">ticket</span> | <span dir="ltr">`src/Modules/Booking/Booking.Infrastructure/ConfirmedReservationForTicketingReader.cs`</span> |
| <span dir="ltr">issuance idempotent</span> | <span dir="ltr">`src/Modules/Ticketing/Ticketing.Application/TicketIssuer.cs`</span>, <span dir="ltr">`src/Modules/Ticketing/Ticketing.Infrastructure/TicketingStore.cs`</span> |

## جریان و مرزهای ماژول

<div dir="ltr" align="left">

```mermaid
sequenceDiagram
    participant B as Booking
    participant P as Payments
    participant R as RabbitMQ
    participant F as Fulfillment Saga
    participant T as Ticketing
    B->>P: confirmation با paymentId
    P->>P: captured + CaptureMessageId + Outbox در یک commit
    P-->>R: PaymentCapturedV1
    P->>B: confirm(paymentId)
    B-->>P: Confirmed / Late / Conflict
    P->>P: BookingDisposition + receipt + resolved Outbox در یک commit
    P-->>R: PaymentBookingResolvedV1
    R->>F: capture و disposition (ترتیب دلخواه)
    F->>F: Inbox + upsert process + state در یک transaction
    F->>F: claim job با lease و fence
    F->>T: IssueTickets(operationId, reservationId, paymentId)
    T->>B: خواندن reservation تأییدشده با همان paymentId و seatها
    T->>T: issuance و تمام ticket rowها در یک transaction
    T-->>F: Issued / AlreadyIssued / Conflict / Rejected
    F->>F: تکمیل process فقط با lease/fence معتبر
```

</div>

<span dir="ltr">`Payments`</span> پس از <span dir="ltr">capture</span>، <span dir="ltr">event</span> را به <span dir="ltr">outbox</span> می‌سپارد. <span dir="ltr">Consumer</span> مستقل <span dir="ltr">Payments</span> آن <span dir="ltr">capture</span> را به <span dir="ltr">Booking</span> می‌برد؛ نتیجهٔ <span dir="ltr">Booking</span> در <span dir="ltr">Payments</span> پایدار می‌شود و <span dir="ltr">event</span> دیگری منتشر می‌کند. <span dir="ltr">Saga</span> هم <span dir="ltr">event capture</span> و هم <span dir="ltr">event</span> نهایی <span dir="ltr">disposition</span> را می‌بیند. بنابراین صرف رسیدن <span dir="ltr">capture</span> برای <span dir="ltr">ticket</span>‌دادن کافی نیست: تنها <span dir="ltr">`Confirmed`</span> اثر <span dir="ltr">`IssueTickets`</span> می‌سازد. <span dir="ltr">disposition</span>های <span dir="ltr">`Late`</span>، <span dir="ltr">`Conflicting`</span> و <span dir="ltr">`Rejected`</span> به مسیر <span dir="ltr">refund</span> می‌روند.

در <span dir="ltr">`FulfillmentConsumer`</span>، <span dir="ltr">envelope</span> باید <span dir="ltr">version/event</span> شناخته‌شده و <span dir="ltr">metadata</span> سازگار داشته باشد: <span dir="ltr">MessageId</span> در <span dir="ltr">envelope</span>، <span dir="ltr">MassTransit</span> و <span dir="ltr">payload</span> یکسان؛ <span dir="ltr">correlation</span> همان <span dir="ltr">reservation</span>؛ <span dir="ltr">timestamp</span> همسان؛ و <span dir="ltr">causation header</span> معتبر. <span dir="ltr">Fingerprint</span> با <span dir="ltr">SHA-256</span> از <span dir="ltr">event type</span>، <span dir="ltr">contract version</span>، <span dir="ltr">causation</span> و <span dir="ltr">payload canonical</span> ساخته می‌شود.

## <span dir="ltr">State machine</span> و ترتیب پیام‌ها

<div dir="ltr" align="left">

```mermaid
stateDiagram-v2
    [*] --> AwaitingPayment
    AwaitingPayment --> Expired: ReservationExpired
    AwaitingPayment --> AwaitingConfirmation: PaymentCaptured
    Expired --> AwaitingConfirmation: PaymentCaptured دیررس
    AwaitingConfirmation --> TicketPending: BookingConfirmed
    AwaitingConfirmation --> RefundPending: BookingRejected / Late / Conflicting
    TicketPending --> TicketIssued: issuance موفق یا replay معتبر
    TicketPending --> ReviewRequired: رد یا conflict قطعی
    RefundPending --> Refunded: refund receipt ثبت شد
    RefundPending --> ReviewRequired: رد قطعی
    RefundPending --> RefundPending: retry
```

</div>

کد <span dir="ltr">state machine</span> در <span dir="ltr">`FulfillmentProcess.Observe`</span> است. <span dir="ltr">`ReservationHeld`</span> <span dir="ltr">process</span> را آماده نگه می‌دارد؛ <span dir="ltr">`ReservationExpired`</span> فقط از <span dir="ltr">`AwaitingPayment`</span> به <span dir="ltr">`Expired`</span> می‌رود. <span dir="ltr">capture</span> هم در حالت عادی و هم پس از انقضا <span dir="ltr">payment</span> را <span dir="ltr">bind</span> کرده و به <span dir="ltr">`AwaitingConfirmation`</span> می‌برد. این نکته، <span dir="ltr">late capture</span> را از دست نمی‌دهد: تصمیم واقعی برای <span dir="ltr">refund</span> با <span dir="ltr">disposition</span> می‌آید.

<span dir="ltr">Disposition</span> معتبر برای <span dir="ltr">scheduling</span> اثر به‌تنهایی کافی است؛ لازم نیست <span dir="ltr">capture event</span> زودتر رسیده باشد. <span dir="ltr">`ObserveResolution`</span> <span dir="ltr">payment</span> را <span dir="ltr">bind</span> می‌کند، اثر و یک <span dir="ltr">`OperationId`</span> پایدار را ثبت می‌کند و <span dir="ltr">job</span> را فعال می‌سازد. اگر <span dir="ltr">capture</span> دیرتر برسد، همان <span dir="ltr">payment</span> باید <span dir="ltr">match</span> شود. <span dir="ltr">Payment</span> متفاوت یا اثر مخالف (مثلاً <span dir="ltr">`BookingConfirmed`</span> پس از انتخاب <span dir="ltr">refund</span>) <span dir="ltr">Conflict</span> است و نباید تصمیم قبلی را عوض کند. رویدادهای تکراری یا دیررس هم <span dir="ltr">state</span> نهایی را به عقب نمی‌برند. برای هر <span dir="ltr">reservation</span> فقط یک <span dir="ltr">process</span> و هر <span dir="ltr">payment</span> فقط یک <span dir="ltr">reservation</span> مجاز است؛ <span dir="ltr">unique index</span> <span dir="ltr">`ux_fulfillment_payment`</span> این <span dir="ltr">invariant</span> را در <span dir="ltr">DB</span> نیز اعمال می‌کند.

<span dir="ltr">`OperationId`</span> با اولین <span dir="ltr">resolution</span> ساخته و در <span dir="ltr">process</span> ذخیره می‌شود، پس <span dir="ltr">retry</span> کار بیرونی <span dir="ltr">identity</span> تازه‌ای تولید نمی‌کند. <span dir="ltr">`MessageId`</span>ها برای هر <span dir="ltr">event</span> مستقل‌اند و <span dir="ltr">Inbox</span> تکرار همان پیام را <span dir="ltr">dedupe</span> می‌کند؛ این دو شناسه نقش متفاوت دارند: پیام <span dir="ltr">delivery</span> را <span dir="ltr">dedupe</span> می‌کند و <span dir="ltr">operation</span> اثر تجاری را.

## <span dir="ltr">Transaction</span>ها، <span dir="ltr">SQL</span> و <span dir="ltr">locking</span>

### دریافت <span dir="ltr">signal</span> و <span dir="ltr">Inbox</span> در <span dir="ltr">Fulfillment</span>

<span dir="ltr">`FulfillmentStore.ObserveAsync`</span> این کارها را در یک <span dir="ltr">transaction PostgreSQL</span> انجام می‌دهد:

1. درج <span dir="ltr">`(message_id, fingerprint, processed_at)`</span> در <span dir="ltr">`fulfillment.inbox`</span> با <span dir="ltr">`ON CONFLICT (message_id) DO NOTHING`</span>.
2. اگر پیام جدید بود، درج <span dir="ltr">process</span> اولیه با <span dir="ltr">`ON CONFLICT (reservation_id) DO NOTHING`</span>.
3. قفل <span dir="ltr">process</span> با <span dir="ltr">`SELECT ... FROM fulfillment.processes WHERE reservation_id = ... FOR UPDATE`</span>.
4. اجرای <span dir="ltr">transition</span> در <span dir="ltr">domain</span> و ذخیرهٔ <span dir="ltr">process</span>؛ اگر <span dir="ltr">effect</span> تازه ساخته شد، <span dir="ltr">job</span> هم درج می‌شود.
5. <span dir="ltr">commit</span> مشترک <span dir="ltr">Inbox</span>، <span dir="ltr">process</span> و <span dir="ltr">job</span>.

تکرار همان <span dir="ltr">MessageId</span> با <span dir="ltr">fingerprint</span> یکسان <span dir="ltr">`Success(false)`</span> می‌گیرد و هیچ اثر دیگری ندارد؛ همان <span dir="ltr">MessageId</span> با <span dir="ltr">payload</span> دیگر <span dir="ltr">`Fulfillment.Signal.IdentityConflict`</span> می‌دهد. اگر <span dir="ltr">process</span> و <span dir="ltr">Inbox</span> ثبت شوند باید با هم <span dir="ltr">commit</span> شوند؛ خطای <span dir="ltr">transition</span> یا <span dir="ltr">DB</span> نباید پیام را به‌عنوان <span dir="ltr">processed</span> باقی بگذارد.

### <span dir="ltr">Claim</span>، <span dir="ltr">lease</span> و <span dir="ltr">fencing</span>

<span dir="ltr">Worker</span> هر بار یک <span dir="ltr">scope</span> ایجاد و <span dir="ltr">command dispatcher</span> را داخل همان <span dir="ltr">scope resolve</span> می‌کند. <span dir="ltr">`ClaimAsync`</span> <span dir="ltr">transaction</span> می‌گیرد و <span dir="ltr">job</span> قابل اجرا را با این الگو انتخاب می‌کند:

<div dir="ltr" align="left">

```sql
SELECT * FROM fulfillment.jobs
WHERE due_at <= clock_timestamp()
  AND (lease_until IS NULL OR lease_until <= clock_timestamp())
ORDER BY due_at, reservation_id
LIMIT 1 FOR UPDATE SKIP LOCKED;
```

</div>

سپس <span dir="ltr">owner</span>، <span dir="ltr">`lease_until`</span> مبتنی بر <span dir="ltr">`clock_timestamp()`</span> و <span dir="ltr">`fence = fence + 1`</span> ثبت و <span dir="ltr">claim</span> برگردانده می‌شود. <span dir="ltr">`SKIP LOCKED`</span> اجازه می‌دهد <span dir="ltr">worker</span>های موازی <span dir="ltr">job</span>های متفاوت بردارند. <span dir="ltr">Lease</span> به‌تنهایی کافی نیست: <span dir="ltr">worker</span> قدیمی ممکن است بعد از انقضا از خواب بیدار شود. بنابراین <span dir="ltr">`FinishAsync`</span> دوباره <span dir="ltr">job</span> را <span dir="ltr">`FOR UPDATE`</span> قفل می‌کند و فقط وقتی <span dir="ltr">owner</span> و <span dir="ltr">fence</span> با <span dir="ltr">claim</span> برابر و <span dir="ltr">lease</span> هنوز معتبر است <span dir="ltr">state</span> را تکمیل می‌کند. <span dir="ltr">Worker stale</span> نمی‌تواند نتیجهٔ <span dir="ltr">worker</span> جدید را <span dir="ltr">overwrite</span> کند.

اثر خارجی بیرون <span dir="ltr">transaction Fulfillment</span> اجرا می‌شود؛ این <span dir="ltr">intentional</span> است. قفل <span dir="ltr">DB</span> در طول فراخوانی یک ماژول دیگر نگه داشته نمی‌شود. در <span dir="ltr">crash</span> پس از <span dir="ltr">commit</span> ماژول مقصد و پیش از <span dir="ltr">`FinishAsync`</span>، <span dir="ltr">job</span> دوباره اجرا می‌شود و مقصد با <span dir="ltr">operation id</span> آن را <span dir="ltr">idempotent</span> تشخیص می‌دهد. <span dir="ltr">outcome</span> از نوع <span dir="ltr">Retry</span> همان <span dir="ltr">state pending</span> را نگه می‌دارد و <span dir="ltr">`due_at`</span> را با <span dir="ltr">backoff</span> نمایی محدودشده به ۷ <span dir="ltr">retry</span> و <span dir="ltr">jitter</span> تنظیم می‌کند. <span dir="ltr">`Rejected`</span> به <span dir="ltr">`ReviewRequired`</span> ختم می‌شود تا تضاد قطعی بی‌نهایت <span dir="ltr">retry</span> نشود.

## <span dir="ltr">Ticketing</span>: اثبات مجوز و اتمیک‌بودن <span dir="ltr">issuance</span>

<span dir="ltr">`TicketIssuer`</span> ورودی را از نظر شناسه‌های خالی بررسی می‌کند، سپس <span dir="ltr">`IConfirmedReservationForTicketing.FindAsync(reservationId, paymentId)`</span> را صدا می‌زند. <span dir="ltr">Reader</span> در <span dir="ltr">Booking</span> فقط <span dir="ltr">reservation</span>ای را می‌خواند که <span dir="ltr">`Status == Confirmed`</span> و <span dir="ltr">`ConfirmingPaymentId == paymentId`</span> باشد و <span dir="ltr">seat</span>های همان <span dir="ltr">screening</span> را مرتب‌شده برمی‌گرداند. <span dir="ltr">Ticketing</span> دوباره تعداد <span dir="ltr">seat</span> (۱ تا ۲۰)، یکتایی و خالی‌نبودن <span dir="ltr">ID</span>ها را اعتبارسنجی می‌کند. این <span dir="ltr">read contract</span> به <span dir="ltr">Ticketing</span> اجازه نمی‌دهد صرفاً از روی <span dir="ltr">event</span> یا درخواست <span dir="ltr">Saga</span> بلیت صادر کند.

در دیتابیس <span dir="ltr">Ticketing</span>، <span dir="ltr">`TicketingStore.IssueAsync`</span> با <span dir="ltr">isolation level</span> <span dir="ltr">`ReadCommitted`</span> <span dir="ltr">transaction</span> باز می‌کند. ابتدا <span dir="ltr">`ticketing.ticket_issuances`</span> را با <span dir="ltr">operation/reservation/payment</span> درج می‌کند و <span dir="ltr">`ON CONFLICT DO NOTHING`</span> دارد؛ اگر درج موفق شد، همهٔ <span dir="ltr">`tickets`</span> و <span dir="ltr">issuance</span> در همان <span dir="ltr">transaction commit</span> می‌شوند. <span dir="ltr">constraint</span>ها <span dir="ltr">enforce</span> می‌کنند که <span dir="ltr">operation</span>، <span dir="ltr">reservation</span> و <span dir="ltr">payment</span> هرکدام فقط به یک <span dir="ltr">issuance</span> تعلق بگیرند و در یک <span dir="ltr">issuance seat</span> تکراری نباشد.

اگر <span dir="ltr">insert</span> با <span dir="ltr">conflict</span> روبه‌رو شود، <span dir="ltr">store</span> رکوردهای منطبق با <span dir="ltr">operation</span>، <span dir="ltr">reservation</span> یا <span dir="ltr">payment</span> را می‌خواند. <span dir="ltr">`AlreadyIssued`</span> فقط زمانی است که تنها رکورد، همان <span dir="ltr">operation/reservation/payment</span> باشد و مجموعهٔ <span dir="ltr">seat</span>های ذخیره‌شده دقیقاً با مجموعهٔ درخواست یکی باشد. هر <span dir="ltr">identity</span> یا <span dir="ltr">seat mismatch</span> برابر <span dir="ltr">`Conflict`</span> است؛ پس <span dir="ltr">replay</span> نمی‌تواند با همان <span dir="ltr">key</span>، محتوای دیگری را جعل کند.

## <span dir="ltr">Payments refund: fence</span> و <span dir="ltr">idempotency</span>

<span dir="ltr">`PaymentRefunds.PrepareAsync`</span> <span dir="ltr">transaction</span> مستقلی باز می‌کند و <span dir="ltr">`payments.jobs`</span> را برای <span dir="ltr">payment</span> با <span dir="ltr">`FOR UPDATE`</span> قفل می‌کند. <span dir="ltr">Refund</span> مجاز است فقط وقتی <span dir="ltr">intent</span> متعلق به همان <span dir="ltr">reservation</span> و <span dir="ltr">`Captured`</span> باشد و <span dir="ltr">disposition</span> نه <span dir="ltr">`Pending`</span> باشد و نه <span dir="ltr">`Confirmed`</span>. این شرط <span dir="ltr">fence</span> اصلی است: <span dir="ltr">refund</span> فقط برای تصمیم <span dir="ltr">unsuccessful Booking</span> پذیرفته می‌شود؛ <span dir="ltr">confirmation</span> موفق نمی‌تواند به‌طور عادی وارد مسیر جبران شود.

برای جلوگیری از رقابت <span dir="ltr">operation identity</span>، <span dir="ltr">transaction-level advisory lock</span> با کلید <span dir="ltr">hash</span> شده از <span dir="ltr">`operationId`</span> گرفته می‌شود. جدول <span dir="ltr">`payments.refunds`</span> کلید اصلی‌اش <span dir="ltr">payment</span> است و روی <span dir="ltr">operationId</span> و <span dir="ltr">refundId</span> نیز <span dir="ltr">unique index</span> دارد؛ بنابراین هر <span dir="ltr">payment</span> حداکثر یک <span dir="ltr">refund durable</span> دارد و یک <span dir="ltr">operation</span> به دو <span dir="ltr">payment</span> تخصیص نمی‌یابد. <span dir="ltr">Replay</span> فقط وقتی <span dir="ltr">claim</span> موجود را می‌پذیرد که <span dir="ltr">operationId</span> و <span dir="ltr">reservationId</span> هر دو یکسان باشند.

قبل از ایجاد <span dir="ltr">refund</span>، کد <span dir="ltr">attempt</span> و <span dir="ltr">provider operation</span> مربوط به <span dir="ltr">gateway</span> فعلی را بررسی می‌کند: <span dir="ltr">charge</span> باید <span dir="ltr">`Captured`</span> و <span dir="ltr">amount/currency</span> باید عین <span dir="ltr">intent</span> باشند. رکورد <span dir="ltr">refund</span> با <span dir="ltr">`Status=0`</span> و شناسه‌های پایدار در <span dir="ltr">transaction Payments commit</span> می‌شود. سپس شبیه‌ساز <span dir="ltr">provider</span> در <span dir="ltr">transaction</span> جداگانه یک <span dir="ltr">receipt</span> در <span dir="ltr">`payments.simulator_refund_operations`</span> می‌نویسد. این جداکردن مرز خارجی را مدل می‌کند؛ <span dir="ltr">DB</span> واقعی و <span dir="ltr">provider</span> واقعی تراکنش مشترک ندارند.

اگر <span dir="ltr">process</span> پس از اثر <span dir="ltr">provider</span> و پیش از تکمیل <span dir="ltr">DB</span> متوقف شود، <span dir="ltr">retry</span> همان <span dir="ltr">`RefundId`</span> را پیدا می‌کند. پیش از پذیرش <span dir="ltr">replay</span>، <span dir="ltr">gateway</span>، <span dir="ltr">provider operation</span>، <span dir="ltr">amount</span> و <span dir="ltr">currency</span> با <span dir="ltr">fingerprint claim</span> تطبیق داده می‌شود؛ <span dir="ltr">mismatch exception</span> غیرمنتظره و خطای <span dir="ltr">programming/integrity</span> است، نه <span dir="ltr">refund</span> جدید. <span dir="ltr">`CompleteAsync`</span> فقط با <span dir="ltr">receipt</span> موجود، همان <span dir="ltr">payment/operation/refund</span> را به <span dir="ltr">`Status=1`</span> می‌برد و <span dir="ltr">`Refunded`</span> برمی‌گرداند.

<div dir="ltr" align="left">

```mermaid
sequenceDiagram
    participant F as Fulfillment
    participant P as Payments DB
    participant G as Simulator/provider boundary
    F->>P: RefundAsync(operationId, paymentId, reservationId)
    P->>P: lock job; check Captured و disposition ناکام
    P->>P: validate charge; persist refund claim (status=0)
    P->>G: apply once using persisted refundId
    G-->>P: durable receipt with charge fingerprint
    P->>P: validate receipt; set status=1
    P-->>F: Refunded
```

</div>

تنظیم <span dir="ltr">simulator</span> می‌تواند <span dir="ltr">timeout</span> پیش از اثر یا <span dir="ltr">timeout</span> پس از اثر را شبیه‌سازی کند. اولی <span dir="ltr">`Retry`</span> می‌دهد و اجرای بعدی اثر را انجام می‌دهد. دومی اثر را ساخته ولی <span dir="ltr">`Retry`</span> برمی‌گرداند؛ اجرای بعدی <span dir="ltr">receipt</span> را می‌یابد و بدون تکرار اثر، <span dir="ltr">refund</span> را کامل می‌کند. این قرارداد در برابر <span dir="ltr">timeout</span> مبهم است: ابتدا <span dir="ltr">identity</span> اصلی را <span dir="ltr">resolve</span> می‌کند، سپس فقط در نبود اثر همان <span dir="ltr">operation</span> را ادامه می‌دهد.

## <span dir="ltr">Duplicate</span>، <span dir="ltr">out-of-order</span> و <span dir="ltr">failure matrix</span>

| رخداد | نتیجهٔ مورد انتظار در پیاده‌سازی |
| --- | --- |
| پیام تکراری با <span dir="ltr">MessageId</span> و <span dir="ltr">payload</span> یکسان | <span dir="ltr">Inbox fingerprint match</span>؛ بدون <span dir="ltr">transition</span> تکراری |
| <span dir="ltr">MessageId</span> تکراری با <span dir="ltr">payload</span> متفاوت | <span dir="ltr">Conflict</span> برای <span dir="ltr">identity reuse</span> |
| <span dir="ltr">capture</span> پیش از <span dir="ltr">reservation-created</span> | <span dir="ltr">process</span> از <span dir="ltr">capture</span> ساخته می‌شود؛ <span dir="ltr">event</span> رزرو تکراری بعداً <span dir="ltr">state</span> را <span dir="ltr">downgrade</span> نمی‌کند |
| <span dir="ltr">Booking disposition</span> پیش از <span dir="ltr">capture</span> | <span dir="ltr">disposition payment</span> را <span dir="ltr">bind</span> و <span dir="ltr">job effect</span> را <span dir="ltr">schedule</span> می‌کند؛ <span dir="ltr">capture</span> دیرتر باید همان <span dir="ltr">payment</span> باشد |
| <span dir="ltr">reservation</span> منقضی، سپس <span dir="ltr">capture</span> | <span dir="ltr">process</span> از <span dir="ltr">Expired</span> به <span dir="ltr">AwaitingConfirmation</span> می‌رود؛ <span dir="ltr">Booking disposition</span> تعیین می‌کند <span dir="ltr">ticket</span> یا <span dir="ltr">refund</span> |
| <span dir="ltr">booking confirmed</span> | تنها مسیر <span dir="ltr">ticket</span>؛ <span dir="ltr">Ticketing</span> دوباره <span dir="ltr">Booking</span> را با <span dir="ltr">paymentId</span> می‌خواند |
| <span dir="ltr">booking late/conflicting/rejected</span> | مسیر <span dir="ltr">RefundPending</span>؛ <span dir="ltr">Payments disposition</span> موفق را رد می‌کند |
| <span dir="ltr">crash</span> بعد از <span dir="ltr">ticket commit</span>، قبل از <span dir="ltr">Saga finish</span> | همان <span dir="ltr">operation</span> دوباره اجرا؛ <span dir="ltr">Ticketing</span> <span dir="ltr">`AlreadyIssued`</span> می‌دهد |
| <span dir="ltr">crash</span> پس از <span dir="ltr">refund provider effect</span> | <span dir="ltr">receipt</span> با همان <span dir="ltr">refundId</span> بازیابی و <span dir="ltr">status</span> تکمیل می‌شود |
| <span dir="ltr">lease</span> منقضی و <span dir="ltr">worker</span> قدیمی <span dir="ltr">finish</span> کند | <span dir="ltr">owner/fence/lease check</span> آن را نادیده می‌گیرد |
| <span dir="ltr">replay</span> با <span dir="ltr">seats</span> یا <span dir="ltr">fingerprint</span> مالی متفاوت | <span dir="ltr">Ticketing conflict</span> یا <span dir="ltr">refund fingerprint mismatch</span>؛ اثر جدید پذیرفته نمی‌شود |

محدودیت معنایی: <span dir="ltr">`ReviewRequired`</span> <span dir="ltr">terminal</span>ِ خودکار برای <span dir="ltr">conflict/rejection</span> است؛ کد حاضر فرآیند انسانی <span dir="ltr">review</span> را پیاده‌سازی نمی‌کند. همچنین <span dir="ltr">simulator</span> مدلی از <span dir="ltr">provider receipt</span> است، نه یک اتصال واقعی به <span dir="ltr">payment gateway</span>.

## قراردادها و شواهد تست

قراردادهای موجود شامل <span dir="ltr">`PaymentCapturedV1`</span>، <span dir="ltr">`PaymentBookingResolvedV1`</span>، <span dir="ltr">read contract</span> تأیید <span dir="ltr">Booking</span> برای <span dir="ltr">Ticketing</span>، <span dir="ltr">`ITicketIssuer`</span>، <span dir="ltr">`IPaymentRefunds`</span> و <span dir="ltr">outcome</span>های سه‌گانهٔ <span dir="ltr">`Completed/Retry/Rejected`</span> هستند. <span dir="ltr">MessageId</span> هویت <span dir="ltr">delivery</span> است و در <span dir="ltr">Inbox</span> بررسی می‌شود؛ <span dir="ltr">OperationId</span> هویت اثر تجاری است و در ماژول مقصد برای <span dir="ltr">replay</span> پایدار می‌ماند.

تست‌های نهایی <span dir="ltr">Fulfillment</span> در <span dir="ltr">`tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs`</span> و <span dir="ltr">`FulfillmentBrokerTests.cs`</span> هستند. تست <span dir="ltr">PostgreSQL</span> هشت <span dir="ltr">signal</span> را هم‌زمان و بدون <span dir="ltr">process</span> اولیه می‌فرستد و یک <span dir="ltr">process</span> و یک <span dir="ltr">job</span> را بررسی می‌کند. تست <span dir="ltr">lease</span> زمان را در <span dir="ltr">PostgreSQL</span> منقضی می‌کند، افزایش <span dir="ltr">fence</span> را می‌سنجد و نشان می‌دهد <span dir="ltr">owner</span> قدیمی نمی‌تواند <span dir="ltr">state</span> را تمام کند. تست <span dir="ltr">RabbitMQ</span> پس از <span dir="ltr">commit</span> شدن دو <span dir="ltr">ticket</span>، با <span dir="ltr">trigger</span> تستی ثبت <span dir="ltr">state</span> نهایی <span dir="ltr">Saga</span> را <span dir="ltr">fail</span> می‌کند؛ پس از <span dir="ltr">restart</span>، <span dir="ltr">job</span> با <span dir="ltr">OperationId</span> اصلی کامل می‌شود و <span dir="ltr">issuance/ticket</span> تکراری ایجاد نمی‌شود. <span dir="ltr">seat ID</span>های صادرشده با مجموعهٔ دقیق <span dir="ltr">seat</span>های رزرو مقایسه می‌شوند. سناریوی <span dir="ltr">late capture</span> نیز یک <span dir="ltr">refund durable</span> و دقیقاً یک اثر شبیه‌ساز را بررسی می‌کند.

گیت کامل محلی <span dir="ltr">Phase 5</span> در ۱۴ دسامبر ۲۰۲۶ پاس شد: **۲۵۱ تست <span dir="ltr">Release</span>، بدون <span dir="ltr">failure</span> و بدون <span dir="ltr">skip</span>** شامل ۷۳ <span dir="ltr">unit</span>، ۳۲ <span dir="ltr">architecture</span> و ۱۴۶ <span dir="ltr">integration test</span> با <span dir="ltr">PostgreSQL 18.7</span> و <span dir="ltr">RabbitMQ 4.3.6</span>. <span dir="ltr">Restore</span> و <span dir="ltr">build</span> با صفر <span dir="ltr">warning/error</span> موفق بود؛ <span dir="ltr">NuGet transitive audit</span> در ۳۴ <span dir="ltr">project</span> آسیب‌پذیری گزارش نکرد؛ بررسی <span dir="ltr">EF</span> برای هر شش ماژول هیچ <span dir="ltr">pending model change</span> نداشت؛ <span dir="ltr">`docker compose config --quiet`</span>، <span dir="ltr">`actionlint`</span> نسخهٔ 1.7.7 و <span dir="ltr">`git diff --check`</span> هم موفق بودند. گزارش فنی این مرحله در [گزارش <span dir="ltr">Phase 5</span>](../phases/PHASE-05-SAGA-TICKETING.md) و <span dir="ltr">checkpoint</span> در [وضعیت اجرای پایدار](../EXECUTION-STATE.md) است.

این شواهد فقط رفتار محلی آزمایشگاه را ثابت می‌کنند. تست‌ها از <span dir="ltr">provider</span> شبیه‌ساز استفاده می‌کنند؛ <span dir="ltr">hosted GitHub Actions</span> برای تغییرات تأیید نشده/منتشرنشده اجرا نشده و از ظرفیت <span dir="ltr">production</span> ادعایی نداریم. محدودیت‌هایی مانند <span dir="ltr">auth</span> تولیدی، فرایند انسانی <span dir="ltr">`ReviewRequired`</span>، <span dir="ltr">retention</span> محدود <span dir="ltr">Inbox/Outbox</span>، <span dir="ltr">stress</span> اختصاصی <span dir="ltr">circuit breaker</span> و از دست‌رفتن <span dir="ltr">acknowledgement</span> شبکه‌ای <span dir="ltr">PostgreSQL</span> همچنان خارج از این فازند.

## پرسش‌های مصاحبه

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ <span dir="ltr">[Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md)</span> دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

</div>
