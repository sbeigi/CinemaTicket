<div dir="rtl" lang="fa">

# پیام‌رسانی قابل‌اعتماد در <span dir="ltr">CinemaTicket: Outbox</span>، <span dir="ltr">Inbox</span> و <span dir="ltr">RabbitMQ</span>

این راهنما پیاده‌سازی واقعی <span dir="ltr">Phase 3</span> را توضیح می‌دهد. نمونهٔ اصلی، ثبت <span dir="ltr">Screening</span> در <span dir="ltr">Scheduling</span>، انتشار <span dir="ltr">`ScreeningCreatedV1`</span> و ساخت <span dir="ltr">Inventory</span> در <span dir="ltr">Booking</span> است. سامانه از تحویل <span dir="ltr">exactly-once</span> در شبکه ادعا نمی‌کند؛ هدف، انتشار <span dir="ltr">at-least-once</span> و جلوگیری از تکرار اثر محلی به‌کمک <span dir="ltr">PostgreSQL transaction</span> و <span dir="ltr">Inbox</span> است. تنظیمات و رفتارهایی که صرفاً طراحی آموزشی‌اند با رفتار موجود اشتباه گرفته نشده‌اند.

## مسیر مطالعه

۱. <span dir="ltr">`Scheduling.Contracts/ScreeningCreatedV1.cs`</span> و <span dir="ltr">`ScreeningSnapshot.cs`</span> برای <span dir="ltr">wire contract</span> و <span dir="ltr">snapshot</span>؛ ۲. <span dir="ltr">`Scheduling.Application/Screenings.cs`</span> و کلاس <span dir="ltr">`ScreeningStore`</span> در <span dir="ltr">`Scheduling.Infrastructure/Registration.cs`</span> برای مسیر ایجاد؛ ۳. <span dir="ltr">migration</span>های <span dir="ltr">Scheduling</span> و <span dir="ltr">Booking</span> برای <span dir="ltr">schema</span>؛ ۴. <span dir="ltr">`CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs`</span> برای <span dir="ltr">claim</span>، <span dir="ltr">lease</span> و <span dir="ltr">fencing</span>؛ ۵. <span dir="ltr">`OutboxPublisher.cs`</span> و <span dir="ltr">`RabbitMqOutboxTransport.cs`</span> برای <span dir="ltr">publish</span>؛ ۶. <span dir="ltr">`Booking.Application/ScreeningCreatedWorkflow.cs`</span>، <span dir="ltr">`Booking.Infrastructure/BookingStore.cs`</span> و <span dir="ltr">`ScreeningCreatedConsumer.cs`</span> برای اعتبارسنجی و <span dir="ltr">Inbox</span>؛ ۷. <span dir="ltr">`CinemaTicket.Api/MessagingRegistration.cs`</span> برای <span dir="ltr">topology</span> و <span dir="ltr">policy</span>ها؛ ۸. آزمون‌های <span dir="ltr">`OutboxPostgresTests`</span>، <span dir="ltr">`OutboxDeliveryRecoveryTests`</span>، <span dir="ltr">`BookingOutboxPostgresTests`</span>، <span dir="ltr">`BookingInboxPostgresTests`</span> و <span dir="ltr">`BookingInboxBrokerFailureTests`</span>.

## مرزها و جریان پیام

<div dir="ltr" align="left">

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

</div>

**<span dir="ltr">Domain Event</span>** بیانگر اتفاق در مدل داخلی یک ماژول است و زبان یا <span dir="ltr">lifetime</span> مدل همان ماژول را دارد. **<span dir="ltr">Integration Event</span>** قرارداد پایدار و نسخه‌دار بین ماژول‌هاست. <span dir="ltr">Domain</span> به <span dir="ltr">RabbitMQ</span> وابسته نیست. در این برش، <span dir="ltr">`ScreeningCreatedV1`</span> قرارداد <span dir="ltr">immutable</span> است؛ فهرست صندلی‌ها کپی و به <span dir="ltr">collection</span> فقط‌خواندنی تبدیل می‌شود. <span dir="ltr">`EventType`</span> برابر <span dir="ltr">`Scheduling.ScreeningCreated`</span> و نسخه <span dir="ltr">`1`</span> است؛ نام <span dir="ltr">CLR</span> یا <span dir="ltr">assembly</span> به‌عنوان شناسهٔ دائمی <span dir="ltr">wire</span> استفاده نشده است. <span dir="ltr">`MessageId`</span>, <span dir="ltr">`OccurredAtUtc`</span>, <span dir="ltr">`CorrelationId`</span>, <span dir="ltr">`CausationId`</span>, <span dir="ltr">`SourceModule`</span>, <span dir="ltr">`ScreeningId`</span>, <span dir="ltr">`LayoutVersion`</span> و <span dir="ltr">snapshot</span> صندلی‌ها حمل می‌شوند.

