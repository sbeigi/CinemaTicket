# Phase 5 — Saga، جبران و Ticketing

این راهنما رفتار فعلی Phase 5 را بر اساس [مشخصات فاز](../phases/PHASE-05-SAGA-TICKETING.md) و کد repository توضیح می‌دهد. Saga در این پیاده‌سازی یک process manager پایدار در ماژول Fulfillment است؛ تراکنش سراسری میان Booking، Payments، Ticketing و Fulfillment وجود ندارد. هر ماژول واقعیت‌های خودش را در دیتابیس خودش ثبت می‌کند و پیام‌رسانی و retry فاصله‌های بین آن‌ها را پوشش می‌دهد.

## نقشهٔ کد

| مسئولیت | مسیرهای اصلی |
| --- | --- |
| state و transitionهای Saga | `src/Modules/Fulfillment/Fulfillment.Domain/FulfillmentProcess.cs` |
| دریافت facts، Inbox، lock و job lease | `src/Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs`, `FulfillmentStore.cs`, `FulfillmentWorker.cs` |
| اجرای effect و نگاشت نتیجه | `src/Modules/Fulfillment/Fulfillment.Application/FulfillmentCommands.cs` |
| refund durable و simulator receipt | `src/Modules/Payments/Payments.Infrastructure/PaymentRefunds.cs` |
| اعلام capture و ثبت disposition | `src/Modules/Payments/Payments.Infrastructure/PaymentStore.cs`, `PaymentBookingResolution.cs` |
| اعتبارسنجی هویت و seats برای ticket | `src/Modules/Booking/Booking.Infrastructure/ConfirmedReservationForTicketingReader.cs` |
| issuance idempotent | `src/Modules/Ticketing/Ticketing.Application/TicketIssuer.cs`, `src/Modules/Ticketing/Ticketing.Infrastructure/TicketingStore.cs` |

## جریان و مرزهای ماژول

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

`Payments` پس از capture، event را به outbox می‌سپارد. Consumer مستقل Payments آن capture را به Booking می‌برد؛ نتیجهٔ Booking در Payments پایدار می‌شود و event دیگری منتشر می‌کند. Saga هم event capture و هم event نهایی disposition را می‌بیند. بنابراین صرف رسیدن capture برای ticket‌دادن کافی نیست: تنها `Confirmed` اثر `IssueTickets` می‌سازد. dispositionهای `Late`، `Conflicting` و `Rejected` به مسیر refund می‌روند.

در `FulfillmentConsumer`، envelope باید version/event شناخته‌شده و metadata سازگار داشته باشد: MessageId در envelope، MassTransit و payload یکسان؛ correlation همان reservation؛ timestamp همسان؛ و causation header معتبر. Fingerprint با SHA-256 از event type، contract version، causation و payload canonical ساخته می‌شود.

## State machine و ترتیب پیام‌ها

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

کد state machine در `FulfillmentProcess.Observe` است. `ReservationHeld` process را آماده نگه می‌دارد؛ `ReservationExpired` فقط از `AwaitingPayment` به `Expired` می‌رود. capture هم در حالت عادی و هم پس از انقضا payment را bind کرده و به `AwaitingConfirmation` می‌برد. این نکته، late capture را از دست نمی‌دهد: تصمیم واقعی برای refund با disposition می‌آید.

Disposition معتبر برای scheduling اثر به‌تنهایی کافی است؛ لازم نیست capture event زودتر رسیده باشد. `ObserveResolution` payment را bind می‌کند، اثر و یک `OperationId` پایدار را ثبت می‌کند و job را فعال می‌سازد. اگر capture دیرتر برسد، همان payment باید match شود. Payment متفاوت یا اثر مخالف (مثلاً `BookingConfirmed` پس از انتخاب refund) Conflict است و نباید تصمیم قبلی را عوض کند. رویدادهای تکراری یا دیررس هم state نهایی را به عقب نمی‌برند. برای هر reservation فقط یک process و هر payment فقط یک reservation مجاز است؛ unique index `ux_fulfillment_payment` این invariant را در DB نیز اعمال می‌کند.

