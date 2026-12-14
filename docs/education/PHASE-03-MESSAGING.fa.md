# پیام‌رسانی قابل‌اعتماد در CinemaTicket: Outbox، Inbox و RabbitMQ

این راهنما پیاده‌سازی واقعی Phase 3 را توضیح می‌دهد. نمونهٔ اصلی، ثبت Screening در Scheduling، انتشار `ScreeningCreatedV1` و ساخت Inventory در Booking است. سامانه از تحویل exactly-once در شبکه ادعا نمی‌کند؛ هدف، انتشار at-least-once و جلوگیری از تکرار اثر محلی به‌کمک PostgreSQL transaction و Inbox است. تنظیمات و رفتارهایی که صرفاً طراحی آموزشی‌اند با رفتار موجود اشتباه گرفته نشده‌اند.

## مسیر مطالعه

۱. `Scheduling.Contracts/ScreeningCreatedV1.cs` و `ScreeningSnapshot.cs` برای wire contract و snapshot؛ ۲. `Scheduling.Application/Screenings.cs` و کلاس `ScreeningStore` در `Scheduling.Infrastructure/Registration.cs` برای مسیر ایجاد؛ ۳. migrationهای Scheduling و Booking برای schema؛ ۴. `CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs` برای claim، lease و fencing؛ ۵. `OutboxPublisher.cs` و `RabbitMqOutboxTransport.cs` برای publish؛ ۶. `Booking.Application/ScreeningCreatedWorkflow.cs`، `Booking.Infrastructure/BookingStore.cs` و `ScreeningCreatedConsumer.cs` برای اعتبارسنجی و Inbox؛ ۷. `CinemaTicket.Api/MessagingRegistration.cs` برای topology و policyها؛ ۸. آزمون‌های `OutboxPostgresTests`، `OutboxDeliveryRecoveryTests`، `BookingOutboxPostgresTests`، `BookingInboxPostgresTests` و `BookingInboxBrokerFailureTests`.

## مرزها و جریان پیام

```mermaid
flowchart LR
  A[Scheduling API] --> B[Scheduling Application]
  B -->|یک PostgreSQL transaction| C[(Screening + seat snapshot + Outbox)]
  C --> D[OutboxPublisher BackgroundService]
  D -->|MassTransit Send + publisher confirmation| E[RabbitMQ exchange]
  E --> F[durable Booking endpoint queue]
  F --> G[ScreeningCreatedConsumer]
  G --> H[Booking dispatcher]
  H -->|یک Booking transaction| I[(Inbox + inventory marker + seats)]
```

**Domain Event** بیانگر اتفاق در مدل داخلی یک ماژول است و زبان یا lifetime مدل همان ماژول را دارد. **Integration Event** قرارداد پایدار و نسخه‌دار بین ماژول‌هاست. Domain به RabbitMQ وابسته نیست. در این برش، `ScreeningCreatedV1` قرارداد immutable است؛ فهرست صندلی‌ها کپی و به collection فقط‌خواندنی تبدیل می‌شود. `EventType` برابر `Scheduling.ScreeningCreated` و نسخه `1` است؛ نام CLR یا assembly به‌عنوان شناسهٔ دائمی wire استفاده نشده است. `MessageId`, `OccurredAtUtc`, `CorrelationId`, `CausationId`, `SourceModule`, `ScreeningId`, `LayoutVersion` و snapshot صندلی‌ها حمل می‌شوند.

Snapshot کامل انتخاب شده است: Booking برای ساخت Inventory به read آنلاین از Scheduling نیاز ندارد و payload با رویداد هم‌زمان و تغییرناپذیر است. هزینه‌ها، payload بزرگ‌تر و وابستگی مصرف‌کننده به schema snapshot هستند. تغییر ناسازگار باید نسخهٔ قرارداد تازه‌ای داشته باشد. مسیر دستی فعلی نیز وجود دارد: `POST /api/v1/booking/screenings/{screeningId}/inventory`. مسیر event و endpoint هر دو از قاعدهٔ عدم بازنویسی Inventory موجود پیروی می‌کنند؛ snapshot متفاوت برای Screening موجود conflict است.

## Dual Write و Outbox

اگر برنامه Screening را در PostgreSQL commit کند و سپس جداگانه به RabbitMQ publish کند، crash بین دو کار موجب جاافتادن پیام می‌شود. اگر ابتدا publish کند و DB rollback شود، پیام به واقعیتی اشاره می‌کند که commit نشده است. این Dual Write است. Scheduling رکورد Screening، صندلی‌های snapshot و Outbox را با `SaveChangesAsync` در همان `SchedulingDbContext` می‌نویسد؛ Booking نیز تغییرات رزرو/انقضا و رویدادهای خودش را در تراکنش Booking می‌نویسد. Publish داخل تراکنش کسب‌وکار انجام نمی‌شود.

