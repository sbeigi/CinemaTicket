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

### ۱. چرا پس از commit Screening مستقیماً publish نمی‌کنیم؟
چون DB و broker تراکنش مشترک ندارند. crash میان commit و publish رخداد را گم می‌کند. Outbox پیام را در همان تراکنش محلی پایدار می‌کند و worker بعداً آن را می‌فرستد.

جهت معکوس هم پنجرهٔ خرابی دارد. اگر RabbitMQ پیام را بپذیرد و transaction ایجاد Screening بعداً rollback شود، Booking موجودی برای نمایشی می‌سازد که ثبت نشده است. آزمون Scheduling با شکست جداگانهٔ insert کسب‌وکار و insert Outbox این پنجره را در مرز PostgreSQL بررسی می‌کند.

### ۲. آیا Outbox exactly-once publish می‌دهد؟
خیر. publish موفق و گم‌شدن confirmation یا شکست update وضعیت می‌تواند باعث ارسال مجدد شود. تضمین عملی at-least-once است و MessageId ثابت می‌ماند.

### ۳. چه چیزی در Scheduling اتمیک است؟
Screening، seat snapshot و Outbox row در همان DbContext/SaveChanges transaction. ارسال RabbitMQ بعداً و بیرون آن تراکنش رخ می‌دهد.

### ۴. چرا payload snapshot کامل است؟
Booking می‌تواند بدون read زمان‌مند از Scheduling موجودی را مقداردهی کند. بهایش payload حجیم‌تر و قرارداد snapshot است؛ تغییر layout بعدی رویداد قبلی را تغییر نمی‌دهد.

### ۵. چرا Inbox key فقط MessageId نیست؟
Migration کلید `(consumer, message_id)` دارد. یک پیام می‌تواند برای دو مصرف‌کنندهٔ منطقی دو اثر مستقل داشته باشد؛ کلید سراسری این سناریو را اشتباه duplicate می‌کرد.

### ۶. هم‌زمانی duplicate delivery چطور حل می‌شود؟
دو پردازش روی composite PK رقابت می‌کنند؛ یکی insert می‌کند و دیگری `ON CONFLICT DO NOTHING` می‌گیرد. اثر کسب‌وکار و marker در transaction همان Booking است.

اگر transaction اول هنوز باز باشد، تلاش دوم منتظر نتیجهٔ کلید یکتا می‌ماند. پس از commit، statement بعدی در Read Committed رکورد رقیب را می‌بیند و fingerprint را مقایسه می‌کند. پس از rollback، contender می‌تواند claim را به‌دست آورد. آزمون PostgreSQL هر دو انتظار را با advisory lock و `pg_stat_activity` مشاهده کرد.

### ۷. اگر commit انجام شود ولی ACK گم شود چه؟
Broker ممکن است redeliver کند. marker کامل‌شده با همان fingerprint duplicate را تشخیص می‌دهد و consumer بدون تکرار اثر، پردازش موفق را برمی‌گرداند.

در آزمایش واقعی، trigger یا exception برای قطع شبکه استفاده نشد. consumer بعد از commit متوقف ماند، relay اتصال TCP را بست و host بعدی پرچم `Redelivered` را در delivery دید. همان شناسه در Inbox بررسی شد و `xmin` ردیف inventory ثابت ماند.

### ۸. اگر insert Inbox انجام شود و ایجاد inventory شکست بخورد؟
چون marker، inventory و seatها یک transaction هستند، rollback همه را برمی‌گرداند. پیام دوباره قابل‌پردازش است.

در آزمایش trigger، تلاش دوم تا بررسی نبود Inbox و صندلی از connection جداگانه منتظر ماند. پس از برداشتن قفل، retry تنها marker کامل و صندلی متناظر را ثبت کرد. مشاهدهٔ صفر رکورد پیش از retry، شواهد rollback را از نتیجهٔ موفق نهایی جدا می‌کند.

### ۹. اگر همان MessageId با payload متفاوت برسد؟
Fingerprint و event/version ذخیره‌شده مقایسه می‌شوند؛ اختلاف `IdentityConflict` است، نه duplicate موفق. این وضعیت باید به مسیر خطا و بررسی انسانی برسد.

در تست، یک MessageId با صندلی Standard پذیرفته شد و همان شناسه با Category برابر VIP برگشت. Booking نتیجهٔ Conflict داد، پیام دوم به error queue رسید و مقدار Standard باقی ماند. فیلدهای جدید و اختیاری تنها در صورتی با replay قدیمی سازگارند که projection نسخهٔ V1 ثابت بماند.