`OperationId` با اولین resolution ساخته و در process ذخیره می‌شود، پس retry کار بیرونی identity تازه‌ای تولید نمی‌کند. `MessageId`ها برای هر event مستقل‌اند و Inbox تکرار همان پیام را dedupe می‌کند؛ این دو شناسه نقش متفاوت دارند: پیام delivery را dedupe می‌کند و operation اثر تجاری را.

## Transactionها، SQL و locking

### دریافت signal و Inbox در Fulfillment

`FulfillmentStore.ObserveAsync` این کارها را در یک transaction PostgreSQL انجام می‌دهد:

1. درج `(message_id, fingerprint, processed_at)` در `fulfillment.inbox` با `ON CONFLICT (message_id) DO NOTHING`.
2. اگر پیام جدید بود، درج process اولیه با `ON CONFLICT (reservation_id) DO NOTHING`.
3. قفل process با `SELECT ... FROM fulfillment.processes WHERE reservation_id = ... FOR UPDATE`.
4. اجرای transition در domain و ذخیرهٔ process؛ اگر effect تازه ساخته شد، job هم درج می‌شود.
5. commit مشترک Inbox، process و job.

تکرار همان MessageId با fingerprint یکسان `Success(false)` می‌گیرد و هیچ اثر دیگری ندارد؛ همان MessageId با payload دیگر `Fulfillment.Signal.IdentityConflict` می‌دهد. اگر process و Inbox ثبت شوند باید با هم commit شوند؛ خطای transition یا DB نباید پیام را به‌عنوان processed باقی بگذارد.

### Claim، lease و fencing

Worker هر بار یک scope ایجاد و command dispatcher را داخل همان scope resolve می‌کند. `ClaimAsync` transaction می‌گیرد و job قابل اجرا را با این الگو انتخاب می‌کند:

```sql
SELECT * FROM fulfillment.jobs
WHERE due_at <= clock_timestamp()
  AND (lease_until IS NULL OR lease_until <= clock_timestamp())
ORDER BY due_at, reservation_id
LIMIT 1 FOR UPDATE SKIP LOCKED;
```

سپس owner، `lease_until` مبتنی بر `clock_timestamp()` و `fence = fence + 1` ثبت و claim برگردانده می‌شود. `SKIP LOCKED` اجازه می‌دهد workerهای موازی jobهای متفاوت بردارند. Lease به‌تنهایی کافی نیست: worker قدیمی ممکن است بعد از انقضا از خواب بیدار شود. بنابراین `FinishAsync` دوباره job را `FOR UPDATE` قفل می‌کند و فقط وقتی owner و fence با claim برابر و lease هنوز معتبر است state را تکمیل می‌کند. Worker stale نمی‌تواند نتیجهٔ worker جدید را overwrite کند.

اثر خارجی بیرون transaction Fulfillment اجرا می‌شود؛ این intentional است. قفل DB در طول فراخوانی یک ماژول دیگر نگه داشته نمی‌شود. در crash پس از commit ماژول مقصد و پیش از `FinishAsync`، job دوباره اجرا می‌شود و مقصد با operation id آن را idempotent تشخیص می‌دهد. outcome از نوع Retry همان state pending را نگه می‌دارد و `due_at` را با backoff نمایی محدودشده به ۷ retry و jitter تنظیم می‌کند. `Rejected` به `ReviewRequired` ختم می‌شود تا تضاد قطعی بی‌نهایت retry نشود.

## Ticketing: اثبات مجوز و اتمیک‌بودن issuance

`TicketIssuer` ورودی را از نظر شناسه‌های خالی بررسی می‌کند، سپس `IConfirmedReservationForTicketing.FindAsync(reservationId, paymentId)` را صدا می‌زند. Reader در Booking فقط reservationای را می‌خواند که `Status == Confirmed` و `ConfirmingPaymentId == paymentId` باشد و seatهای همان screening را مرتب‌شده برمی‌گرداند. Ticketing دوباره تعداد seat (۱ تا ۲۰)، یکتایی و خالی‌نبودن IDها را اعتبارسنجی می‌کند. این read contract به Ticketing اجازه نمی‌دهد صرفاً از روی event یا درخواست Saga بلیت صادر کند.