در migration واقعی هر ماژول جدول `outbox_messages` در schema خودش دارد؛ Scheduling در `scheduling` و Booking در `booking`. ستون‌ها شامل `message_id uuid` (کلید اصلی)، `event_type`, `contract_version`, `payload jsonb`, `occurred_at_utc`, شناسه‌های correlation/causation، `state`, `attempt_count`, `next_attempt_at_utc`, `published_at_utc`, `last_failure`, `lease_owner`, `lease_expires_at_utc` و `fencing_token` هستند. قیود lifecycle حالت‌های pending/processing/published/failed را با lease و published timestamp سازگار نگه می‌دارند. partial indexهای `ix_outbox_pending` و `ix_outbox_processing` مسیر claim را پشتیبانی می‌کنند. JSONB قالب‌بندی بایت‌به‌بایت متن اصلی را حفظ نمی‌کند.

این بخش از `ScreeningStore` در `Scheduling.Infrastructure/Registration.cs` مرز ذخیره‌سازی را نشان می‌دهد. نگاشت صندلی‌ها و پاک‌سازی change tracker در نمونه کوتاه شده‌اند.

```csharp
db.Screenings.Add(screening);
var messageId = Guid.CreateVersion7();
var message = new ScreeningCreatedV1(messageId, occurredAt,
    screening.Id.Value, null, screening.Id.Value, screening.LayoutVersion, seatSnapshot);
db.Set<OutboxMessage>().Add(OutboxMessage.Create(
    message.MessageId, ScreeningCreatedV1.LogicalEventType,
    ScreeningCreatedV1.Version, occurredAt, message.CorrelationId!.Value,
    message.CausationId, message));
await db.SaveChangesAsync(cancellationToken);
```

Booking reservation success بوسیلهٔ idempotency replay، reservation یا outbox event جدید نمی‌سازد؛ انقضای رزرو و رویداد `ReservationExpiredV1` نیز در همان تراکنش ثبت می‌شوند. پیام‌های Booking در این فاز تولید می‌شوند اما مصرف‌کنندهٔ آن‌ها در این برش پیاده‌سازی نشده است.

## Claim واقعی Outbox، lease و fencing

`PostgresOutbox.ClaimAsync` از زمان PostgreSQL استفاده می‌کند. پیش از claim، leaseهای منقضی با تلاش تمام‌شده به failed منتقل می‌شوند. سپس query زیر بخشی از SQL واقعی claim است (شناسهٔ schema/table در کد از schema تنظیم‌شده ساخته و quote می‌شود):

```sql
WITH candidates AS (
    SELECT message_id
    FROM scheduling.outbox_messages
    WHERE attempt_count < @maximum AND (
        (state = 'pending' AND next_attempt_at_utc <= statement_timestamp())
        OR (state = 'processing' AND lease_expires_at_utc <= statement_timestamp())
    )
    ORDER BY CASE WHEN state = 'pending' THEN next_attempt_at_utc
                  ELSE lease_expires_at_utc END, message_id
    LIMIT @batch
    FOR UPDATE SKIP LOCKED
)
UPDATE scheduling.outbox_messages AS message
SET state = 'processing', lease_owner = @owner,
    lease_expires_at_utc = clock_timestamp() + @lease,
    attempt_count = attempt_count + 1,
    fencing_token = fencing_token + 1
FROM candidates
WHERE message.message_id = candidates.message_id
RETURNING message.message_id, event_type, contract_version, payload::text,
          occurred_at_utc, correlation_id, causation_id,
          fencing_token, attempt_count;
```

Claim transaction پیش از network publish commit می‌شود. `SKIP LOCKED` اجازه می‌دهد چند publisher ردیف‌های متفاوت را بدون انتظار برای lock یکدیگر بگیرند؛ ترتیب کلی یا fairness تضمین نمی‌شود. updateهای نهایی با `message_id + lease_owner + fencing_token + state + lease معتبر` شرط می‌شوند؛ worker قدیمی پس از takeover نمی‌تواند وضعیت مالک جدید را بنویسد. lease پیش‌فرض ۳۰ ثانیه و publish timeout پیش‌فرض ۵ ثانیه است؛ registration الزام می‌کند lease دست‌کم ۴ ثانیه از timeout بیشتر باشد. `RenewAsync` موجود است، اما publisher در مسیر عادی آن را فراخوانی نمی‌کند، زیرا timeout محدود است.

