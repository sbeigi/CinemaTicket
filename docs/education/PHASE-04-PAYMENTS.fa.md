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

### ۱. چرا PaymentIntent، Attempt و ProviderOperation سه شناسه دارند؟
Intent درخواست پایدار مشتری برای یک reservation است؛ attempt مسیر یک gateway را نشان می‌دهد؛ operation شناسهٔ اثر سمت provider است. اگر retry شناسهٔ operation تازه بسازد، timeout بعد از charge می‌تواند charge دوم بسازد. جداکردن این هویت‌ها مدل داده را با عمر و دامنهٔ یکتایی هر مفهوم هماهنگ می‌کند.

### ۲. چرا unique بودن reservation در intents لازم است؟
Idempotency HTTP فقط تکرار یک key را پوشش می‌دهد. دو tab یا دو key متفاوت همچنان می‌توانند همزمان پرداخت را آغاز کنند. unique index در دیتابیس نقطهٔ نهایی serialization است و اجازهٔ فقط یک intent/charge flow برای reservation می‌دهد.

### ۳. چرا پاسخ timeout را Declined نمی‌نامیم؟
Timeout فقط می‌گوید caller جواب نگرفته است؛ درخواست ممکن است قبل از اثر، حین اثر یا بعد از commit اثر قطع شده باشد. Declined ادعای قطعی دربارهٔ عدم charge است. تبدیل ابهام به decline باعث failover و احتمال charge مضاعف می‌شود.

### ۴. چرا DB transaction را هنگام فراخوانی gateway باز نگه نمی‌داریم؟
شبکه مدت و قابلیت پیش‌بینی تراکنش را کنترل نمی‌کند. نگه‌داشتن lock اتصال و row lock را طولانی می‌کند و شکست provider به rollback اتمیک DB تبدیل نمی‌شود. الگو ابتدا operation/lease را commit می‌کند، سپس I/O، سپس نتیجه را با fencing ثبت می‌کند.

### ۵. Outbox چه چیزی را حل می‌کند و چه چیزی را نه؟
Outbox تغییر state محلی و قصد انتشار capture event را اتمیک می‌کند. این کار از گم‌شدن event بین DB و broker جلوگیری می‌کند. Outbox charge خارجی را در transaction PostgreSQL شریک نمی‌کند و به‌تنهایی exactly-once delivery یا جلوگیری از charge تکراری نیست.

### ۶. چرا outbox operation ID را جایگزین نمی‌کند؟
Outbox downstream notification را قابل بازیابی می‌کند؛ provider operation key درخواست charge را dedupe می‌کند. این دو اثر در دو سیستم و دو مرز اتمیک متفاوت‌اند. یکی برای پیام است و دیگری برای اثر پولی.

### ۷. Worker crash بعد از claim چه می‌کند؟
Claim و operation identity قبل از call commit شده‌اند. پس از پایان lease، worker بعدی ردیف را با `SKIP LOCKED` claim می‌کند، fence را افزایش می‌دهد و همان operation را ادامه می‌دهد. Lease crash recovery را ممکن می‌کند، نه تضمین اجرای دقیقاً یک‌باره.

### ۸. Fencing token در برابر چه raceای محافظت می‌کند؟
اگر worker A lease را از دست بدهد و B takeover کند، fence جدیدتر B باعث می‌شود complete دیررس A در DB رد شود. این از overwrite محلی جلوگیری می‌کند. Provider از fence ما خبر ندارد؛ برای اثر خارجی باید operation ID ثابت/idempotency جدا باشد.

### ۹. اگر gateway از idempotency پشتیبانی نکند چه می‌شود؟
Local fence فقط state محلی را کنترل می‌کند و عدم تکرار اثر بیرونی را تضمین نمی‌کند. باید provider را با query/reconciliation قابل اعتماد بررسی کرد یا اثر را در حالت ambiguous متوقف و دستی حل کرد. failover اتوماتیک بدون تضمین عدم charge امن نیست.

### ۱۰. چه زمانی failover به gateway بعدی امن است؟
فقط وقتی gateway جاری دربارهٔ همان operation نتیجهٔ قطعی no-charge و دائمی داده باشد، یا reconciliation قابل اعتماد عدم اثر را اثبات کند. Timeout، circuit-open یا exception چنین مدرکی نیست. در این کد `PermanentlyUnavailable` simulator این invariant را مدل می‌کند.