<span dir="ltr">Snapshot</span> کامل انتخاب شده است: <span dir="ltr">Booking</span> برای ساخت <span dir="ltr">Inventory</span> به <span dir="ltr">read</span> آنلاین از <span dir="ltr">Scheduling</span> نیاز ندارد و <span dir="ltr">payload</span> با رویداد هم‌زمان و تغییرناپذیر است. هزینه‌ها، <span dir="ltr">payload</span> بزرگ‌تر و وابستگی مصرف‌کننده به <span dir="ltr">schema snapshot</span> هستند. تغییر ناسازگار باید نسخهٔ قرارداد تازه‌ای داشته باشد. مسیر دستی فعلی نیز وجود دارد: <span dir="ltr">`POST /api/v1/booking/screenings/{screeningId}/inventory`</span>. مسیر <span dir="ltr">event</span> و <span dir="ltr">endpoint</span> هر دو از قاعدهٔ عدم بازنویسی <span dir="ltr">Inventory</span> موجود پیروی می‌کنند؛ <span dir="ltr">snapshot</span> متفاوت برای <span dir="ltr">Screening</span> موجود <span dir="ltr">conflict</span> است.

## <span dir="ltr">Dual Write</span> و <span dir="ltr">Outbox</span>

اگر برنامه <span dir="ltr">Screening</span> را در <span dir="ltr">PostgreSQL commit</span> کند و سپس جداگانه به <span dir="ltr">RabbitMQ publish</span> کند، <span dir="ltr">crash</span> بین دو کار موجب جاافتادن پیام می‌شود. اگر ابتدا <span dir="ltr">publish</span> کند و <span dir="ltr">DB rollback</span> شود، پیام به واقعیتی اشاره می‌کند که <span dir="ltr">commit</span> نشده است. این <span dir="ltr">Dual Write</span> است. <span dir="ltr">Scheduling</span> رکورد <span dir="ltr">Screening</span>، صندلی‌های <span dir="ltr">snapshot</span> و <span dir="ltr">Outbox</span> را با <span dir="ltr">`SaveChangesAsync`</span> در همان <span dir="ltr">`SchedulingDbContext`</span> می‌نویسد؛ <span dir="ltr">Booking</span> نیز تغییرات رزرو/انقضا و رویدادهای خودش را در تراکنش <span dir="ltr">Booking</span> می‌نویسد. <span dir="ltr">Publish</span> داخل تراکنش کسب‌وکار انجام نمی‌شود.

در <span dir="ltr">migration</span> واقعی هر ماژول جدول <span dir="ltr">`outbox_messages`</span> در <span dir="ltr">schema</span> خودش دارد؛ <span dir="ltr">Scheduling</span> در <span dir="ltr">`scheduling`</span> و <span dir="ltr">Booking</span> در <span dir="ltr">`booking`</span>. ستون‌ها شامل <span dir="ltr">`message_id uuid`</span> (کلید اصلی)، <span dir="ltr">`event_type`</span>, <span dir="ltr">`contract_version`</span>, <span dir="ltr">`payload jsonb`</span>, <span dir="ltr">`occurred_at_utc`</span>, شناسه‌های <span dir="ltr">correlation/causation</span>، <span dir="ltr">`state`</span>, <span dir="ltr">`attempt_count`</span>, <span dir="ltr">`next_attempt_at_utc`</span>, <span dir="ltr">`published_at_utc`</span>, <span dir="ltr">`last_failure`</span>, <span dir="ltr">`lease_owner`</span>, <span dir="ltr">`lease_expires_at_utc`</span> و <span dir="ltr">`fencing_token`</span> هستند. قیود <span dir="ltr">lifecycle</span> حالت‌های <span dir="ltr">pending/processing/published/failed</span> را با <span dir="ltr">lease</span> و <span dir="ltr">published timestamp</span> سازگار نگه می‌دارند. <span dir="ltr">partial index</span>های <span dir="ltr">`ix_outbox_pending`</span> و <span dir="ltr">`ix_outbox_processing`</span> مسیر <span dir="ltr">claim</span> را پشتیبانی می‌کنند. <span dir="ltr">JSONB</span> قالب‌بندی بایت‌به‌بایت متن اصلی را حفظ نمی‌کند.