`MaximumAttempts` برابر ۱۰ است. خطاهای موقت با exponential backoff دارای jitter زمان retry می‌گیرند. قرارداد نامعتبر terminal است؛ پس از تلاش نهایی/lease تمام‌شدهٔ نهایی، پیام failed می‌شود. `RequeueAsync(messageId, fencingToken)` مسیر دستی و محدود برای بازگردانی failed به pending است. خطاهای ثبت‌شده کدهای ثابت و کوتاه‌اند، نه متن exception یا دادهٔ payload. shutdown در زمان publish claim را آزاد نمی‌کند؛ lease منقضی می‌شود و پیام قابل‌بازیابی است.

## RabbitMQ، MassTransit و تأییدها

Host تنها composition root است. وقتی `Messaging:Enabled` فعال باشد، `MessagingRegistration` URI دارای credential را می‌خواند، publisher confirmation را روشن می‌کند و MassTransit/RabbitMQ را ثبت می‌کند. endpoint پیش‌فرض `cinematicket-booking-screening-created-v1` و exchange پیش‌فرض `${EndpointName}-events` است؛ هر دو از حروف کوچک، عدد و خط تیره validate می‌شوند. endpoint durable و non-auto-delete است و exchange به آن bind می‌شود. endpoint برای این consumer prefetch را `2 * ConsumerConcurrency` می‌گذارد؛ concurrency پیش‌فرض ۴ است. retry در consumer فقط دو interval دارد: ۲۵۰ms و ۱s؛ `PermanentScreeningMessageException` retry نمی‌شود. این مقادیر تضمین throughput نیستند.

Exchange پیام را طبق binding/routing به queueها می‌رساند؛ queue محل انتظار مصرف‌کننده است. Durable بودن queue و persistent بودن پیام در کد تنظیم شده‌اند. این‌ها به‌تنهایی replication، backup یا در دسترس‌بودن broker را تضمین نمی‌کنند. `RabbitMqOutboxTransport` envelope ثابت MassTransit را می‌فرستد، `MessageId` و `CorrelationId` را در transport context نیز می‌گذارد، `CausationId` را header می‌کند، `Mandatory=true` می‌گذارد تا unroutable publish به‌عنوان برگشت قابل‌تشخیص باشد. `PublisherConfirmation=true` است؛ publisher فقط بعد از بازگشت موفق Send و کنترل timeout، Outbox را Published می‌کند. اگر پیام به broker برسد ولی پاسخ تأیید گم شود، نتیجه نامعلوم است و retry ممکن است duplicate بسازد.

Publisher confirmation از broker به publisher می‌گوید publish طبق semantics انتخاب‌شده پذیرفته شده؛ consumer ACK از consumer به broker می‌گوید پردازش کامل شده است. این دو مرز مستقل‌اند. MassTransit پس از بازگشت موفق Consume، ACK را مدیریت می‌کند؛ شکست handler به retry/error path framework می‌رود. تنظیم مشخصی برای RabbitMQ broker-level Dead Letter Exchange در این registration دیده نمی‌شود؛ MassTransit error queue با DLX یکی نیست و مسیر خطای دقیق باید از topology اجراشده/آزمون بررسی شود. Retry محلی، redelivery broker و retry Outbox لایه‌های متفاوت‌اند و ترکیب آن‌ها سقف تلاش را تکثیر می‌کند.

## Inbox و exactly-once business effect

Booking deduplication را با کلید مرکب `(consumer, message_id)` انجام می‌دهد. نام منطقی این مصرف‌کننده در کد `Booking.InitializeScreeningInventory` است. Migration همین composite primary key را دارد؛ بنابراین یک MessageId می‌تواند نزد مصرف‌کنندهٔ منطقی دیگری جداگانه پردازش شود. fingerprint با SHA-256 از مجموعهٔ ثابت فیلدهای شناخته‌شدهٔ V1 ساخته می‌شود و همراه event type و version ثبت می‌شود. این مجموعه باید در V1 ثابت بماند تا افزودن فیلد اختیاری، replay معتبر را به Conflict تبدیل نکند. تکرار همان هویت با fingerprint یا قرارداد متفاوت، `Booking.Inbox.IdentityConflict` می‌دهد.

لاگ EF در آزمون RabbitMQ همین claim و ثبت زمان تکمیل را با پارامترهای پوشانده‌شده نشان داد.

