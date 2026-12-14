# Phase 6 — کارایی، مشاهده‌پذیری و بازیابی

این راهنما نتیجهٔ پیاده‌سازی و آزمایش واقعی همین repository را توضیح می‌دهد. گزارش اندازه‌گیری‌ها و دستورهای بازتولید در [گزارش کارایی](../performance/LOAD-TEST-REPORT.md) و [runbook](../performance/LOAD-TEST-RUNBOOK.md) است. همهٔ workloadها روی stack موقت PostgreSQL و RabbitMQ اجرا شدند؛ این اعداد ظرفیت production نیستند.

## مسیرهای کد

| موضوع | فایل‌ها |
| --- | --- |
| ثبت ASP.NET، MassTransit، Npgsql و OTLP | `src/Hosts/CinemaTicket.Api/ObservabilityRegistration.cs`, `Program.cs` |
| Outbox backlog، age و publication metric | `src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxPublisher.cs`, `PostgresOutbox.cs` |
| cleanup پیام‌های منتشرشده | `src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxRetentionWorker.cs`, `MessagingRegistration.cs` |
| backlog و latency در Payments/Fulfillment | `PaymentReconciliationWorker.cs`, `PaymentStore.cs`, `PaymentCapturedConsumer.cs`, `FulfillmentConsumer.cs` |
| claim و replay رزرو | `src/Modules/Booking/Booking.Infrastructure/BookingStore.cs`, `tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs` |
| workloadهای تکرارپذیر | `perf/compose.yaml`, `perf/k6/*.js`, `perf/seed.sql` |

## چرا خواندن claim قبل از INSERT؟

قبل از تغییر، درخواست replay همان `INSERT ... ON CONFLICT DO NOTHING` را اجرا می‌کرد و سپس نتیجهٔ اصلی را می‌خواند. آزمایش 75,595 replay فقط 71 claim زنده داشت، اما PostgreSQL تعداد 101,900 tuple insert را ثبت کرد و جدول به حدود 19 MiB رسید. مسیر جدید ابتدا claim موجود را با کلید `(actor_id, operation, idempotency_key)` می‌خواند. اگر وجود نداشت، همان INSERT conflict-safe را اجرا می‌کند؛ unique constraint رقابت دو درخواست اول را سریال می‌کند.

تست PostgreSQL برای claim تکمیل‌شده یک trigger نصب می‌کند که هر INSERT مجدد همان کلید را رد کند. replay همچنان همان reservation را برمی‌گرداند. تست concurrent first claim نیز موفق شد. در اندازه‌گیری پس از تغییر، 74,982 replay انجام شد و `n_tup_ins` روی 101,900، تعداد row زنده روی 71، و اندازهٔ relation روی 19,988,480 bytes ماند. p95 از 9.42 به 9.1 ms تغییر کرد؛ این اختلاف کوچک اثبات بهبود latency نیست. شواهد اصلی، حذف write amplification بدون تغییر نتیجهٔ replay است.

شکل SQL مربوط به claim در `BookingStore.AcquireIdempotencyClaimAsync`:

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

این تغییر claim، reservation، seat links و نتیجهٔ replay را از تراکنش واحد جدا نمی‌کند. در صورت نامشخص بودن commit، شناسهٔ اصلی درخواست همچنان کلید resolve است.

## آزمایش و مشاهده‌پذیری

Compose محدودیت API و PostgreSQL را هر کدام به 2 CPU و 2 GiB memory محدود کرد. k6 از نام service یعنی `http://api:8080` استفاده می‌کند؛ actor و idempotency key برای workloadهای نوشتنی باید بین runها یکتا باشد. جدول نتایج کامل در گزارش است. چند نتیجهٔ نهایی:

- Read stress با 20 VU و 60 ثانیه: 88,950 درخواست، حدود 1,482 req/s، P50=10.09 ms، P95=34.73 ms و P99=66.11 ms.
- Read soak با 2 VU و 5 دقیقه: 293,981 درخواست، حدود 980 req/s، P50=1.84 ms، P95=2.80 ms و P99=3.29 ms.
- 50 رزرو برای seatهای جداگانه همگی موفق شدند. در hot-seat با 5 VU، یک برنده و 47,169 conflict مورد انتظار داشتیم.
- پنج جریان Payment → Booking → Ticketing کامل شدند؛ P95 زمان تکمیل 1.65 ثانیه بود. SQL نشان داد هر reservation پنج‌تایی دارای یک issuance و دقیقاً یک ticket برای هر seat رزروشده است.
- هنگام hot-seat با 20 VU، نمونه‌گیری PostgreSQL بین صفر تا 9 lock waiter/ungranted lock را نشان داد؛ پس از اجرا deadlock صفر بود.