این بخش از <span dir="ltr">`ScreeningStore`</span> در <span dir="ltr">`Scheduling.Infrastructure/Registration.cs`</span> مرز ذخیره‌سازی را نشان می‌دهد. نگاشت صندلی‌ها و پاک‌سازی <span dir="ltr">change tracker</span> در نمونه کوتاه شده‌اند.

<div dir="ltr" align="left">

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

</div>

<span dir="ltr">Booking reservation success</span> بوسیلهٔ <span dir="ltr">idempotency replay</span>، <span dir="ltr">reservation</span> یا <span dir="ltr">outbox event</span> جدید نمی‌سازد؛ انقضای رزرو و رویداد <span dir="ltr">`ReservationExpiredV1`</span> نیز در همان تراکنش ثبت می‌شوند. پیام‌های <span dir="ltr">Booking</span> در این فاز تولید می‌شوند اما مصرف‌کنندهٔ آن‌ها در این برش پیاده‌سازی نشده است.

## <span dir="ltr">Claim</span> واقعی <span dir="ltr">Outbox</span>، <span dir="ltr">lease</span> و <span dir="ltr">fencing</span>

<span dir="ltr">`PostgresOutbox.ClaimAsync`</span> از زمان <span dir="ltr">PostgreSQL</span> استفاده می‌کند. پیش از <span dir="ltr">claim</span>، <span dir="ltr">lease</span>های منقضی با تلاش تمام‌شده به <span dir="ltr">failed</span> منتقل می‌شوند. سپس <span dir="ltr">query</span> زیر بخشی از <span dir="ltr">SQL</span> واقعی <span dir="ltr">claim</span> است (شناسهٔ <span dir="ltr">schema/table</span> در کد از <span dir="ltr">schema</span> تنظیم‌شده ساخته و <span dir="ltr">quote</span> می‌شود):

<div dir="ltr" align="left">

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

</div>

<span dir="ltr">Claim transaction</span> پیش از <span dir="ltr">network publish commit</span> می‌شود. <span dir="ltr">`SKIP LOCKED`</span> اجازه می‌دهد چند <span dir="ltr">publisher</span> ردیف‌های متفاوت را بدون انتظار برای <span dir="ltr">lock</span> یکدیگر بگیرند؛ ترتیب کلی یا <span dir="ltr">fairness</span> تضمین نمی‌شود. <span dir="ltr">update</span>های نهایی با `message_id + lease_owner + fencing_token + state + lease معتبر` شرط می‌شوند؛ <span dir="ltr">worker</span> قدیمی پس از <span dir="ltr">takeover</span> نمی‌تواند وضعیت مالک جدید را بنویسد. <span dir="ltr">lease</span> پیش‌فرض ۳۰ ثانیه و <span dir="ltr">publish timeout</span> پیش‌فرض ۵ ثانیه است؛ <span dir="ltr">registration</span> الزام می‌کند <span dir="ltr">lease</span> دست‌کم ۴ ثانیه از <span dir="ltr">timeout</span> بیشتر باشد. <span dir="ltr">`RenewAsync`</span> موجود است، اما <span dir="ltr">publisher</span> در مسیر عادی آن را فراخوانی نمی‌کند، زیرا <span dir="ltr">timeout</span> محدود است.

<span dir="ltr">`MaximumAttempts`</span> برابر ۱۰ است. خطاهای موقت با <span dir="ltr">exponential backoff</span> دارای <span dir="ltr">jitter</span> زمان <span dir="ltr">retry</span> می‌گیرند. قرارداد نامعتبر <span dir="ltr">terminal</span> است؛ پس از تلاش نهایی<span dir="ltr">/lease</span> تمام‌شدهٔ نهایی، پیام <span dir="ltr">failed</span> می‌شود. <span dir="ltr">`RequeueAsync(messageId, fencingToken)`</span> مسیر دستی و محدود برای بازگردانی <span dir="ltr">failed</span> به <span dir="ltr">pending</span> است. خطاهای ثبت‌شده کدهای ثابت و کوتاه‌اند، نه متن <span dir="ltr">exception</span> یا دادهٔ <span dir="ltr">payload</span>. <span dir="ltr">shutdown</span> در زمان <span dir="ltr">publish claim</span> را آزاد نمی‌کند؛ <span dir="ltr">lease</span> منقضی می‌شود و پیام قابل‌بازیابی است.

