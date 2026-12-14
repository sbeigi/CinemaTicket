<div dir="rtl" lang="fa">

# نقشهٔ مطالعهٔ <span dir="ltr">Senior / Tech Lead</span> با کد <span dir="ltr">CinemaTicket</span>

این نقشه برای مرور موضوعی پس از آشنایی با [مسیر درس‌ها](../../LEARNING.fa.md) است. اگر موضوعی برایت مبهم است، از فایل‌های معرفی‌شده شروع کن، سپس سناریوی پیشنهادی را به یک پیش‌بینی قابل بررسی تبدیل کن. پس از تمرین، همان رفتار را در تست‌ها و گزارش مرحلهٔ مرتبط پیدا کن و تفاوت نتیجهٔ خودت را یادداشت کن.

## ۱. <span dir="ltr">DDD</span> و <span dir="ltr">Modular Monolith</span>

**کد:** <span dir="ltr">`docs/adr/ADR-0001-modular-monolith.md`</span>، <span dir="ltr">`ADR-0005-catalog-aggregate-boundaries.md`</span>، <span dir="ltr">`src/Modules/*/*Domain`</span>، <span dir="ltr">`src/Modules/Catalog/Catalog.Domain/Auditoriums/Auditorium.cs`</span>، <span dir="ltr">`tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs`</span> و <span dir="ltr">`CompiledDependencyTests.cs`</span>.

یک صندلی در کاتالوگ مشخصات فیزیکی دارد و در رزرو مالک و وضعیت. معماری یکپارچهٔ ماژولار به ما اجازه می‌دهد این تفاوت را در یک واحد استقرار تمرین کنیم. یک ارجاع ممنوع را در شاخهٔ آموزشی وارد کن، تست مرز را اجرا کن و توضیح بده چه چیزی را تشخیص داد. بعد تغییر آزمایشی را برگردان و فرق نسخهٔ چیدمان با نسخهٔ هم‌زمانی سالن را در کد پیدا کن.

## ۲. <span dir="ltr">CQRS</span> و <span dir="ltr">application pipeline</span>

