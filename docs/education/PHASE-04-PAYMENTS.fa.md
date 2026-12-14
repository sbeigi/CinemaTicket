# فاز ۴: پرداخت، ابهام و تاب‌آوری درگاه

این راهنما مسیر پیاده‌سازی فعلی را در شاخهٔ فاز ۴ شرح می‌دهد. Payments یک تمرین مهندسی برای هویت عملیات خارجی، بازیابی و سازگاری توزیع‌شده است؛ این کد درگاه بانکی واقعی یا تضمین‌های production ارائه نمی‌کند. قیمت ثابت آزمایشی `1000` minor units برای `USD` (معادل ۱۰ دلار آزمایشی) و هویت actor از `X-Actor-Id` است؛ header هویت احراز‌شده نیست. هیچ پول واقعی جابه‌جا نمی‌شود.

## نقشهٔ کد

- Domain و قراردادهای مرزی: `src/Modules/Payments/Payments.Domain/PaymentIntent.cs` و `Payments.Contracts/PaymentCapturedV1.cs`.
- Admission و queryها: `Payments.Application/PaymentRequests.cs`؛ endpointها در `Payments.Presentation/PaymentEndpoints.cs`.
- جداول و invariantهای relational: `Payments.Infrastructure/PaymentsDbContext.cs`؛ migration در `Payments.Infrastructure/Persistence/Migrations/20261212202331_InitialPayments.cs`.
- Claim، lease، operation ID، complete و Outbox: `Payments.Infrastructure/PaymentStore.cs`.
- سه simulator و ledger مستقل آن‌ها: `Payments.Infrastructure/SimulatedGateways.cs`.
- Worker، timeout، backoff و circuit breaker: `Payments.Infrastructure/PaymentReconciliationWorker.cs`.
- Notificationهای simulator: `Payments.Infrastructure/GatewayWebhook.cs`؛ capture consumer و booking resolution در `PaymentCapturedConsumer.cs`, `PaymentBookingResolution.cs`, `Payments.Application/ResolveCapturedPayment.cs`.
- Booking adapter: `src/Modules/Booking/Booking.Infrastructure/ReservationPaymentWindowReader.cs` و `BookingStore.cs`; قرارداد در `Booking.Contracts/ReservationConfirmation.cs`.
- Queue و Outbox routing: `src/Hosts/CinemaTicket.Api/MessagingRegistration.cs`.

## State، هویت و قواعد

سه شناسه معنای متفاوت دارند: `PaymentId` intent پایدار برای یک reservation؛ `PaymentAttemptId` تلاش در یک gateway؛ `ProviderOperationId` کلید پایدار اثر خارجی همان gateway. Retry در همان gateway همان operation ID را بازاستفاده می‌کند. تعویض gateway فقط پس از `PermanentlyUnavailable` قطعی در سطح operation مجاز است؛ `Unknown` هرگز به‌تنهایی decline یا مجوز failover نیست.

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

`Captured`, `Declined`, `Unavailable` terminal هستند. `PaymentJob` از وضعیت intent جداست: `NextRunAt`, `LeaseOwner`, `LeaseUntil`, `Fence`, شمار failure، capture message identity و `BookingDisposition` را نگه می‌دارد. Capture ثبت‌شده immutable است؛ پاسخ Booking (`Pending`, confirmed, late, conflicting, rejected) در job جدا ثبت می‌شود تا delivery دیررس یا retry واقعیت capture را پاک نکند.

`intents.reservation_id` unique است؛ درخواست‌های تکراری یا هم‌زمان برای یک reservation به همان intent می‌رسند. مبلغ و currency از validator به demo ثابت محدودند. Reader در Booking مالکیت actor، وضعیت Held و `expires_at_utc > clock_timestamp()` را بررسی می‌کند. Admission ابتدا intent را با شرط زمان DB می‌نویسد و job را در transaction همان DB ثبت می‌کند. POST admission در retry، DTO پذیرش اصلی را از فیلدهای immutable intent بازسازی می‌کند: همان `PaymentId`, `ReservationId`, مبلغ و currency، با `PaymentStatus.Pending` و `BookingDisposition.Pending`. این پاسخ replay وضعیت mutable امروز را ادعا نمی‌کند؛ `GET /api/v1/payments/{id}` برای مشاهدهٔ وضعیت جاری است.