## <span dir="ltr">RabbitMQ</span>، <span dir="ltr">MassTransit</span> و تأییدها

<span dir="ltr">Host</span> تنها <span dir="ltr">composition root</span> است. وقتی <span dir="ltr">`Messaging:Enabled`</span> فعال باشد، <span dir="ltr">`MessagingRegistration`</span> <span dir="ltr">URI</span> دارای <span dir="ltr">credential</span> را می‌خواند، <span dir="ltr">publisher confirmation</span> را روشن می‌کند و <span dir="ltr">MassTransit/RabbitMQ</span> را ثبت می‌کند. <span dir="ltr">endpoint</span> پیش‌فرض <span dir="ltr">`cinematicket-booking-screening-created-v1`</span> و <span dir="ltr">exchange</span> پیش‌فرض <span dir="ltr">`${EndpointName}-events`</span> است؛ هر دو از حروف کوچک، عدد و خط تیره <span dir="ltr">validate</span> می‌شوند. <span dir="ltr">endpoint durable</span> و <span dir="ltr">non-auto-delete</span> است و <span dir="ltr">exchange</span> به آن <span dir="ltr">bind</span> می‌شود. <span dir="ltr">endpoint</span> برای این <span dir="ltr">consumer prefetch</span> را <span dir="ltr">`2 * ConsumerConcurrency`</span> می‌گذارد؛ <span dir="ltr">concurrency</span> پیش‌فرض ۴ است. <span dir="ltr">retry</span> در <span dir="ltr">consumer</span> فقط دو <span dir="ltr">interval</span> دارد: ۲۵۰<span dir="ltr">ms</span> و ۱<span dir="ltr">s</span>؛ <span dir="ltr">`PermanentScreeningMessageException`</span> <span dir="ltr">retry</span> نمی‌شود. این مقادیر تضمین <span dir="ltr">throughput</span> نیستند.

<span dir="ltr">Exchange</span> پیام را طبق <span dir="ltr">binding/routing</span> به <span dir="ltr">queue</span>ها می‌رساند؛ <span dir="ltr">queue</span> محل انتظار مصرف‌کننده است. <span dir="ltr">Durable</span> بودن <span dir="ltr">queue</span> و <span dir="ltr">persistent</span> بودن پیام در کد تنظیم شده‌اند. این‌ها به‌تنهایی <span dir="ltr">replication</span>، <span dir="ltr">backup</span> یا در دسترس‌بودن <span dir="ltr">broker</span> را تضمین نمی‌کنند. <span dir="ltr">`RabbitMqOutboxTransport`</span> <span dir="ltr">envelope</span> ثابت <span dir="ltr">MassTransit</span> را می‌فرستد، <span dir="ltr">`MessageId`</span> و <span dir="ltr">`CorrelationId`</span> را در <span dir="ltr">transport context</span> نیز می‌گذارد، <span dir="ltr">`CausationId`</span> را <span dir="ltr">header</span> می‌کند، <span dir="ltr">`Mandatory=true`</span> می‌گذارد تا <span dir="ltr">unroutable publish</span> به‌عنوان برگشت قابل‌تشخیص باشد. <span dir="ltr">`PublisherConfirmation=true`</span> است؛ <span dir="ltr">publisher</span> فقط بعد از بازگشت موفق <span dir="ltr">Send</span> و کنترل <span dir="ltr">timeout</span>، <span dir="ltr">Outbox</span> را <span dir="ltr">Published</span> می‌کند. اگر پیام به <span dir="ltr">broker</span> برسد ولی پاسخ تأیید گم شود، نتیجه نامعلوم است و <span dir="ltr">retry</span> ممکن است <span dir="ltr">duplicate</span> بسازد.