`ObservabilityRegistration` فقط اگر `OpenTelemetry:Otlp:Endpoint` یک URI معتبر باشد exporter را فعال می‌کند. Sampling پیش‌فرض trace پنج درصد است. `http.route` الگوی route است تا شناسه‌های path به label تبدیل نشوند. Npgsql meter تعداد connectionهای idle/used و مدت query را ثبت می‌کند. Custom meterها تعداد و قدیمی‌ترین سن Outbox حل‌نشده، کارهای reconciliation، و latency مصرف Payment/Fulfillment را می‌دهند. تست runtime واقعی، trace و structured-log batch را به collector محلی رساند و metric endpoint route template و pool را نشان داد. labelهای metric نباید reservation ID، payment ID یا message ID داشته باشند.

## Retention و recovery

`OutboxRetentionWorker` تنها ردیف‌های `published` قدیمی‌تر از 30 روز را، در batch محدود، پاک می‌کند. PostgreSQL clock مرجع زمان است. claimها با `FOR UPDATE SKIP LOCKED` گرفته می‌شوند تا workerهای هم‌زمان روی یک ردیف کار نکنند. `pending`, `processing`, `failed` و Inboxها حذف نمی‌شوند. پاکسازی به طور پیش‌فرض خاموش است و فقط در Compose آزمایش کارایی فعال شده است. تست واقعی PostgreSQL تعداد batch، اجرای تکراری، و باقی‌ماندن پیام‌های ناتمام و Inbox را بررسی کرد.

آزمایش outage روی RabbitMQ موقت انجام شد: API هنگام خاموش بودن broker یک رزرو ثبت کرد و پیام `Booking.ReservationCreated` در Outbox `pending` ماند. API در همان وضعیت restart شد. پس از راه‌اندازی RabbitMQ، همان `message_id` منتشر شد و همان شناسه یک بار در Fulfillment Inbox دیده شد؛ رزرو durable نیز یکی بود. این تست recovery پیام را ثابت می‌کند، نه از دست‌رفتن acknowledgement تراکنش PostgreSQL.

Inboxها فعلاً بدون TTL می‌مانند. شناسه و fingerprint آن‌ها از برخورد یک پیام دیررس یا استفادهٔ دوباره از همان ID با محتوای دیگر جلوگیری می‌کند. قرارداد RabbitMQ حداکثر عمر redelivery را تعیین نمی‌کند. حذف پس از 30 روز بدون قرارداد replay می‌تواند conflict detection را از بین ببرد؛ پس محدودیت رشد Inbox ثبت شده و هیچ رکوردی پاک نشده است. تست commit-ack loss در PostgreSQL هم اجرا نشد: کانتینر DB ابزار `tc` و قابلیت `NET_ADMIN` ندارد، بنابراین قطع شبکه نمی‌تواند با اطمینان به فاصلهٔ پس از commit و پیش از acknowledgement محدود شود.

## پرسش‌های تمرینی Senior / Tech Lead

1. **چرا unique constraint هنوز لازم است، با اینکه ابتدا SELECT می‌زنیم؟** دو درخواست هم‌زمان ممکن است هر دو پیش از INSERT چیزی نبینند؛ constraint و `ON CONFLICT` تعیین‌کنندهٔ برنده است.
2. **چرا Outbox را قبل از انتشار حذف نمی‌کنیم؟** commit دیتابیس و publish به RabbitMQ یک تراکنش مشترک نیستند. حذف پیام در حالت نامعلوم می‌تواند event گم کند؛ فقط پیام‌های `published` عمرگذشته پاک می‌شوند.
3. **چرا Inbox TTL نمی‌گذاریم؟** قرارداد broker حداکثر سن پیام را تضمین نمی‌کند و Inbox علاوه بر dedupe، تطبیق شناسه و fingerprint را انجام می‌دهد.
4. **چرا بر اساس EXPLAIN برای 400 seat ایندکس اضافه نشد؟** اجرای query حدود 0.479ms بود و فقط یک screening کوچک وجود داشت؛ شواهد برای توجیه index با هزینهٔ write کافی نبود.
5. **چرا نتایج محلی ظرفیت production نیست؟** میزبان محدود و اشتراکی، fixture کوچک و resource caps مشخص‌اند؛ رفتار شبکه، deployment topology، دادهٔ واقعی و load پایدار production در این آزمایش حاضر نیستند.

در quality gate محلی Phase 6، همهٔ 253 تست Release بدون skip موفق شدند: 73 Unit، 32 Architecture، 26 Integration مستقل از زیرساخت، 100 تست PostgreSQL واقعی، و 22 تست RabbitMQ واقعی. هر شش EF model با migrationها سازگار بود و audit وابستگی‌ها برای 34 پروژه vulnerability پیدا نکرد. Restore، build (با صفر warning/error)، Docker Compose، `actionlint` و `git diff --check` نیز موفق شدند. گزارش نتیجه در [گزارش فاز](../phases/PHASE-06-PERFORMANCE.md) و checkpoint ثبت شده است.

آمادگی Phase 6 به‌صورت **CONDITIONAL** ثبت شد: Inbox برای حفظ identity به شکل نامحدود نگه داشته می‌شود تا replay horizon تعریف شود؛ آزمایش از دست‌رفتن network acknowledgement تراکنش PostgreSQL هم با ابزار/قابلیت‌های موجود قابل زمان‌بندی دقیق نبود. Phase 7 شروع نشده است.