### ۱۱. Circuit breaker نباید reconciliation را برای همیشه ببندد؛ چطور؟
Breaker بعد از cooldown یک probe مجاز می‌کند. operation مبهم همچنان باید به gateway اولیه برگردد؛ open circuit موقتاً آن را عقب می‌اندازد، نه اینکه جایگزین gateway بسازد. در پیاده‌سازی فعلی registry per-process است و بعد cooldown اجازهٔ ورود می‌دهد.

### ۱۲. تفاوت retry و failover چیست؟
Retry همان عملیات را در همان gateway با همان operation identity تکرار می‌کند تا نتیجه روشن شود. Failover عملیات تازه‌ای در gateway دیگری است و تنها بعد از عدم charge قطعی gateway قبلی مجاز است. قاطی‌کردن آن‌ها بزرگ‌ترین مسیر charge مضاعف در timeout است.

### ۱۳. simulator چرا ledger جداگانه دارد؟
اگر تصمیم provider همراه تغییر state محلی در یک transaction نوشته می‌شد، timeout-after-effects واقعیِ مورد نظر را نمی‌شد نشان داد. transaction مستقل اجازه می‌دهد اثر بیرونی ثبت شود و پاسخ caller گم/نامعلوم بماند. این جداسازی آموزشی است، چون همان database هنوز زیر یک زیرساخت است.

### ۱۴. TimeoutAfterEffects چه چیزی را اثبات نمی‌کند؟
این mode، ledger commit می‌کند و سپس به caller `Unknown` می‌دهد؛ retry همان key پاسخ قبلی را بازیابی می‌کند. این یک fault model کنترل‌شده است، نه قطع TCP واقعی، نه provider واقعی و نه تضمین دوام/پروتکل‌های provider. باید این محدودیت را در گزارش شواهد گفت.

### ۱۵. Expiry-sealed no-charge چه invariantی دارد؟
پس از expiry، simulator operation تازه را به no-charge قطعی تبدیل و در ledger ثبت می‌کند. تکرار همان key تصمیم را عوض نمی‌کند؛ بنابراین retry دیرهنگام به charge تبدیل نمی‌شود. مدل واقعی provider را تضمین نمی‌کند، اما نشان می‌دهد deadline باید در مرز اثر enforce شود، نه فقط UI/API.

### ۱۶. چرا authoritative time از PostgreSQL می‌آید؟
Workerها و API instanceها ممکن است ساعت متفاوت داشته باشند. `clock_timestamp()` مرجع مشترک برای admission, lease, retry و expiry در DB است. Clock skew process-side breaker هنوز موجود است؛ آن را باید از correctness-critical deadline جدا دانست.

### ۱۷. آیا lease زمان انقضای reservation را تمدید می‌کند؟
خیر. Lease فقط مالکیت موقت کار worker را تنظیم می‌کند. Payment expiry از hold اصلی Booking می‌آید و simulator هنگام operation جدید deadline را می‌سنجد. طولانی‌شدن worker نباید seat hold را تمدید کند.

### ۱۸. چرا decline از unknown جداست؟
Decline نتیجهٔ قطعی و terminal است؛ retry charge در همان intent نباید آن را به capture تبدیل کند. Unknown فقط کمبود دانش است و با reconciliation حل می‌شود. State machine این تفاوت را برای policy و API قابل مشاهده می‌کند.

### ۱۹. چرا مبلغ و currency در fingerprint operation ledger هستند؟
کلید idempotency باید به همان عملیات با همان پارامترها اشاره کند. بازاستفاده از operation ID با مبلغ متفاوت باید conflict/invariant violation شود، نه اینکه پاسخ قبلی به charge متفاوت نسبت داده شود. ledger مبلغ و currency را تطبیق می‌دهد.

### ۲۰. چرا فقط یک intent برای هر reservation، حتی پس از decline؟
سیاست فعلی روی ساده‌سازی و جلوگیری از موازی‌شدن charge تمرکز دارد. Retry admission همان intent موجود را می‌دهد و آن را restart نمی‌کند. ساخت attempt مجدد پس از decline نیازمند policy صریح دربارهٔ پرداخت مجدد و همان reservation است و در این slice گسترش داده نشده.

### ۲۱. اگر capture موفق شود ولی hold منقضی شده باشد چه می‌کنیم؟
Booking confirmation نتیجهٔ Expired می‌دهد و Payments `Late` را پایدار ثبت می‌کند. این مانع پنهان‌شدن capture می‌شود، اما پول را برنمی‌گرداند. Phase 5 باید جبران idempotent، refund/void و بازیابی crash را طراحی کند.