<span dir="ltr">Publisher confirmation</span> از <span dir="ltr">broker</span> به <span dir="ltr">publisher</span> می‌گوید <span dir="ltr">publish</span> طبق <span dir="ltr">semantics</span> انتخاب‌شده پذیرفته شده؛ <span dir="ltr">consumer ACK</span> از <span dir="ltr">consumer</span> به <span dir="ltr">broker</span> می‌گوید پردازش کامل شده است. این دو مرز مستقل‌اند. <span dir="ltr">MassTransit</span> پس از بازگشت موفق <span dir="ltr">Consume</span>، <span dir="ltr">ACK</span> را مدیریت می‌کند؛ شکست <span dir="ltr">handler</span> به <span dir="ltr">retry/error path framework</span> می‌رود. تنظیم مشخصی برای <span dir="ltr">RabbitMQ broker-level Dead Letter Exchange</span> در این <span dir="ltr">registration</span> دیده نمی‌شود؛ <span dir="ltr">MassTransit error queue</span> با <span dir="ltr">DLX</span> یکی نیست و مسیر خطای دقیق باید از <span dir="ltr">topology</span> اجراشده/آزمون بررسی شود. <span dir="ltr">Retry</span> محلی، <span dir="ltr">redelivery broker</span> و <span dir="ltr">retry Outbox</span> لایه‌های متفاوت‌اند و ترکیب آن‌ها سقف تلاش را تکثیر می‌کند.

## <span dir="ltr">Inbox</span> و <span dir="ltr">exactly-once business effect</span>

<span dir="ltr">Booking deduplication</span> را با کلید مرکب <span dir="ltr">`(consumer, message_id)`</span> انجام می‌دهد. نام منطقی این مصرف‌کننده در کد <span dir="ltr">`Booking.InitializeScreeningInventory`</span> است. <span dir="ltr">Migration</span> همین <span dir="ltr">composite primary key</span> را دارد؛ بنابراین یک <span dir="ltr">MessageId</span> می‌تواند نزد مصرف‌کنندهٔ منطقی دیگری جداگانه پردازش شود. <span dir="ltr">fingerprint</span> با <span dir="ltr">SHA-256</span> از مجموعهٔ ثابت فیلدهای شناخته‌شدهٔ <span dir="ltr">V1</span> ساخته می‌شود و همراه <span dir="ltr">event type</span> و <span dir="ltr">version</span> ثبت می‌شود. این مجموعه باید در <span dir="ltr">V1</span> ثابت بماند تا افزودن فیلد اختیاری، <span dir="ltr">replay</span> معتبر را به <span dir="ltr">Conflict</span> تبدیل نکند. تکرار همان هویت با <span dir="ltr">fingerprint</span> یا قرارداد متفاوت، <span dir="ltr">`Booking.Inbox.IdentityConflict`</span> می‌دهد.

لاگ <span dir="ltr">EF</span> در آزمون <span dir="ltr">RabbitMQ</span> همین <span dir="ltr">claim</span> و ثبت زمان تکمیل را با پارامترهای پوشانده‌شده نشان داد.

<div dir="ltr" align="left">

```sql
INSERT INTO booking.inbox_messages
    (consumer, message_id, event_type, contract_version, payload_fingerprint, received_at_utc, processed_at_utc)
VALUES (@p0, @p1, @p2, @p3, @p4, clock_timestamp(), NULL)
ON CONFLICT (consumer, message_id) DO NOTHING;

UPDATE booking.inbox_messages SET processed_at_utc = clock_timestamp()
WHERE consumer = @p0 AND message_id = @p1 AND processed_at_utc IS NULL;
```

</div>

این <span dir="ltr">insert</span>، ایجاد <span dir="ltr">marker Inventory</span>، درج <span dir="ltr">seat</span>ها و تکمیل <span dir="ltr">`processed_at_utc`</span> در یک <span dir="ltr">Booking transaction</span> هستند. اگر <span dir="ltr">marker</span> از قبل وجود داشته باشد، <span dir="ltr">hash snapshot</span> و تعداد <span dir="ltr">seat</span>ها بررسی می‌شود و <span dir="ltr">Inventory</span> بازسازی/پاک نمی‌شود. شکست پیش از <span dir="ltr">commit</span> هر دو <span dir="ltr">Inbox</span> و <span dir="ltr">business effect</span> را <span dir="ltr">rollback</span> می‌کند. اگر <span dir="ltr">commit</span> موفق شود اما <span dir="ltr">ACK</span> گم شود، <span dir="ltr">redelivery fingerprint</span> برابر را <span dir="ltr">duplicate</span> می‌یابد و اثر را تکرار نمی‌کند. اعتبارسنجی پیام در <span dir="ltr">Application</span> انجام می‌شود؛ <span dir="ltr">snapshot reference</span> در این طراحی لازم نیست.