در دیتابیس Ticketing، `TicketingStore.IssueAsync` با isolation level `ReadCommitted` transaction باز می‌کند. ابتدا `ticketing.ticket_issuances` را با operation/reservation/payment درج می‌کند و `ON CONFLICT DO NOTHING` دارد؛ اگر درج موفق شد، همهٔ `tickets` و issuance در همان transaction commit می‌شوند. constraintها enforce می‌کنند که operation، reservation و payment هرکدام فقط به یک issuance تعلق بگیرند و در یک issuance seat تکراری نباشد.

اگر insert با conflict روبه‌رو شود، store رکوردهای منطبق با operation، reservation یا payment را می‌خواند. `AlreadyIssued` فقط زمانی است که تنها رکورد، همان operation/reservation/payment باشد و مجموعهٔ seatهای ذخیره‌شده دقیقاً با مجموعهٔ درخواست یکی باشد. هر identity یا seat mismatch برابر `Conflict` است؛ پس replay نمی‌تواند با همان key، محتوای دیگری را جعل کند.

## Payments refund: fence و idempotency

`PaymentRefunds.PrepareAsync` transaction مستقلی باز می‌کند و `payments.jobs` را برای payment با `FOR UPDATE` قفل می‌کند. Refund مجاز است فقط وقتی intent متعلق به همان reservation و `Captured` باشد و disposition نه `Pending` باشد و نه `Confirmed`. این شرط fence اصلی است: refund فقط برای تصمیم unsuccessful Booking پذیرفته می‌شود؛ confirmation موفق نمی‌تواند به‌طور عادی وارد مسیر جبران شود.

برای جلوگیری از رقابت operation identity، transaction-level advisory lock با کلید hash شده از `operationId` گرفته می‌شود. جدول `payments.refunds` کلید اصلی‌اش payment است و روی operationId و refundId نیز unique index دارد؛ بنابراین هر payment حداکثر یک refund durable دارد و یک operation به دو payment تخصیص نمی‌یابد. Replay فقط وقتی claim موجود را می‌پذیرد که operationId و reservationId هر دو یکسان باشند.

قبل از ایجاد refund، کد attempt و provider operation مربوط به gateway فعلی را بررسی می‌کند: charge باید `Captured` و amount/currency باید عین intent باشند. رکورد refund با `Status=0` و شناسه‌های پایدار در transaction Payments commit می‌شود. سپس شبیه‌ساز provider در transaction جداگانه یک receipt در `payments.simulator_refund_operations` می‌نویسد. این جداکردن مرز خارجی را مدل می‌کند؛ DB واقعی و provider واقعی تراکنش مشترک ندارند.

اگر process پس از اثر provider و پیش از تکمیل DB متوقف شود، retry همان `RefundId` را پیدا می‌کند. پیش از پذیرش replay، gateway، provider operation، amount و currency با fingerprint claim تطبیق داده می‌شود؛ mismatch exception غیرمنتظره و خطای programming/integrity است، نه refund جدید. `CompleteAsync` فقط با receipt موجود، همان payment/operation/refund را به `Status=1` می‌برد و `Refunded` برمی‌گرداند.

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

تنظیم simulator می‌تواند timeout پیش از اثر یا timeout پس از اثر را شبیه‌سازی کند. اولی `Retry` می‌دهد و اجرای بعدی اثر را انجام می‌دهد. دومی اثر را ساخته ولی `Retry` برمی‌گرداند؛ اجرای بعدی receipt را می‌یابد و بدون تکرار اثر، refund را کامل می‌کند. این قرارداد در برابر timeout مبهم است: ابتدا identity اصلی را resolve می‌کند، سپس فقط در نبود اثر همان operation را ادامه می‌دهد.

## Duplicate، out-of-order و failure matrix