**کد:** <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Application/Cqrs/*`</span>، <span dir="ltr">`DependencyInjection.cs`</span>، <span dir="ltr">`docs/adr/ADR-0004-application-dispatcher.md`</span>، <span dir="ltr">`Booking.Application/BookingContracts.cs`</span>، <span dir="ltr">`Payments.Application/PaymentRequests.cs`</span>، و <span dir="ltr">`tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs`</span>.

یک فرمان و یک درخواست خواندنی را از ورودی تا رسیدگی‌کننده دنبال کن. چون ثبت گزارش، سنجش زمان و اعتبارسنجی مشترک‌اند، زنجیرهٔ رفتارها به یک نقطهٔ ثابت نیاز دارد. فراخوانی مستقیم را به عنوان گزینه‌ای ساده‌تر در نظر بگیر. در تست، ثبت دو رسیدگی‌کننده و لغو یک درخواست را امتحان کن و ترتیب اجرای رفتارها را ثبت کن.

## ۳. <span dir="ltr">EF Core</span> و <span dir="ltr">PostgreSQL</span> پیشرفته

**کد:** <span dir="ltr">`Catalog.Infrastructure/CatalogDbContext.cs`</span> و <span dir="ltr">`Persistence/Configurations/*`</span>، نمونه‌برداری از <span dir="ltr">`BookingDbContext.cs`</span> و <span dir="ltr">`PaymentsDbContext.cs`</span>، <span dir="ltr">migration</span> و <span dir="ltr">snapshot</span>های شش ماژول، <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs`</span>.

هر ماژول مدل، طرح‌واره و تاریخچهٔ مهاجرت خودش را دارد. نگاشت صریح سالن را بخوان تا ببینی کدام قاعده در <span dir="ltr">SQL</span> و کدام در مدل اعمال می‌شود. در یک پایگاه دادهٔ آزمایشی مهاجرت‌ها را از ابتدا اجرا کن و تفاوت مدل و تصویر آخرین مهاجرت را با <span dir="ltr">`has-pending-model-changes`</span> برای شش ماژول بررسی کن.

## ۴. تراکنش‌ها و هم‌زمانی

**کد:** <span dir="ltr">`Booking.Infrastructure/BookingStore.cs`</span>، <span dir="ltr">`BookingExpirationWorker.cs`</span>، <span dir="ltr">`Catalog.Domain/Auditoriums/Auditorium.cs`</span>، <span dir="ltr">`tests/CinemaTicket.IntegrationTests/AuditoriumConcurrencyTests.cs`</span> و <span dir="ltr">`docs/education/PHASE-01-BOOKING.fa.md`</span>.

درخواست چندصندلی باید یکجا نتیجه بگیرد. در <span dir="ltr">Booking</span> قفل با ترتیب ثابت، تغییر شرطی و شمار ردیف‌ها را دنبال کن و آن‌ها را با <span dir="ltr">`Revision`</span> سالن که برای تشخیص تغییر هم‌زمان است مقایسه کن. دو درخواست واقعی روی یک صندلی آزمایشی بفرست و علاوه بر یک تعارض و یک موفقیت، نبود دادهٔ نیمه‌کارهٔ بازنده را بررسی کن.

## ۵. <span dir="ltr">Durable idempotency</span>

**کد:** <span dir="ltr">`Booking.Infrastructure/BookingStore.cs`</span> و <span dir="ltr">`BookingDbContext.cs`</span>، <span dir="ltr">migration</span> <span dir="ltr">`DurableReservationIdempotency`</span>، <span dir="ltr">`tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs`</span> (نام دقیق تست را با <span dir="ltr">`rg --files tests`</span> بیابید)، <span dir="ltr">`docs/education/PHASE-02-IDEMPOTENCY.fa.md`</span>.

وقتی مشتری پاسخ رزرو را نمی‌گیرد، هویت و اثرانگشت درخواست به بازیابی نتیجه کمک می‌کنند. در تست، درخواست همسان را دوباره بفرست و پاسخ ذخیره‌شده را با وضعیت جاری رزرو مقایسه کن. اگر پاسخ را از طرف مشتری قطع می‌کنی، آزمایش را با شبیه‌سازی دقیقِ قطع تأیید تراکنش اشتباه نگیر.

## ۶. <span dir="ltr">RabbitMQ</span>، <span dir="ltr">Outbox</span> و <span dir="ltr">Inbox</span>

**کد:** <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/*`</span>، <span dir="ltr">`Hosts/CinemaTicket.Api/MessagingRegistration.cs`</span>، <span dir="ltr">`Scheduling.Infrastructure/Registration.cs`</span>، <span dir="ltr">`Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs`</span>، <span dir="ltr">`Fulfillment.Infrastructure/FulfillmentConsumer.cs`</span> و راهنمای فاز ۳.

مسیر یک پیام را از ثبت تغییر و <span dir="ltr">Outbox</span> تا پذیرش در <span dir="ltr">RabbitMQ</span> و ثبت اثر <span dir="ltr">Inbox</span> رسم کن. قطعی کارگزار، رسیدن دوبارهٔ همان پیام و رسیدن پیام با محتوای ناسازگار سه سناریوی جدا هستند. در محیط آزمایشی، قطعی را بازسازی کن و شناسه و تعداد اثر را بعد از راه‌اندازی دوباره مقایسه کن.

## ۷. تاب‌آوری <span dir="ltr">Payment</span>

**کد:** <span dir="ltr">`Payments.Domain/PaymentIntent.cs`</span>، <span dir="ltr">`Payments.Infrastructure/PaymentStore.cs`</span>، <span dir="ltr">`PaymentReconciliationWorker.cs`</span>، <span dir="ltr">`SimulatedGateways.cs`</span>، <span dir="ltr">`GatewayWebhook.cs`</span>، <span dir="ltr">`Payments.Application/ResolveCapturedPayment.cs`</span>، راهنمای فاز ۴.

دو حالت <span dir="ltr">`timeout-after-effects`</span> و <span dir="ltr">`permanently-unavailable`</span> را در شبیه‌ساز مقایسه کن. در حالت اول باید همان عملیات پیگیری شود. در حالت دوم، تغییر درگاه به وضعیت و مهلت مجاز بستگی دارد. نتیجهٔ ثبت‌شده در شبیه‌ساز، شناسهٔ عملیات و اجازهٔ تماس مدارشکن را جداگانه ثبت کن.

## ۸. <span dir="ltr">Saga</span> و جبران

**کد:** <span dir="ltr">`Fulfillment.Domain/FulfillmentProcess.cs`</span>، <span dir="ltr">`Fulfillment.Infrastructure/FulfillmentStore.cs`</span>، <span dir="ltr">`FulfillmentConsumer.cs`</span>، <span dir="ltr">`FulfillmentWorker.cs`</span>، <span dir="ltr">`Payments.Infrastructure/PaymentRefunds.cs`</span>، <span dir="ltr">`Ticketing.Infrastructure/TicketingStore.cs`</span> و راهنمای فاز ۵.

سه ماژول پرداخت، رزرو و صدور بلیت تراکنش‌های جدا دارند. نموداری بکش که از نتیجهٔ تأیید رزرو به کار صدور یا بازپرداخت برسد. با یک دادهٔ آزمایشی، شکست ثبت پایان کار پس از انجام اثر را دنبال کن و نشان بده چه چیزی پس از راه‌اندازی دوباره جلوی اثر تکراری را می‌گیرد.

## ۹. مهندسی کارایی

**کد:** <span dir="ltr">`perf/compose.yaml`</span>، <span dir="ltr">`perf/k6/common.js`</span> و <span dir="ltr">workload</span>ها، <span dir="ltr">`docs/performance/LOAD-TEST-RUNBOOK.md`</span> و <span dir="ltr">`LOAD-TEST-REPORT.md`</span>، <span dir="ltr">`BookingStore.AcquireIdempotencyClaimAsync`</span> و <span dir="ltr">`OutboxRetentionWorker.cs`</span>.

ابتدا مشخص کن مشکل مربوط به زمان پاسخ است، تعداد نوشتن یا تأخیر صف. داده و منابع دو اجرا را ثابت نگه دار. شمار درج در تکرار درخواست و طرح پرس‌وجوی خواندن موجودی را جدا بررسی کن. برای بررسی هزینهٔ عقب‌ماندگی، حجم دادهٔ آزمایشی را عوض کن و زمان همان پرس‌وجو را ثبت کن.

## ۱۰. مشاهده‌پذیری و بازیابی خطا

**کد:** <span dir="ltr">`Hosts/CinemaTicket.Api/ObservabilityRegistration.cs`</span>، <span dir="ltr">`MessagingRegistration.cs`</span>، <span dir="ltr">`OutboxPublisher.cs`</span>، <span dir="ltr">`PaymentReconciliationWorker.cs`</span>، <span dir="ltr">`FulfillmentWorker.cs`</span>، <span dir="ltr">`perf/otel-collector.yaml`</span> و گزارش بار فاز ۶.

ردگیری نمونهٔ یک مسیر، شاخص جمعی و گزارش ساخت‌یافته به پرسش‌های متفاوتی پاسخ می‌دهند. در محیط آزمایشی، وقفهٔ گردآورنده را با شکست کار پایدار مقایسه کن. پس از بازیابی، فقط به یک نمونه از شاخص صف بسنده نکن؛ روند صف و تغییر وضعیت ثبت‌شده را هم ببین.

## ۱۱. <span dir="ltr">Trade-off</span> و رهبری فنی

**کد:** <span dir="ltr">ADR</span>های ۰۰۰۱ تا ۰۰۰۵، <span dir="ltr">`docs/phases/PHASE-01..06*.md`</span>، <span dir="ltr">`docs/audits/PERSISTENCE-REVIEW-001.md`</span>، <span dir="ltr">`docs/audits/AUDIT-001-RESOLUTION.md`</span>، <span dir="ltr">`KNOWN-LIMITATIONS.md`</span> و <span dir="ltr">CI</span>.

برای یک تغییر آینده سند تصمیم معماری بنویس. از مسئله و قاعده‌ای شروع کن که باید حفظ شود. دو گزینه را با اثرشان بر تست، انتشار و بازگشت مقایسه کن و مشخص کن چه شاهد تازه‌ای می‌تواند انتخاب را تغییر دهد.

## توالی اجرای آزمایش

1. ابتدا تست‌های <span dir="ltr">Unit</span> و <span dir="ltr">Architecture</span> را اجرا کنید.
2. برای <span dir="ltr">PostgreSQL</span> و <span dir="ltr">RabbitMQ</span> فقط محیط <span dir="ltr">disposable</span> و دستورات <span dir="ltr">`docs/Development-Database.md`</span> را به کار ببرید.
3. <span dir="ltr">Migration</span>، <span dir="ltr">transitive NuGet Audit</span>، <span dir="ltr">Release build</span> و تست‌های واقعی <span dir="ltr">infrastructure</span> را اجرا کنید.
4. پیش از هر <span dir="ltr">benchmark</span>، <span dir="ltr">fixture</span> و <span dir="ltr">limit</span>های <span dir="ltr">runbook</span> را بررسی کنید.
5. نتیجه، <span dir="ltr">command</span>، تعداد تست، <span dir="ltr">skip</span> و <span dir="ltr">limitation</span> را در <span dir="ltr">checkpoint</span> ثبت کنید؛ هیچگاه نتیجهٔ محلی را به <span dir="ltr">production</span> تعمیم ندهید.

برای پرسش‌های مصاحبهٔ مبتنی بر همین کد به [راهنمای مصاحبه](INTERVIEW-GUIDE.fa.md) مراجعه کنید.

</div>