**<span dir="ltr">At-most-once</span>** احتمال <span dir="ltr">duplicate</span> را با ریسک از دست رفتن پیام می‌پذیرد. **<span dir="ltr">At-least-once</span>** با <span dir="ltr">retry</span> احتمال از‌دست‌رفتن را کم می‌کند، ولی <span dir="ltr">duplicate</span> طبیعی است. «<span dir="ltr">Exactly-once delivery</span>» در شبکه ادعای قابل‌اتکایی نیست. این طراحی <span dir="ltr">exactly-once business effect</span> را فقط در محدودهٔ <span dir="ltr">PostgreSQL</span> محلی، <span dir="ltr">composite key</span> و همان <span dir="ltr">transaction</span> هدف می‌گیرد؛ ایمیل، پرداخت یا <span dir="ltr">side effect</span> خارجی را پوشش نمی‌دهد.

## <span dir="ltr">Retry</span>، <span dir="ltr">poison</span>، <span dir="ltr">retention</span>، <span dir="ltr">ordering</span> و <span dir="ltr">metadata</span>

<span dir="ltr">Publisher retry</span> یعنی <span dir="ltr">Outbox</span> پس از <span dir="ltr">timeout/failure</span> دوباره <span dir="ltr">publish</span> کند؛ <span dir="ltr">broker redelivery</span> یعنی پیامی که <span dir="ltr">ACK</span> نشده دوباره تحویل شود؛ <span dir="ltr">MassTransit retry</span> یعنی اجرای مجدد <span dir="ltr">consumer</span> با <span dir="ltr">policy</span> ثبت‌شده. <span dir="ltr">Poison message</span> با همان <span dir="ltr">payload</span> بارها شکست می‌خورد؛ <span dir="ltr">retry</span> آن باید محدود و در مسیر خطا قابل بررسی باشد، نه اینکه پیام‌های دیگر را سد کند. <span dir="ltr">Permanent contract/payload failures</span> به <span dir="ltr">`PermanentScreeningMessageException`</span> تبدیل می‌شوند و <span dir="ltr">retry</span> محلی را نادیده می‌گیرند. خطاهای زیرساختی باید از نتیجهٔ دائمی کسب‌وکار جدا بمانند. خطای <span dir="ltr">MassTransit/error queue</span> و <span dir="ltr">DLX</span> تنظیمات جداگانه‌اند.

<span dir="ltr">Inbox retention</span> در <span dir="ltr">schema</span> سیاست حذف خودکار ندارد. حذف زودهنگام <span dir="ltr">marker</span> امکان اثر دوباره از پیام دیررس یا <span dir="ltr">replay</span> را ایجاد می‌کند. عمر نگهداری باید از پنجرهٔ <span dir="ltr">broker retention</span>، <span dir="ltr">replay</span> دستی و <span dir="ltr">recovery</span> طولانی‌تر باشد؛ در این نسخه <span dir="ltr">cleanup</span> عملیاتی <span dir="ltr">Inbox</span> تعریف نشده است. <span dir="ltr">Outbox</span> پیام‌های <span dir="ltr">published/failed</span> را نیز خودکار پاک نمی‌کند؛ این نیاز به سیاست <span dir="ltr">retention/archival</span> دارد.

<span dir="ltr">Outbox</span> و <span dir="ltr">Inbox</span> سازگاری <span dir="ltr">eventual</span> ایجاد می‌کنند: <span dir="ltr">Scheduling</span> پس از <span dir="ltr">commit</span> مستقل از دسترس‌بودن <span dir="ltr">Booking</span> ثبت می‌شود و <span dir="ltr">Booking</span> پس از انتشار/مصرف <span dir="ltr">eventual</span> به <span dir="ltr">snapshot</span> می‌رسد؛ این فاصله باید با <span dir="ltr">backlog</span> و سن قدیمی‌ترین پیام پایش شود. ترتیب سراسری تضمین نیست: چند <span dir="ltr">publisher</span>، چند <span dir="ltr">consumer</span>، <span dir="ltr">retry</span> و <span dir="ltr">redelivery</span> ترتیب مشاهده را تغییر می‌دهند. <span dir="ltr">Outbox query</span> ترتیب تقریبی <span dir="ltr">claim</span> را با زمان تلاش و <span dir="ltr">MessageId</span> مرتب می‌کند، اما این ترتیب <span dir="ltr">commit-to-consume</span> نیست. برای نیاز واقعی ترتیب باید <span dir="ltr">version/sequence</span> در سطح <span dir="ltr">aggregate</span> و قاعدهٔ پذیرش <span dir="ltr">stale event</span> طراحی شود؛ در این مرحله <span dir="ltr">sequencer</span> یا <span dir="ltr">partitioning</span> پیاده نشده است. <span dir="ltr">`CorrelationId`</span> جریان کاری را گروه‌بندی می‌کند و <span dir="ltr">`CausationId`</span> پیام/فرمان مستقیم ایجادکننده را نشان می‌دهد؛ هیچ‌کدام جای <span dir="ltr">business key</span> را نمی‌گیرند.