```sql
INSERT INTO booking.inbox_messages
    (consumer, message_id, event_type, contract_version, payload_fingerprint, received_at_utc, processed_at_utc)
VALUES (@p0, @p1, @p2, @p3, @p4, clock_timestamp(), NULL)
ON CONFLICT (consumer, message_id) DO NOTHING;

UPDATE booking.inbox_messages SET processed_at_utc = clock_timestamp()
WHERE consumer = @p0 AND message_id = @p1 AND processed_at_utc IS NULL;
```

این insert، ایجاد marker Inventory، درج seatها و تکمیل `processed_at_utc` در یک Booking transaction هستند. اگر marker از قبل وجود داشته باشد، hash snapshot و تعداد seatها بررسی می‌شود و Inventory بازسازی/پاک نمی‌شود. شکست پیش از commit هر دو Inbox و business effect را rollback می‌کند. اگر commit موفق شود اما ACK گم شود، redelivery fingerprint برابر را duplicate می‌یابد و اثر را تکرار نمی‌کند. اعتبارسنجی پیام در Application انجام می‌شود؛ snapshot reference در این طراحی لازم نیست.

**At-most-once** احتمال duplicate را با ریسک از دست رفتن پیام می‌پذیرد. **At-least-once** با retry احتمال از‌دست‌رفتن را کم می‌کند، ولی duplicate طبیعی است. «Exactly-once delivery» در شبکه ادعای قابل‌اتکایی نیست. این طراحی exactly-once business effect را فقط در محدودهٔ PostgreSQL محلی، composite key و همان transaction هدف می‌گیرد؛ ایمیل، پرداخت یا side effect خارجی را پوشش نمی‌دهد.

## Retry، poison، retention، ordering و metadata

Publisher retry یعنی Outbox پس از timeout/failure دوباره publish کند؛ broker redelivery یعنی پیامی که ACK نشده دوباره تحویل شود؛ MassTransit retry یعنی اجرای مجدد consumer با policy ثبت‌شده. Poison message با همان payload بارها شکست می‌خورد؛ retry آن باید محدود و در مسیر خطا قابل بررسی باشد، نه اینکه پیام‌های دیگر را سد کند. Permanent contract/payload failures به `PermanentScreeningMessageException` تبدیل می‌شوند و retry محلی را نادیده می‌گیرند. خطاهای زیرساختی باید از نتیجهٔ دائمی کسب‌وکار جدا بمانند. خطای MassTransit/error queue و DLX تنظیمات جداگانه‌اند.

Inbox retention در schema سیاست حذف خودکار ندارد. حذف زودهنگام marker امکان اثر دوباره از پیام دیررس یا replay را ایجاد می‌کند. عمر نگهداری باید از پنجرهٔ broker retention، replay دستی و recovery طولانی‌تر باشد؛ در این نسخه cleanup عملیاتی Inbox تعریف نشده است. Outbox پیام‌های published/failed را نیز خودکار پاک نمی‌کند؛ این نیاز به سیاست retention/archival دارد.

Outbox و Inbox سازگاری eventual ایجاد می‌کنند: Scheduling پس از commit مستقل از دسترس‌بودن Booking ثبت می‌شود و Booking پس از انتشار/مصرف eventual به snapshot می‌رسد؛ این فاصله باید با backlog و سن قدیمی‌ترین پیام پایش شود. ترتیب سراسری تضمین نیست: چند publisher، چند consumer، retry و redelivery ترتیب مشاهده را تغییر می‌دهند. Outbox query ترتیب تقریبی claim را با زمان تلاش و MessageId مرتب می‌کند، اما این ترتیب commit-to-consume نیست. برای نیاز واقعی ترتیب باید version/sequence در سطح aggregate و قاعدهٔ پذیرش stale event طراحی شود؛ در این مرحله sequencer یا partitioning پیاده نشده است. `CorrelationId` جریان کاری را گروه‌بندی می‌کند و `CausationId` پیام/فرمان مستقیم ایجادکننده را نشان می‌دهد؛ هیچ‌کدام جای business key را نمی‌گیرند.

تکامل قرارداد: افزودن فیلد اختیاری معمولاً سازگارتر از تغییر معنای فیلد یا حذف آن است. نوع منطقی و نسخهٔ صریح نگه داشته شوند؛ consumer نسخهٔ ناشناخته را permanent failure می‌داند. انتشار نسخهٔ جدید باید با هم‌زیستی producer/consumer قدیمی برنامه‌ریزی شود. Polling Outbox در این پروژه ساده و قابل‌فهم است اما بار query و latency polling دارد؛ CDC از WAL می‌تواند latency/بار polling را کم کند، ولی connector، offset، نگهداری log و عملیات بیشتری می‌خواهد. Custom Outbox/Inbox اینجا برای یادگیری transaction، fencing و dedup انتخاب شده است. MassTransit built-in middleware مناسب‌تر است وقتی نیازها با رفتار پشتیبانی‌شده‌اش منطبق‌اند و سرعت توسعه/نگهداری از کنترل persistence سفارشی مهم‌تر است؛ برای یک جریان نباید هم‌زمان custom و built-in outbox را فعال کرد.