| رخداد | نتیجهٔ مورد انتظار در پیاده‌سازی |
| --- | --- |
| پیام تکراری با MessageId و payload یکسان | Inbox fingerprint match؛ بدون transition تکراری |
| MessageId تکراری با payload متفاوت | Conflict برای identity reuse |
| capture پیش از reservation-created | process از capture ساخته می‌شود؛ event رزرو تکراری بعداً state را downgrade نمی‌کند |
| Booking disposition پیش از capture | disposition payment را bind و job effect را schedule می‌کند؛ capture دیرتر باید همان payment باشد |
| reservation منقضی، سپس capture | process از Expired به AwaitingConfirmation می‌رود؛ Booking disposition تعیین می‌کند ticket یا refund |
| booking confirmed | تنها مسیر ticket؛ Ticketing دوباره Booking را با paymentId می‌خواند |
| booking late/conflicting/rejected | مسیر RefundPending؛ Payments disposition موفق را رد می‌کند |
| crash بعد از ticket commit، قبل از Saga finish | همان operation دوباره اجرا؛ Ticketing `AlreadyIssued` می‌دهد |
| crash پس از refund provider effect | receipt با همان refundId بازیابی و status تکمیل می‌شود |
| lease منقضی و worker قدیمی finish کند | owner/fence/lease check آن را نادیده می‌گیرد |
| replay با seats یا fingerprint مالی متفاوت | Ticketing conflict یا refund fingerprint mismatch؛ اثر جدید پذیرفته نمی‌شود |

محدودیت معنایی: `ReviewRequired` terminalِ خودکار برای conflict/rejection است؛ کد حاضر فرآیند انسانی review را پیاده‌سازی نمی‌کند. همچنین simulator مدلی از provider receipt است، نه یک اتصال واقعی به payment gateway.

## قراردادها و شواهد تست

قراردادهای موجود شامل `PaymentCapturedV1`، `PaymentBookingResolvedV1`، read contract تأیید Booking برای Ticketing، `ITicketIssuer`، `IPaymentRefunds` و outcomeهای سه‌گانهٔ `Completed/Retry/Rejected` هستند. MessageId هویت delivery است و در Inbox بررسی می‌شود؛ OperationId هویت اثر تجاری است و در ماژول مقصد برای replay پایدار می‌ماند.

تست‌های نهایی Fulfillment در `tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs` و `FulfillmentBrokerTests.cs` هستند. تست PostgreSQL هشت signal را هم‌زمان و بدون process اولیه می‌فرستد و یک process و یک job را بررسی می‌کند. تست lease زمان را در PostgreSQL منقضی می‌کند، افزایش fence را می‌سنجد و نشان می‌دهد owner قدیمی نمی‌تواند state را تمام کند. تست RabbitMQ پس از commit شدن دو ticket، با trigger تستی ثبت state نهایی Saga را fail می‌کند؛ پس از restart، job با OperationId اصلی کامل می‌شود و issuance/ticket تکراری ایجاد نمی‌شود. seat IDهای صادرشده با مجموعهٔ دقیق seatهای رزرو مقایسه می‌شوند. سناریوی late capture نیز یک refund durable و دقیقاً یک اثر شبیه‌ساز را بررسی می‌کند.

گیت کامل محلی Phase 5 در ۱۴ دسامبر ۲۰۲۶ پاس شد: **۲۵۱ تست Release، بدون failure و بدون skip** شامل ۷۳ unit، ۳۲ architecture و ۱۴۶ integration test با PostgreSQL 18.7 و RabbitMQ 4.3.6. Restore و build با صفر warning/error موفق بود؛ NuGet transitive audit در ۳۴ project آسیب‌پذیری گزارش نکرد؛ بررسی EF برای هر شش ماژول هیچ pending model change نداشت؛ `docker compose config --quiet`، `actionlint` نسخهٔ 1.7.7 و `git diff --check` هم موفق بودند. گزارش فنی این مرحله در [گزارش Phase 5](../phases/PHASE-05-SAGA-TICKETING.md) و checkpoint در [وضعیت اجرای پایدار](../EXECUTION-STATE.md) است.