تکامل قرارداد: افزودن فیلد اختیاری معمولاً سازگارتر از تغییر معنای فیلد یا حذف آن است. نوع منطقی و نسخهٔ صریح نگه داشته شوند؛ <span dir="ltr">consumer</span> نسخهٔ ناشناخته را <span dir="ltr">permanent failure</span> می‌داند. انتشار نسخهٔ جدید باید با هم‌زیستی <span dir="ltr">producer/consumer</span> قدیمی برنامه‌ریزی شود. <span dir="ltr">Polling Outbox</span> در این پروژه ساده و قابل‌فهم است اما بار <span dir="ltr">query</span> و <span dir="ltr">latency polling</span> دارد؛ <span dir="ltr">CDC</span> از <span dir="ltr">WAL</span> می‌تواند <span dir="ltr">latency</span>/بار <span dir="ltr">polling</span> را کم کند، ولی <span dir="ltr">connector</span>، <span dir="ltr">offset</span>، نگهداری <span dir="ltr">log</span> و عملیات بیشتری می‌خواهد. <span dir="ltr">Custom Outbox/Inbox</span> اینجا برای یادگیری <span dir="ltr">transaction</span>، <span dir="ltr">fencing</span> و <span dir="ltr">dedup</span> انتخاب شده است. <span dir="ltr">MassTransit built-in middleware</span> مناسب‌تر است وقتی نیازها با رفتار پشتیبانی‌شده‌اش منطبق‌اند و سرعت توسعه/نگهداری از کنترل <span dir="ltr">persistence</span> سفارشی مهم‌تر است؛ برای یک جریان نباید هم‌زمان <span dir="ltr">custom</span> و <span dir="ltr">built-in outbox</span> را فعال کرد.

## مشاهده‌پذیری و حدود ادعا

<span dir="ltr">Publisher</span> اندازه‌گیرهای <span dir="ltr">`outbox.publish.confirmed`</span> و <span dir="ltr">`outbox.publish.failed`</span> دارد. <span dir="ltr">consumer</span> نیز <span dir="ltr">`inbox.duplicates`</span> و <span dir="ltr">`inbox.processing.duration`</span> را ثبت می‌کند. <span dir="ltr">Query</span> پایش <span dir="ltr">pending</span>، سن پیام، <span dir="ltr">backlog</span> و <span dir="ltr">lease</span>های منقضی و روش مشاهدهٔ <span dir="ltr">error queue depth</span> در گزارش فاز آمده است. [گزارش فاز ۳](../phases/PHASE-03-MESSAGING.md)

## نتیجهٔ مشاهده‌شدهٔ خرابی و بازیابی