### ۱۰. `SKIP LOCKED` چه تضمینی می‌دهد؟
worker دیگر منتظر row قفل‌شده نمی‌ماند و می‌تواند ردیف‌های دیگر claim کند. تضمین fairness، ترتیب کلی یا عدم duplicate بعد از lease expiry نمی‌دهد.

قید `LIMIT` مشخص می‌کند هر موج چه تعداد کار بردارد. indexهای partial شاخه‌های pending و processing را پوشش می‌دهند. اتصال دوم در آزمون با batch محدود ردیف‌های متفاوت را claim کرد و آزمون جداگانه دو host را تا ارسال واقعی به RabbitMQ پیش برد.

### ۱۱. چرا claim را قبل از publish commit می‌کنیم؟
تا lock دیتابیس در انتظار شبکه باز نماند. مالکیت durable با lease ثبت می‌شود؛ پس از crash، پس از expiry worker دیگری takeover می‌کند.

### ۱۲. fencing token چه می‌کند؟
در هر claim افزایش می‌یابد. updateهای completion/failure/renewal owner و token را شرط می‌کنند؛ worker قدیمی پس از takeover نمی‌تواند رکورد جدید را overwrite کند.

برای مثال، پس از انتقال fence از ۷ به ۸، ناشر دارای ۷ حتی با MessageId صحیح نمی‌تواند Published یا retry بنویسد. SQL ردیف را با `FOR UPDATE` می‌گیرد و پس از گرفتن lock نیز زمان اعتبار lease را می‌سنجد. در نتیجه انتظار برای lock مجوز منقضی‌شده را معتبر نمی‌کند.

### ۱۳. آیا lease جلوی publish دیرهنگام worker قدیمی را می‌گیرد؟
نه به‌تنهایی. ممکن است worker متوقف‌شده بعداً ادامه دهد و publish کند. fencing مانع تغییر DB است، اما broker side effect بیرونی را undo نمی‌کند؛ dedupe مصرف‌کننده همچنان لازم است.

### ۱۴. آیا publisher lease را تمدید می‌کند؟
متد `RenewAsync` وجود دارد اما مسیر عادی publisher از آن استفاده نمی‌کند. registration publish timeout محدود و lease بزرگ‌تر را enforce می‌کند؛ برای publish طولانی باید renewal طراحی/آزموده شود.

### ۱۵. confirmation با ACK چه تفاوتی دارد؟
confirmation پاسخ broker به publisher در مورد پذیرش پیام است؛ ACK پاسخ consumer به broker پس از پردازش است. موفقیت اول ثابت نمی‌کند business effect انجام شده است.

### ۱۶. Mandatory publish چرا تنظیم شده است؟
`Mandatory=true` کمک می‌کند پیام unroutable برگشت بخورد و صرف confirmation انتشار به exchange با route نادرست اشتباه نشود. رفتار دقیق به broker/topology و transport نسخه‌بندی‌شده وابسته است.

RabbitMQ می‌تواند پیام بدون مسیر را confirm کند. در publish mandatory، برگشت پیام زودتر به client اعلام می‌شود و MassTransit آن را به خطای publish تبدیل می‌کند. آزمون exchange بدون binding، وضعیت pending و کد `broker-rejected` را در Outbox مشاهده کرد.

### ۱۷. durable queue یعنی پیام قطعاً باقی می‌ماند؟
خیر. queue durable و message persistent برای restart مفیدند، اما جای replication، backup، publisher confirm و سیاست ذخیره‌سازی broker را نمی‌گیرند.

### ۱۸. Prefetch و concurrency چه اثری دارند؟
Prefetch تعداد پیام‌های تحویل‌شدهٔ بدون ACK را محدود می‌کند؛ concurrency تعداد handlerهای هم‌زمان را محدود می‌کند. هر دو باید با connection pool، DB و زمان پردازش تنظیم شوند؛ مقدار بزرگ الزاماً throughput را بهتر نمی‌کند.

در endpoint این پروژه، پیش‌فرض prefetch برابر ۸ و concurrency برابر ۴ است. وقتی هر چهار handler منتظر PostgreSQL باشند، بالا بردن prefetch فقط پیام بیشتری را در اختیار همان instance و خارج از دسترس consumerهای رقیب می‌گذارد. برای تنظیم، زمان پردازش، unacked depth و فشار pool را هم‌زمان ببینید.

### ۱۹. Retry با redelivery چه فرقی دارد؟
Retry اجرای دوباره در policy consumer یا Outbox است؛ redelivery پیام را دوباره از broker می‌گیرد. چند لایه بدون سقف روشن تعداد تلاش را ضرب می‌کنند.