## مشاهده‌پذیری و حدود ادعا

Publisher اندازه‌گیرهای `outbox.publish.confirmed` و `outbox.publish.failed` دارد. consumer نیز `inbox.duplicates` و `inbox.processing.duration` را ثبت می‌کند. Query پایش pending، سن پیام، backlog و leaseهای منقضی و روش مشاهدهٔ error queue depth در گزارش فاز آمده است. [گزارش فاز ۳](../phases/PHASE-03-MESSAGING.md)

## نتیجهٔ مشاهده‌شدهٔ خرابی و بازیابی

| آزمایش | مشاهده |
| --- | --- |
| قطع دسترسی شبکه به RabbitMQ | درخواست ساخت نمایش `201 Created` داد. Outbox یک تلاش ناموفق ثبت کرد. پس از باز شدن مسیر TCP، همان MessageId به Inbox رسید و صندلی ایجاد شد. |
| شکست ثبت Published پس از ارسال | trigger در PostgreSQL ثبت Published را رد کرد. یک sequence مستقل وقوع trigger را نشان داد. host دوم پس از منقضی‌کردن lease، همان MessageId را فرستاد و مسیر Inbox نتیجهٔ `Duplicate` داد. نسخهٔ ردیف inventory ثابت ماند. |
| قطع اتصال بعد از commit مصرف‌کننده | پس از commit و در حالی که handler هنوز منتظر بود، relay اتصال TCP را بست. host دوم همان MessageId را با `Redelivered=true` دریافت کرد. نتیجهٔ Inbox برابر `Duplicate` بود و نسخهٔ ردیف inventory ثابت ماند. |
| لغو حین درج موجودی | درج صندلی پس از claim Inbox در PostgreSQL روی advisory lock متوقف شد. cancellation آن تلاش را rollback کرد. پس از باز شدن lock، MassTransit همان delivery را retry کرد و فقط یک اثر ثبت شد. |
| چند ناشر | دو host با ownerهای جداگانه هشت پیام را claim کردند. هر هشت پیام با یک تلاش ثبت‌شده به Published رسیدند و در Booking اثر گذاشتند. |
| ارسال بدون مسیر | ارسال mandatory به exchange بدون binding نتیجهٔ `broker-rejected` داد. row در Outbox برای retry باقی ماند و Inbox درج نشد. |
| تغییر ترتیب | پیام دوم پیش از پیام اول پردازش شد، چون NextAttempt پیام اول در آینده بود. هر دو پس از رسیدن نوبتشان به Inbox رسیدند. |
| راه‌اندازی دوبارهٔ broker | یک پیام persistent با همان payload و MessageId از صف durable روی volume حفظ‌شده پس از restart RabbitMQ 4.3.6 خوانده شد. |

## پرسش‌های مصاحبهٔ دشوار

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ [Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md) دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

## نمودار توالی و نقاط شکست

```mermaid
sequenceDiagram
  participant API as Scheduling API
  participant SDB as Scheduling PostgreSQL
  participant P as OutboxPublisher
  participant MQ as RabbitMQ
  participant C as Booking consumer
  participant BDB as Booking PostgreSQL
  API->>SDB: Screening + seats + Outbox / COMMIT
  P->>SDB: claim + lease + fencing / COMMIT
  P->>MQ: persistent envelope, stable MessageId
  MQ-->>P: publisher confirmation
  P->>SDB: mark published (owner + fencing + lease)
  MQ->>C: delivery
  C->>BDB: Inbox + inventory + processed / COMMIT
  C-->>MQ: ACK
```

اگر تأیید publisher پیش از ثبت Published گم شود، publish مجدد ممکن است؛ Inbox اثر Booking را dedupe می‌کند. اگر consumer پیش از commit شکست بخورد، Inbox و Inventory rollback و broker retry می‌کند. اگر commit انجام شده و ACK گم شود، پیام دوباره تحویل می‌شود اما fingerprint ثبت‌شده از اثر تکراری جلوگیری می‌کند. این نمودار مدل شکست است؛ نتایج اجرای واقعی باید از گزارش Phase 3 و test log بررسی شوند.