| آزمایش | مشاهده |
| --- | --- |
| قطع دسترسی شبکه به <span dir="ltr">RabbitMQ</span> | درخواست ساخت نمایش <span dir="ltr">`201 Created`</span> داد. <span dir="ltr">Outbox</span> یک تلاش ناموفق ثبت کرد. پس از باز شدن مسیر <span dir="ltr">TCP</span>، همان <span dir="ltr">MessageId</span> به <span dir="ltr">Inbox</span> رسید و صندلی ایجاد شد. |
| شکست ثبت <span dir="ltr">Published</span> پس از ارسال | <span dir="ltr">trigger</span> در <span dir="ltr">PostgreSQL</span> ثبت <span dir="ltr">Published</span> را رد کرد. یک <span dir="ltr">sequence</span> مستقل وقوع <span dir="ltr">trigger</span> را نشان داد. <span dir="ltr">host</span> دوم پس از منقضی‌کردن <span dir="ltr">lease</span>، همان <span dir="ltr">MessageId</span> را فرستاد و مسیر <span dir="ltr">Inbox</span> نتیجهٔ <span dir="ltr">`Duplicate`</span> داد. نسخهٔ ردیف <span dir="ltr">inventory</span> ثابت ماند. |
| قطع اتصال بعد از <span dir="ltr">commit</span> مصرف‌کننده | پس از <span dir="ltr">commit</span> و در حالی که <span dir="ltr">handler</span> هنوز منتظر بود، <span dir="ltr">relay</span> اتصال <span dir="ltr">TCP</span> را بست. <span dir="ltr">host</span> دوم همان <span dir="ltr">MessageId</span> را با <span dir="ltr">`Redelivered=true`</span> دریافت کرد. نتیجهٔ <span dir="ltr">Inbox</span> برابر <span dir="ltr">`Duplicate`</span> بود و نسخهٔ ردیف <span dir="ltr">inventory</span> ثابت ماند. |
| لغو حین درج موجودی | درج صندلی پس از <span dir="ltr">claim Inbox</span> در <span dir="ltr">PostgreSQL</span> روی <span dir="ltr">advisory lock</span> متوقف شد. <span dir="ltr">cancellation</span> آن تلاش را <span dir="ltr">rollback</span> کرد. پس از باز شدن <span dir="ltr">lock</span>، <span dir="ltr">MassTransit</span> همان <span dir="ltr">delivery</span> را <span dir="ltr">retry</span> کرد و فقط یک اثر ثبت شد. |
| چند ناشر | دو <span dir="ltr">host</span> با <span dir="ltr">owner</span>های جداگانه هشت پیام را <span dir="ltr">claim</span> کردند. هر هشت پیام با یک تلاش ثبت‌شده به <span dir="ltr">Published</span> رسیدند و در <span dir="ltr">Booking</span> اثر گذاشتند. |
| ارسال بدون مسیر | ارسال <span dir="ltr">mandatory</span> به <span dir="ltr">exchange</span> بدون <span dir="ltr">binding</span> نتیجهٔ <span dir="ltr">`broker-rejected`</span> داد. <span dir="ltr">row</span> در <span dir="ltr">Outbox</span> برای <span dir="ltr">retry</span> باقی ماند و <span dir="ltr">Inbox</span> درج نشد. |
| تغییر ترتیب | پیام دوم پیش از پیام اول پردازش شد، چون <span dir="ltr">NextAttempt</span> پیام اول در آینده بود. هر دو پس از رسیدن نوبتشان به <span dir="ltr">Inbox</span> رسیدند. |
| راه‌اندازی دوبارهٔ <span dir="ltr">broker</span> | یک پیام <span dir="ltr">persistent</span> با همان <span dir="ltr">payload</span> و <span dir="ltr">MessageId</span> از صف <span dir="ltr">durable</span> روی <span dir="ltr">volume</span> حفظ‌شده پس از <span dir="ltr">restart RabbitMQ 4.3.6</span> خوانده شد. |

## پرسش‌های مصاحبهٔ دشوار

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ <span dir="ltr">[Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md)</span> دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

## نمودار توالی و نقاط شکست

<div dir="ltr" align="left">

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

</div>

اگر تأیید <span dir="ltr">publisher</span> پیش از ثبت <span dir="ltr">Published</span> گم شود، <span dir="ltr">publish</span> مجدد ممکن است؛ <span dir="ltr">Inbox</span> اثر <span dir="ltr">Booking</span> را <span dir="ltr">dedupe</span> می‌کند. اگر <span dir="ltr">consumer</span> پیش از <span dir="ltr">commit</span> شکست بخورد، <span dir="ltr">Inbox</span> و <span dir="ltr">Inventory rollback</span> و <span dir="ltr">broker retry</span> می‌کند. اگر <span dir="ltr">commit</span> انجام شده و <span dir="ltr">ACK</span> گم شود، پیام دوباره تحویل می‌شود اما <span dir="ltr">fingerprint</span> ثبت‌شده از اثر تکراری جلوگیری می‌کند. این نمودار مدل شکست است؛ نتایج اجرای واقعی باید از گزارش <span dir="ltr">Phase 3</span> و <span dir="ltr">test log</span> بررسی شوند.

</div>
