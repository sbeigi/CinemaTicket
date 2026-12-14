<div dir="rtl" lang="fa">

# <span dir="ltr">Phase 6</span> — کارایی، مشاهده‌پذیری و بازیابی

این راهنما نتیجهٔ پیاده‌سازی و آزمایش واقعی همین <span dir="ltr">repository</span> را توضیح می‌دهد. گزارش اندازه‌گیری‌ها و دستورهای بازتولید در [گزارش کارایی](../performance/LOAD-TEST-REPORT.md) و <span dir="ltr">[runbook](../performance/LOAD-TEST-RUNBOOK.md)</span> است. همهٔ <span dir="ltr">workload</span>ها روی <span dir="ltr">stack</span> موقت <span dir="ltr">PostgreSQL</span> و <span dir="ltr">RabbitMQ</span> اجرا شدند؛ این اعداد ظرفیت <span dir="ltr">production</span> نیستند.

## مسیرهای کد

| موضوع | فایل‌ها |
| --- | --- |
| ثبت <span dir="ltr">ASP.NET</span>، <span dir="ltr">MassTransit</span>، <span dir="ltr">Npgsql</span> و <span dir="ltr">OTLP</span> | <span dir="ltr">`src/Hosts/CinemaTicket.Api/ObservabilityRegistration.cs`</span>, <span dir="ltr">`Program.cs`</span> |
| <span dir="ltr">Outbox backlog</span>، <span dir="ltr">age</span> و <span dir="ltr">publication metric</span> | <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxPublisher.cs`</span>, <span dir="ltr">`PostgresOutbox.cs`</span> |
| <span dir="ltr">cleanup</span> پیام‌های منتشرشده | <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxRetentionWorker.cs`</span>, <span dir="ltr">`MessagingRegistration.cs`</span> |
| <span dir="ltr">backlog</span> و <span dir="ltr">latency</span> در <span dir="ltr">Payments/Fulfillment</span> | <span dir="ltr">`PaymentReconciliationWorker.cs`</span>, <span dir="ltr">`PaymentStore.cs`</span>, <span dir="ltr">`PaymentCapturedConsumer.cs`</span>, <span dir="ltr">`FulfillmentConsumer.cs`</span> |
| <span dir="ltr">claim</span> و <span dir="ltr">replay</span> رزرو | <span dir="ltr">`src/Modules/Booking/Booking.Infrastructure/BookingStore.cs`</span>, <span dir="ltr">`tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs`</span> |
| <span dir="ltr">workload</span>های تکرارپذیر | <span dir="ltr">`perf/compose.yaml`</span>, <span dir="ltr">`perf/k6/*.js`</span>, <span dir="ltr">`perf/seed.sql`</span> |

## چرا خواندن <span dir="ltr">claim</span> قبل از <span dir="ltr">INSERT</span>؟

قبل از تغییر، درخواست <span dir="ltr">replay</span> همان <span dir="ltr">`INSERT ... ON CONFLICT DO NOTHING`</span> را اجرا می‌کرد و سپس نتیجهٔ اصلی را می‌خواند. آزمایش 75,<span dir="ltr">595 replay</span> فقط <span dir="ltr">71 claim</span> زنده داشت، اما <span dir="ltr">PostgreSQL</span> تعداد 101,<span dir="ltr">900 tuple insert</span> را ثبت کرد و جدول به حدود <span dir="ltr">19 MiB</span> رسید. مسیر جدید ابتدا <span dir="ltr">claim</span> موجود را با کلید <span dir="ltr">`(actor_id, operation, idempotency_key)`</span> می‌خواند. اگر وجود نداشت، همان <span dir="ltr">INSERT conflict-safe</span> را اجرا می‌کند؛ <span dir="ltr">unique constraint</span> رقابت دو درخواست اول را سریال می‌کند.

تست <span dir="ltr">PostgreSQL</span> برای <span dir="ltr">claim</span> تکمیل‌شده یک <span dir="ltr">trigger</span> نصب می‌کند که هر <span dir="ltr">INSERT</span> مجدد همان کلید را رد کند. <span dir="ltr">replay</span> همچنان همان <span dir="ltr">reservation</span> را برمی‌گرداند. تست <span dir="ltr">concurrent first claim</span> نیز موفق شد. در اندازه‌گیری پس از تغییر، 74,<span dir="ltr">982 replay</span> انجام شد و <span dir="ltr">`n_tup_ins`</span> روی 101,900، تعداد <span dir="ltr">row</span> زنده روی 71، و اندازهٔ <span dir="ltr">relation</span> روی 19,988,<span dir="ltr">480 bytes</span> ماند. <span dir="ltr">p95</span> از 9.42 به <span dir="ltr">9.1 ms</span> تغییر کرد؛ این اختلاف کوچک اثبات بهبود <span dir="ltr">latency</span> نیست. شواهد اصلی، حذف <span dir="ltr">write amplification</span> بدون تغییر نتیجهٔ <span dir="ltr">replay</span> است.