## مسیر اصلی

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

Capture event و تغییر intent به `Captured` در یک transaction Payments commit می‌شوند. Outbox ارسال را at-least-once می‌کند، نه exactly-once. Payment consumer queue مجزا دارد؛ این fan-out را از queue با competing consumers جدا می‌کند. Queue قدیمی reservation inspection برای پیام‌های Phase 3 سیاست replay/retention عملیاتی کامل ندارد؛ routing تازه نباید آن پیام‌های pending را بی‌صدا رها کند.

## Transactionها و SQLهای مهم

Admission عمداً cross-module FK ندارد. Booking quote از contract/reader خوانده می‌شود، سپس Payments مالک دادهٔ خود است. Constraintهای migration مرزهای مهم را تقویت می‌کنند:

```sql
CREATE UNIQUE INDEX ... ON payments.intents (reservation_id);
CREATE UNIQUE INDEX ... ON payments.attempts (payment_id, gateway_index);
CREATE UNIQUE INDEX ... ON payments.attempts (operation_id);
PRIMARY KEY (gateway_index, operation_id) -- simulator_operations
PRIMARY KEY (gateway_index, notification_id) -- simulator_webhook_inbox
```

نام دقیق constraintها را migration و model تعیین می‌کنند؛ snippet بالا شکل منطقی است. Claim از زمان DB و قفل ردیف استفاده می‌کند:

```sql
SELECT * FROM payments.jobs
WHERE next_run_at <= clock_timestamp()
  AND (lease_until IS NULL OR lease_until <= clock_timestamp())
ORDER BY next_run_at, payment_id
LIMIT 1 FOR UPDATE SKIP LOCKED;
```

همان transaction، attempt/op identity را در صورت نیاز ایجاد و lease/fence را افزایش می‌دهد. Transaction commit می‌شود پیش از فراخوانی gateway. بعد از I/O، `CompleteAsync` ردیف job را lock می‌کند و فقط owner، fence و lease معتبر می‌تواند state را ثبت کند. Fence جلوی write دیررس worker قدیمی را می‌گیرد، اما به‌تنهایی اثر خارجی را خنثی نمی‌کند؛ idempotency در operation ledger جدا این مسئولیت را در simulator مدل می‌کند.

Simulator برای operation key موجود، همان تصمیم قبلی را بازمی‌گرداند و fingerprint مبلغ/currency را تطبیق می‌دهد. در `TimeoutAfterEffects` ledger در transaction خودش capture را commit می‌کند ولی اولین پاسخ را `Unknown` می‌سازد. Worker بعداً همان gateway و operation ID را reconcile می‌کند و capture واقعی ledger را می‌خواند. این timeout شبیه‌سازی‌شده است؛ نه قطع شبکهٔ واقعی بین سیستم‌های مستقل و نه تضمین provider واقعی.

Expiry-seal: اگر simulator برای operation جدید `clock_timestamp() >= ExpiresAtUtc` ببیند، به‌جای capture یک نتیجهٔ قطعی no-charge (`PermanentlyUnavailable`) را در ledger immutable ثبت می‌کند. Retry همان operation بعداً حق تبدیل این seal به charge را ندارد. این نمونهٔ آزمایشگاهی از مرزبندی زمانی است؛ رفتار واقعی provider الزاماً چنین نیست.

Unknown با backoff نمایی capped در شمار failure تا ۷ و jitter زمان‌بندی می‌شود. Timeout در `CancellationTokenSource` محدود است. Circuit breaker حافظه‌ای و per-process است: پس از آستانه، مدتی درخواست gateway را متوقف می‌کند و بعد یک درخواست probe می‌دهد. برای operation مبهم پس از cooldown نیز reconcile همان gateway لازم است. breaker durable یا cluster-wide نیست. `PermanentlyUnavailable` تنها نتیجه‌ای است که مسیر gateway بعدی را باز می‌کند؛ قطعی بودن این نتیجه فرض simulator است.

## Crash و recovery lab