این شواهد فقط رفتار محلی آزمایشگاه را ثابت می‌کنند. تست‌ها از provider شبیه‌ساز استفاده می‌کنند؛ hosted GitHub Actions برای تغییرات تأیید نشده/منتشرنشده اجرا نشده و از ظرفیت production ادعایی نداریم. محدودیت‌هایی مانند auth تولیدی، فرایند انسانی `ReviewRequired`، retention محدود Inbox/Outbox، stress اختصاصی circuit breaker و از دست‌رفتن acknowledgement شبکه‌ای PostgreSQL همچنان خارج از این فازند.

## پرسش‌های مصاحبه

### چرا Saga یک transaction طولانی روی چند ماژول باز نمی‌کند؟

چون هر ماژول مالک persistence و invariant خودش است و دیتابیس مشترک/transaction توزیع‌شده coupling و failure mode نامناسب می‌سازد. Saga fact را durable می‌کند، effect مقصد را خارج از transaction اجرا می‌کند و در صورت crash با operation identity پایدار replay می‌کند. این الگو consistency نهایی می‌دهد، نه atomicity سراسری.

### چرا هم MessageId و هم OperationId لازم‌اند؟

MessageId هویت delivery/event است و Inbox همان delivery را dedupe می‌کند. OperationId هویت اثر تجاری است که ممکن است چند delivery یا چند اجرای worker داشته باشد. اگر فقط MessageId بود، event جدیدی که همان effect را می‌خواهد می‌توانست تکرار اثر بسازد؛ اگر فقط OperationId بود، تشخیص reuse یک MessageId با payload متفاوت دشوار می‌شد.

### چه مشکلی را `FOR UPDATE SKIP LOCKED` حل می‌کند و چه مشکلی را حل نمی‌کند؟

چند worker می‌توانند صف مشترک را بدون انتظار روی همان ردیف، موازی claim کنند. این روش تضمین exactly-once نمی‌دهد و جلوی stale worker پس از پایان lease را نمی‌گیرد؛ fencing token و idempotency مقصد لازم‌اند.

### چرا Ticketing خودش Booking را می‌خواند، در حالی که Saga از Confirmed خبر دارد؟

چون event یک trigger است، نه مدرک مجوز نهایی برای صدور ticket. Ticketing شناسهٔ payment متصل به confirmation و seats فعلی آن reservation را از read contract معتبر می‌گیرد؛ این دفاع مستقل مانع صدور ticket با payment اشتباه یا دادهٔ ناقص می‌شود.

### چرا refund claim و provider receipt در دو transaction هستند؟

در سامانهٔ واقعی، دیتابیس Payments و provider در یک commit اتمیک شرکت نمی‌کنند. ثبت claim پیش از تماس، operation/refund identity را پایدار می‌کند؛ receipt provider نتیجهٔ بیرونی را قابل‌بازیابی می‌کند. در timeout مبهم، retry همان identity و fingerprint را بررسی می‌کند تا اثر دوباره یا با مبلغ/ارز متفاوت اعمال نشود.

### اگر timeout باعث شود refund انجام شده باشد اما پاسخ به Saga نرسد، چه اتفاقی می‌افتد؟

job با همان operationId دوباره claim می‌شود. Payments claim و refundId قبلی را بازیابی می‌کند، simulator receipt را با fingerprint charge اعتبارسنجی می‌کند، status را complete می‌کند و `Refunded` می‌دهد. Saga سپس فقط با lease/fence جاری به `Refunded` می‌رود.

### چه تضمینی دربارهٔ ترتیب پیام‌ها داریم؟

State machine برای capture پس از Expired مسیر دارد و resolution می‌تواند قبل از capture effect را schedule کند. payment ID bind شده و transitionهای ناسازگار رد می‌شوند. این تضمین به تحمل eventهای شناخته‌شده و معتبر مربوط است؛ envelope ناسازگار یا contract ناشناخته عمداً خطا می‌دهد تا broker retry/dead-letter policy آن را مدیریت کند.