شکل <span dir="ltr">SQL</span> مربوط به <span dir="ltr">claim</span> در <span dir="ltr">`BookingStore.AcquireIdempotencyClaimAsync`</span>:

<div dir="ltr" align="left">

```sql
SELECT ...
FROM booking.reservation_idempotency
WHERE actor_id = @actor
  AND operation = @operation
  AND idempotency_key = @key;

-- فقط در نبود claim:
INSERT INTO booking.reservation_idempotency (...)
VALUES (...)
ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING;
```

</div>

این تغییر <span dir="ltr">claim</span>، <span dir="ltr">reservation</span>، <span dir="ltr">seat links</span> و نتیجهٔ <span dir="ltr">replay</span> را از تراکنش واحد جدا نمی‌کند. در صورت نامشخص بودن <span dir="ltr">commit</span>، شناسهٔ اصلی درخواست همچنان کلید <span dir="ltr">resolve</span> است.

## آزمایش و مشاهده‌پذیری

<span dir="ltr">Compose</span> محدودیت <span dir="ltr">API</span> و <span dir="ltr">PostgreSQL</span> را هر کدام به <span dir="ltr">2 CPU</span> و <span dir="ltr">2 GiB memory</span> محدود کرد. <span dir="ltr">k6</span> از نام <span dir="ltr">service</span> یعنی <span dir="ltr">`http://api:8080`</span> استفاده می‌کند؛ <span dir="ltr">actor</span> و <span dir="ltr">idempotency key</span> برای <span dir="ltr">workload</span>های نوشتنی باید بین <span dir="ltr">run</span>ها یکتا باشد. جدول نتایج کامل در گزارش است. چند نتیجهٔ نهایی:

- <span dir="ltr">Read stress</span> با <span dir="ltr">20 VU</span> و 60 ثانیه: 88,950 درخواست، حدود 1,<span dir="ltr">482 req/s</span>، <span dir="ltr">P50=10.09 ms</span>، <span dir="ltr">P95=34.73 ms</span> و <span dir="ltr">P99=66.11 ms</span>.
- <span dir="ltr">Read soak</span> با <span dir="ltr">2 VU</span> و 5 دقیقه: 293,981 درخواست، حدود <span dir="ltr">980 req/s</span>، <span dir="ltr">P50=1.84 ms</span>، <span dir="ltr">P95=2.80 ms</span> و <span dir="ltr">P99=3.29 ms</span>.
- 50 رزرو برای <span dir="ltr">seat</span>های جداگانه همگی موفق شدند. در <span dir="ltr">hot-seat</span> با <span dir="ltr">5 VU</span>، یک برنده و 47,<span dir="ltr">169 conflict</span> مورد انتظار داشتیم.
- پنج <span dir="ltr">workload</span> تا <span dir="ltr">Payment Captured</span> و <span dir="ltr">Booking Confirmed</span> کامل شدند؛ <span dir="ltr">P95</span> این زمان 1.65 ثانیه بود. بررسی <span dir="ltr">SQL</span> پس از <span dir="ltr">workload</span> پنج <span dir="ltr">issuance</span> و دقیقاً یک <span dir="ltr">ticket</span> برای هر <span dir="ltr">seat</span> رزروشده را جداگانه تأیید کرد؛ <span dir="ltr">latency</span> صدور <span dir="ltr">ticket</span> اندازه‌گیری نشد.
- هنگام <span dir="ltr">hot-seat</span> با <span dir="ltr">20 VU</span>، نمونه‌گیری <span dir="ltr">PostgreSQL</span> بین صفر تا <span dir="ltr">9 lock waiter/ungranted lock</span> را نشان داد؛ پس از اجرا <span dir="ltr">deadlock</span> صفر بود.