| نقطهٔ crash/fault | وضعیت پایدار | اقدام امن بعدی |
|---|---|---|
| پیش از admission commit | intent/job نداریم | client همان درخواست را دوباره می‌فرستد؛ unique reservation از duplicate جلوگیری می‌کند |
| بعد از admission، پیش از worker call | job due مانده | worker claim می‌کند و operation ID را پیش از تماس پایدار می‌سازد |
| پس از claim، پیش از call | lease باقی می‌ماند | پس از انقضای lease، worker دیگر takeover می‌کند؛ همان attempt/op identity ادامه می‌یابد |
| اثر capture در simulator، پاسخ timeout | ledger می‌گوید Captured، intent هنوز Unknown | reconcile همان gateway/key؛ operation جدید یا failover ممنوع |
| timeout پیش از effects | ledger خالی، intent Unknown | همان operation retry می‌شود؛ اگر هنوز پنجره باز باشد simulator می‌تواند اثر ثبت کند |
| lease منقضی و worker قدیمی برمی‌گردد | worker جدید fence بالاتر دارد | worker قدیمی حق local complete ندارد؛ هر دو call در simulator به همان key dedupe می‌شوند |
| intent capture و Outbox transaction نامعلوم | commit کامل یا rollback کامل | query/replay از DB؛ Outbox در صورت commit منتشر می‌شود، external operation مستقل همچنان با همان key reconcile می‌شود |
| reservation پیش از capture منقضی | Booking seats آزاد می‌شوند | capture دیررس به Booking می‌رسد، `Late` disposition durable می‌شود؛ جبران/refund در Phase 5 است |
| capture event تکراری یا disorder | event با payment/message identity بررسی می‌شود | receipt و job disposition از replay جلوگیری می‌کنند؛ source capture immutable است |

Worker cancellation را حفظ می‌کند. `Unknown` پاسخ شکست قطعی نیست و نباید به کاربر به‌عنوان decline تعبیر شود. API status endpoint امکان مشاهدهٔ state را می‌دهد. Webhook simulator تنها notification identity را dedupe و validate می‌کند؛ notification خودش تصمیم charge نمی‌شود و authoritative جواب از operation ledger/reconciliation می‌آید.

## Booking، queue و مرز Phase 5

`BookingStore.ConfirmAsync(reservationId, paymentId)`، row-lock می‌گیرد. Held و نگذشته را confirm و `confirming_payment_id` را ذخیره می‌کند؛ تکرار همان payment پس از Confirmed موفقیت idempotent می‌دهد؛ payment متفاوت Conflict می‌گیرد. Unique constraint روی payment identity از اتصال همان payment به چند reservation جلوگیری می‌کند. در وضعیت Expired پاسخ `Expired` است و seat دیگر به reservation تعلق ندارد. Payments بعد از capture، نتیجهٔ Booking را مستقل از capture ثبت کرده و `PaymentBookingResolvedV1` را در Outbox می‌گذارد.

Queue capture یک subscription پایدار جداست. Consumer، message metadata و تطابق capture با intent ثبت‌شده را چک می‌کند. Resolution در transaction Payments ثبت می‌شود اما فراخوانی Booking و ذخیره receipt در دو module transaction اتمیک نیستند؛ crash بین آن‌ها با delivery مجدد و confirmation idempotent بازیابی می‌شود. Phase 5 باید process manager/Saga و compensation دیررس را اضافه کند: policy برای void/refund یا جایگزین، retry و reconciliation آن، و idempotency جبران. این فاز فقط late capture را durable و قابل تشخیص می‌کند؛ خودکار refund یا ticket issuance ندارد.

## محدودیت‌های آزمایشگاه

Actor header قابل جعل است؛ auth در scope نیست. قیمت demo ثابت است، tax/refund/partial capture موجود نیست. سه gateway deterministic simulator هستند و ledgerشان در همان PostgreSQL schema ولی transaction/context مستقل قرار دارد؛ independence از provider واقعی را ثابت نمی‌کند. Circuit breaker در حافظه است. زمان‌های booking/payment با DB clock سنجیده می‌شوند؛ registry breaker از ساعت process استفاده می‌کند. Webhook interface trusted simulator است، امضای provider یا endpoint عمومی ندارد. Test/build gate فاز هنوز نهایی نشده؛ این راهنما هیچ ادعای passing test، پوشش کامل یا measurement ندارد. پیش از اعلام تکمیل باید acceptance matrix فاز و کیفیت‌گیت واقعی بازبینی شود.

## پرسش‌های مصاحبه و پاسخ

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ [Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md) دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