### ۲۰. Poison message را چطور مدیریت می‌کنیم؟
قرارداد/دادهٔ نامعتبر را permanent می‌شناسیم و retry محدود می‌شود؛ خطای موقت DB/broker باید retry شود. پیام terminal باید در مسیر error قابل مشاهده و replay کنترل‌شده داشته باشد.

### ۲۱. MassTransit error queue با RabbitMQ DLX یکی است؟
خیر. اولی رفتار/framework topology مربوط به پیام‌های شکست‌خوردهٔ مصرف است؛ DLX قابلیت broker برای route کردن پیام dead-letter است. این registration DLX را صریح پیکربندی نمی‌کند.

### ۲۲. چرا ترتیب پیام‌ها تضمین نشده؟
چند publisher، چند consumer، redelivery و retry ترتیب را جابه‌جا می‌کنند. `ORDER BY` در claim فقط انتخاب کار را مرتب می‌کند، نه زمان اثر نهایی را.

### ۲۳. CorrelationId و CausationId کدام مسئله را حل می‌کنند؟
CorrelationId پیام‌های یک جریان را به هم مرتبط می‌کند؛ CausationId علت مستقیم را مشخص می‌کند. برای tracing مفیدند، اما شناسهٔ business یا dedupe نیستند.

### ۲۴. schema evolution را چطور انجام می‌دهید؟
تغییر additive و اختیاری را ترجیح می‌دهیم، معنای فیلد را عوض نمی‌کنیم، نوع منطقی و نسخه را ثابت/صریح نگه می‌داریم و consumer ناشناخته را بی‌صدا قبول نمی‌کنیم. rollout باید با نسخه‌های producer/consumer سازگار باشد.

برای مثال، افزودن یک برچسب اختیاری به snapshot می‌تواند با خوانندهٔ V1 سازگار بماند. تغییر واحد یا معنای `position` مستلزم نسخهٔ جدید و rollout هماهنگ است. مسیر decode باید ابتدا متادیتای envelope و سپس انعکاس فیلدهای رزروشده در payload را کنترل کند.

### ۲۵. چرا از CDC استفاده نشده؟
Polling شفاف‌تر و کم‌هزینه‌تر عملیاتی برای این آزمایشگاه است. CDC می‌تواند poll load/latency را کاهش دهد اما connector، offset و مدیریت log به سامانه می‌افزاید.

### ۲۶. چه زمانی Outbox داخلی MassTransit را انتخاب می‌کنید؟
وقتی semantics پشتیبانی‌شدهٔ آن نیاز را پوشش دهد و کاهش کد سفارشی مهم‌تر از کنترل دقیق schema/claim باشد. این پروژه عمداً custom پیاده‌سازی می‌کند تا مرز تراکنش و fencing قابل مطالعه باشد؛ دو outbox برای یک flow نباید فعال شوند.

### ۲۷. Inbox را چه زمانی پاک می‌کنید؟
پس از تعریف پنجرهٔ replay، تأخیر broker و recovery. حذف زودهنگام dedupe را از بین می‌برد؛ در پیاده‌سازی فعلی retention خودکار تعریف نشده است.

### ۲۸. Exactly-once business effect چه محدودیتی دارد؟
فقط در مرز transaction مشترک PostgreSQL و اثرهای همان دیتابیس. تماس پرداخت، ایمیل یا سرویس بیرونی در این اتمیک‌بودن نیست و به idempotency مستقل، outbox دیگر یا الگوی saga نیاز دارد.

### ۲۹. retry چه اثری بر ترتیب دارد؟
پیام بعدی ممکن است پیش از پیام retryشده اعمال شود. اگر ترتیب business مهم است، باید sequence/version در aggregate و stale-event policy تعریف کرد؛ این فاز sequencer ندارد.

نسخهٔ snapshot یا شمارهٔ ترتیبی محلی به handler اجازه می‌دهد پیام قدیمی را رد یا تا رسیدن predecessor حفظ کند. partitioning بر اساس screening می‌تواند تزاحم را کاهش دهد، ولی ترتیب retry را به‌تنهایی حل نمی‌کند. برای فرایندی چندمرحله‌ای، durable process state حداقل نسخهٔ دیده‌شده و حالت فعلی را ثبت می‌کند. اثرهای مستقل یا commutative را می‌توان بدون sequencer اجرا کرد.

### ۳۰. چه failure evidenceای باید ادعا شود؟
تنها failure boundaryای که آزمون واقعی با PostgreSQL/RabbitMQ و نتیجهٔ ثبت‌شده پوشش داده است. exception مصنوعی معادل network partition، process crash یا گم‌شدن ACK نیست؛ ادعا باید نام آزمون و مرز تزریق را ذکر کند.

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