<span dir="ltr">`ObservabilityRegistration`</span> فقط اگر <span dir="ltr">`OpenTelemetry:Otlp:Endpoint`</span> یک <span dir="ltr">URI</span> معتبر باشد <span dir="ltr">exporter</span> را فعال می‌کند. <span dir="ltr">Sampling</span> پیش‌فرض <span dir="ltr">trace</span> پنج درصد است. <span dir="ltr">`http.route`</span> الگوی <span dir="ltr">route</span> است تا شناسه‌های <span dir="ltr">path</span> به <span dir="ltr">label</span> تبدیل نشوند. <span dir="ltr">Npgsql meter</span> تعداد <span dir="ltr">connection</span>های <span dir="ltr">idle/used</span> و مدت <span dir="ltr">query</span> را ثبت می‌کند. <span dir="ltr">Custom meter</span>ها تعداد و قدیمی‌ترین سن <span dir="ltr">Outbox</span> حل‌نشده، کارهای <span dir="ltr">reconciliation</span>، و <span dir="ltr">latency</span> مصرف <span dir="ltr">Payment/Fulfillment</span> را می‌دهند. تست <span dir="ltr">runtime</span> واقعی، <span dir="ltr">trace</span> و <span dir="ltr">structured-log batch</span> را به <span dir="ltr">collector</span> محلی رساند و <span dir="ltr">metric endpoint route template</span> و <span dir="ltr">pool</span> را نشان داد. <span dir="ltr">label</span>های <span dir="ltr">metric</span> نباید <span dir="ltr">reservation ID</span>، <span dir="ltr">payment ID</span> یا <span dir="ltr">message ID</span> داشته باشند.

## <span dir="ltr">Retention</span> و <span dir="ltr">recovery</span>

<span dir="ltr">`OutboxRetentionWorker`</span> تنها ردیف‌های <span dir="ltr">`published`</span> قدیمی‌تر از 30 روز را، در <span dir="ltr">batch</span> محدود، پاک می‌کند. <span dir="ltr">PostgreSQL clock</span> مرجع زمان است. <span dir="ltr">claim</span>ها با <span dir="ltr">`FOR UPDATE SKIP LOCKED`</span> گرفته می‌شوند تا <span dir="ltr">worker</span>های هم‌زمان روی یک ردیف کار نکنند. <span dir="ltr">`pending`</span>, <span dir="ltr">`processing`</span>, <span dir="ltr">`failed`</span> و <span dir="ltr">Inbox</span>ها حذف نمی‌شوند. پاکسازی به طور پیش‌فرض خاموش است و فقط در <span dir="ltr">Compose</span> آزمایش کارایی فعال شده است. تست واقعی <span dir="ltr">PostgreSQL</span> تعداد <span dir="ltr">batch</span>، اجرای تکراری، و باقی‌ماندن پیام‌های ناتمام و <span dir="ltr">Inbox</span> را بررسی کرد.

آزمایش <span dir="ltr">outage</span> روی <span dir="ltr">RabbitMQ</span> موقت انجام شد: <span dir="ltr">API</span> هنگام خاموش بودن <span dir="ltr">broker</span> یک رزرو ثبت کرد و پیام <span dir="ltr">`Booking.ReservationCreated`</span> در <span dir="ltr">Outbox</span> <span dir="ltr">`pending`</span> ماند. <span dir="ltr">API</span> در همان وضعیت <span dir="ltr">restart</span> شد. پس از راه‌اندازی <span dir="ltr">RabbitMQ</span>، همان <span dir="ltr">`message_id`</span> منتشر شد و همان شناسه یک بار در <span dir="ltr">Fulfillment Inbox</span> دیده شد؛ رزرو <span dir="ltr">durable</span> نیز یکی بود. این تست <span dir="ltr">recovery</span> پیام را ثابت می‌کند، نه از دست‌رفتن <span dir="ltr">acknowledgement</span> تراکنش <span dir="ltr">PostgreSQL</span>.

<span dir="ltr">Inbox</span>ها فعلاً بدون <span dir="ltr">TTL</span> می‌مانند. شناسه و <span dir="ltr">fingerprint</span> آن‌ها از برخورد یک پیام دیررس یا استفادهٔ دوباره از همان <span dir="ltr">ID</span> با محتوای دیگر جلوگیری می‌کند. قرارداد <span dir="ltr">RabbitMQ</span> حداکثر عمر <span dir="ltr">redelivery</span> را تعیین نمی‌کند. حذف پس از 30 روز بدون قرارداد <span dir="ltr">replay</span> می‌تواند <span dir="ltr">conflict detection</span> را از بین ببرد؛ پس محدودیت رشد <span dir="ltr">Inbox</span> ثبت شده و هیچ رکوردی پاک نشده است. تست <span dir="ltr">commit-ack loss</span> در <span dir="ltr">PostgreSQL</span> هم اجرا نشد: کانتینر <span dir="ltr">DB</span> ابزار <span dir="ltr">`tc`</span> و قابلیت <span dir="ltr">`NET_ADMIN`</span> ندارد، بنابراین قطع شبکه نمی‌تواند با اطمینان به فاصلهٔ پس از <span dir="ltr">commit</span> و پیش از <span dir="ltr">acknowledgement</span> محدود شود.

## پرسش‌های تمرینی <span dir="ltr">Senior / Tech Lead</span>

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ <span dir="ltr">[Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md)</span> دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

</div>