### ۲۲. چرا همان payment می‌تواند confirmation را replay کند؟
Delivery حداقل یک‌بار است و consumer ممکن است پس از Booking commit ولی پیش از receipt محلی crash کند. Booking همان payment ID را می‌شناسد و موفقیت را دوباره برمی‌گرداند. payment متفاوت Conflict است تا identity دیگری نتواند تأیید قبلی را ادعا کند.

### ۲۳. Receipt و Booking confirmation اتمیک‌ان؟
نه، چون moduleها مالک transaction و schema جدا دارند. Consumer ابتدا Booking را idempotently confirm می‌کند، سپس receipt/disposition را در Payments commit می‌کند. Crash بین آن‌ها پیام را دوباره می‌آورد و confirmation تکراری همان payment امن است؛ این Saga کامل نیست.

### ۲۴. چرا queue جدا برای capture لازم است؟
یک queue با competing consumers هر پیام را فقط به یکی از مصرف‌کنندگان می‌دهد؛ این fan-out نیست. Subscription منطقی مستقل باید durable queue خودش را داشته باشد تا افزودن consumer آینده پیام‌هایش را از consumer دیگر ندزدد. قرارداد و event ID نیز باید ثابت بماند.

### ۲۵. Webhook duplicate/unordered را چطور اداره می‌کنیم؟
Simulator notification با `(gateway, notificationId)` dedupe می‌شود و operation/attempt identity باید با دادهٔ durable جور باشد. Webhook تصمیم charge را تعیین نمی‌کند؛ notification معتبر فقط job جاریِ واجد شرایط و بدون lease را برای reconcile بیدار می‌کند. اگر receipt موجود نشان دهد capture قبلاً resolve شده، تکرار یا outcome ناسازگار باید به‌عنوان conflict تشخیص داده شود، نه آنکه نتیجهٔ immutable را بازنویسی کند. ترتیب notification مرجع state نیست؛ ledger/operation result است.

### ۲۶. آیا webhook inbox فعلی امنیت provider را حل کرده؟
خیر. Interface داخلی و trusted simulator است و امضای cryptographic، key rotation، replay window یا endpoint عمومی ندارد. Production-grade ingress باید اصالت provider و payload را مستقل تأیید کند و اطلاعات حساس را log نکند.

### ۲۷. چرا Booking quote از actor-scoped reader می‌آید؟
Payments نباید به دادهٔ داخلی Booking یا دیتابیسش وابسته شود. Contract حداقلی مالکیت و پنجرهٔ قابل پرداخت را به Payments می‌دهد؛ مبلغ این نسخه fixed demo است. Header actor صرفاً تمرینی است و در production باید از principal احراز هویت‌شده استخراج شود.

### ۲۸. آیا استعلام Booking و admission Payments اتمیک است؟
خیر؛ بین خواندن quote و درج intent وضعیت ممکن است تغییر کند. شرط expiry دوباره در Payments admission با DB clock بررسی می‌شود، ولی تغییر وضعیت Booking در transaction مستقل است. Capture بعدی باید نتیجهٔ نهایی Booking را بپذیرد و late disposition را ثبت کند.

### ۲۹. چرا `SKIP LOCKED` و batch محدود؟
چند worker می‌توانند کارهای مستقل را بردارند، بدون انتظار روی همان ردیف. batch و poll محدود فشار را کنترل می‌کنند و cancellation/shutdown را ممکن می‌سازند. این ترتیب global یا تضمین fairness نیست؛ query order فقط انتخاب محلی کارهای due را مرتب می‌کند.

### ۳۰. چه شواهدی برای ادعای production readiness لازم است؟
صرفاً unit tests کافی نیست: PostgreSQL/RabbitMQ integration، duplicate و race، restart, lease takeover، uncertain commit، audit، migration/Compose/CI، security/auth، telemetry و provider-specific guarantees لازم‌اند. این phase هنوز quality gate نهایی pending دارد؛ نباید نتیجهٔ اجرا نشده یا اندازه‌گیری خیالی گزارش کرد.

### ۳۱. Phase 5 چه چیزی اضافه می‌کند؟
Process manager/Saga وضعیت چندمرحله‌ای را دنبال می‌کند و compensation را با هویت idempotent و retry/reconciliation مدیریت می‌کند؛ برای نمونه capture دیررس بعد از expiration را به void/refund policy می‌برد. Phase 4 فقط capture و نتیجهٔ Booking را ثبت می‌کند و جبران مالی یا صدور ticket انجام نمی‌دهد.

