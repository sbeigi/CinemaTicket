# نقشهٔ مطالعهٔ Senior / Tech Lead با کد CinemaTicket

این مسیر از رفتارهای واقعی مخزن شروع می‌کند. ترتیب پیشنهادی عمداً از مرزهای مدل به سمت تراکنش، پیام، بازیابی، مشاهده‌پذیری و تصمیم‌های رهبری می‌رود. برای هر بخش، اول فایل‌های مشخص‌شده را بخوانید، سپس تست‌ها و گزارش فاز مربوط را دنبال کنید. راهنماهای فاز ۱ تا ۶ جزئیات تکمیلی دارند و در این سند تکرار نشده‌اند.

## ۱. DDD و Modular Monolith

**کد:** `docs/adr/ADR-0001-modular-monolith.md`، `ADR-0005-catalog-aggregate-boundaries.md`، `src/Modules/*/*Domain`، `src/Modules/Catalog/Catalog.Domain/Auditoriums/Auditorium.cs`، `tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs` و `CompiledDependencyTests.cs`.

**مسئله و دلیل طراحی:** Domain هر ماژول قواعدی را نگه می‌دارد که فقط همان ماژول مالک آن است. Scheduling snapshot سالن را می‌سازد؛ Booking موجودی رزروپذیر خودش را دارد. یک deployable ساده اجازه می‌دهد مرزها و قراردادها تمرین شوند بدون هزینهٔ عملیاتی چند سرویس.

**جایگزین‌ها:** لایهٔ یکپارچهٔ مشترک، microservice برای هر ماژول، یا یک دیتابیس/مدل مشترک. هر کدام هزینهٔ تغییر، استقرار و سازگاری متفاوتی دارد.

**شکست قابل بررسی:** ارجاع Infrastructure ماژول دیگر، FK بین schemaها، انتشار Entity داخلی در قرارداد یا بارگیری ناقص aggregate می‌تواند مرز را دور بزند.

**تمرین:** در ArchitectureTests یک edge نامجاز به صورت کنترل‌شده معرفی کنید، تست مرز را اجرا کنید، سپس edge را حذف کنید. بعد توضیح دهید چرا `Auditorium.Revision` با `LayoutVersion` هدف متفاوت دارد.

## ۲. CQRS و application pipeline

**کد:** `src/BuildingBlocks/CinemaTicket.Application/Cqrs/*`، `DependencyInjection.cs`، `docs/adr/ADR-0004-application-dispatcher.md`، `Booking.Application/BookingContracts.cs`، `Payments.Application/PaymentRequests.cs`، و `tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs`.

**مسئله و دلیل طراحی:** Command و Query قراردادهای جدا و handlerهای scoped دارند؛ pipeline ترتیب logging، timing و validation را هماهنگ می‌کند. این جداسازی درون برنامه است و به معنی Event Sourcing یا دیتابیس مجزا نیست.

**جایگزین‌ها:** فراخوانی مستقیم سرویس‌ها، mediator آماده، یا pipelineهای مستقل برای هر endpoint. انتخاب فعلی dependency کم و نقاط آموزشی قابل مشاهده دارد اما بخشی از قابلیت‌ها را خود پروژه نگه‌داری می‌کند.

**شکست قابل بررسی:** ثبت دو handler برای یک قرارداد، resolve کردن dispatcher از singleton، نادیده‌گرفتن cancellation یا تبدیل خطای مورد انتظار به exception.

**تمرین:** command تستی با validator و دو behavior بسازید؛ ترتیب اجرا و cancellation را در تست بررسی کنید و سرویس را در یک scope تازه resolve کنید.

## ۳. EF Core و PostgreSQL پیشرفته

**کد:** `Catalog.Infrastructure/CatalogDbContext.cs` و `Persistence/Configurations/*`، نمونه‌برداری از `BookingDbContext.cs` و `PaymentsDbContext.cs`، migration و snapshotهای شش ماژول، `src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs`.

**مسئله و دلیل طراحی:** هر ماژول schema، context و migration خودش را دارد. نگاشت‌ها صریح‌اند و قیود مهم در PostgreSQL نیز اعمال می‌شوند. SQLهای claim/lock در مسیرهای رقابتی به جای اتکا به رفتار ضمنی ORM صریح‌اند.

**جایگزین‌ها:** schema مشترک، `EnsureCreated`، نگاشت‌های convention-only، یا ORM/SQL دست‌نویس کامل. migrationها برای تکامل schema قابل تکرارند؛ `EnsureCreated` چرخهٔ migration را دور می‌زند.

**شکست قابل بررسی:** snapshot قدیمی، اختلاف مدل و migration، query روی دادهٔ stale، قید یکتا یا ordering ناقص، و materialization با constructor ناسازگار.

**تمرین:** migration history هر context را روی پایگاه‌دادهٔ disposable از صفر بسازید، مدل را دوباره بررسی کنید و `has-pending-model-changes` را برای هر شش ماژول اجرا کنید.

## ۴. تراکنش‌ها و هم‌زمانی

**کد:** `Booking.Infrastructure/BookingStore.cs`، `BookingExpirationWorker.cs`، `Catalog.Domain/Auditoriums/Auditorium.cs`، `tests/CinemaTicket.IntegrationTests/AuditoriumConcurrencyTests.cs` و `docs/education/PHASE-01-BOOKING.fa.md`.

**مسئله و دلیل طراحی:** رزرو چند صندلی باید یک‌جا موفق یا rollback شود. قفل با ترتیب پایدار، UPDATE شرطی و بررسی تعداد ردیف‌ها تصمیم را به write متصل می‌کند. Revision سالن نمونهٔ concurrency token aggregate است؛ موجودی Booking برای رقابت صندلی از مالکیت خود ردیف استفاده می‌کند.

**جایگزین‌ها:** optimistic retry، pessimistic locking، Serializable، یا compare-and-swap. هر روش در contention، deadlock و retry هزینهٔ متفاوتی دارد.

**شکست قابل بررسی:** دو موفقیت برای یک صندلی، deadlock در ترتیب معکوس، partial commit، آزادسازی صندلی رزرو دیگر، یا تصمیم زمانی مبتنی بر زمان شروع transaction پس از انتظار روی lock.

**تمرین:** یک تست واقعی PostgreSQL با دو DbContext بنویسید که به‌طور هم‌زمان همان seat را رزرو می‌کنند؛ دقیقاً یک موفقیت و یک conflict و rollback کامل بازنده را اثبات کنید.

## ۵. Durable idempotency

**کد:** `Booking.Infrastructure/BookingStore.cs` و `BookingDbContext.cs`، migration `DurableReservationIdempotency`، `tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs` (نام دقیق تست را با `rg --files tests` بیابید)، `docs/education/PHASE-02-IDEMPOTENCY.fa.md`.

**مسئله و دلیل طراحی:** retry همان درخواست پس از timeout باید نتیجهٔ اولیه را بدهد. کلید، actor/endpoint و fingerprint درخواست، claim یکتا و snapshot پاسخ در تراکنش با رزرو و رویداد ذخیره می‌شوند. پاسخ replay از read state جاری رزرو مستقل است.

**جایگزین‌ها:** cache کوتاه‌مدت، قفل توزیع‌شده، یا تکرار آزاد عملیات. cache به‌تنهایی دوام، اتمیک بودن با business write یا نتیجهٔ commit نامعلوم را پوشش نمی‌دهد.

**شکست قابل بررسی:** دو claim اولیهٔ هم‌زمان، reuse کلید با payload متفاوت، duplicate insert در replay، انقضای زودهنگام، یا retry کور پس از قطع ACK commit.

**تمرین:** درخواست را پس از commit ولی قبل از پاسخ از دید client قطع کنید؛ همان کلید را دوباره بفرستید و پاسخ ذخیره‌شده را با status جاری رزرو مقایسه کنید.

## ۶. RabbitMQ، Outbox و Inbox

**کد:** `src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/*`، `Hosts/CinemaTicket.Api/MessagingRegistration.cs`، `Scheduling.Infrastructure/Registration.cs`، `Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs`، `Fulfillment.Infrastructure/FulfillmentConsumer.cs` و راهنمای فاز ۳.

**مسئله و دلیل طراحی:** Outbox تغییر کسب‌وکار و پیام را در یک commit می‌نویسد؛ publisher بعداً at-least-once می‌فرستد؛ Inbox identity و local effect را با هم commit می‌کند. Contract نسخه‌دار است و identity conflict از duplicate همانی جدا می‌شود.

**جایگزین‌ها:** dual-write مستقیم، CDC، inbox بدون outbox، یا exactly-once ادعایی. هیچ‌یک، شبکه و دیتابیس را به یک تراکنش اتمیک مشترک تبدیل نمی‌کنند.

**شکست قابل بررسی:** broker در دسترس نیست، ACK publish نامعلوم است، پیام به صف نمی‌رسد، مصرف‌کننده پس از effect و پیش از ACK crash می‌کند، یا همان MessageId با fingerprint متفاوت می‌آید.

**تمرین:** RabbitMQ را در stack disposable خاموش کنید، یک پیام بسازید، API را restart کنید، broker را برگردانید و ثابت کنید همان Outbox ID منتشر و اثر consumer یک‌بار ثبت شده است.

## ۷. تاب‌آوری Payment

**کد:** `Payments.Domain/PaymentIntent.cs`، `Payments.Infrastructure/PaymentStore.cs`، `PaymentReconciliationWorker.cs`، `SimulatedGateways.cs`، `GatewayWebhook.cs`، `Payments.Application/ResolveCapturedPayment.cs`، راهنمای فاز ۴.

**مسئله و دلیل طراحی:** timeout بعد از انجام side effect نتیجهٔ Unknown دارد. stable operation ID و reconciliation از charge تکراری جلوگیری می‌کنند؛ failover به gateway دیگر مجاز نیست تا نتیجهٔ عملیات قبلی روشن شود. Circuit breaker محلی جلوی تماس پرتکرار با شبیه‌ساز مشکل‌دار را می‌گیرد.

**جایگزین‌ها:** فوری Declined دانستن timeout، failover فوری، یا اتکای کامل به webhook. هر کدام می‌تواند charge/booking متناقض بسازد یا notification را از دست بدهد.

**شکست قابل بررسی:** timeout قبل/بعد اثر، webhook تکراری یا identity conflict، open breaker، probe نیمه‌باز هم‌زمان، و shutdown هنگام probe.

**تمرین:** modeهای `timeout-after-effects` و `permanently-unavailable` را با دیتابیس disposable امتحان کنید و ledger شبیه‌ساز، تعداد operationهای gateway و نتیجهٔ reconciliation را مقایسه کنید.

## ۸. Saga و جبران

**کد:** `Fulfillment.Domain/FulfillmentProcess.cs`، `Fulfillment.Infrastructure/FulfillmentStore.cs`، `FulfillmentConsumer.cs`، `FulfillmentWorker.cs`، `Payments.Infrastructure/PaymentRefunds.cs`، `Ticketing.Infrastructure/TicketingStore.cs` و راهنمای فاز ۵.

**مسئله و دلیل طراحی:** Payment، Booking و Ticketing تراکنش مشترک ندارند. Fulfillment وضعیت فرایند را ذخیره می‌کند و مرحلهٔ بعد یا جبران را با identity پایدار اجرا می‌کند. Refund rollback پایگاه‌داده‌ای نیست؛ خودش command و نتیجهٔ پایدار دارد.

**جایگزین‌ها:** orchestration، choreography، یا تلاش برای distributed transaction. Orchestrator دید متمرکز و state اضافی می‌آورد؛ choreography coupling پیام‌ها را بیشتر می‌کند.

**شکست قابل بررسی:** payment captured ولی Booking دیر شده، ticket issuance تکرار شود، refund timeout شود، worker وسط effect متوقف شود، یا job قدیمی پس از takeover بنویسد.

**تمرین:** Booking را به‌طور کنترل‌شده در حالت رد/دیرکرد قرار دهید، مسیر refund را دنبال کنید، سپس worker را restart و اثر تکراری را بررسی کنید.

## ۹. مهندسی کارایی

**کد:** `perf/compose.yaml`، `perf/k6/common.js` و workloadها، `docs/performance/LOAD-TEST-RUNBOOK.md` و `LOAD-TEST-REPORT.md`، `BookingStore.AcquireIdempotencyClaimAsync` و `OutboxRetentionWorker.cs`.

**مسئله و دلیل طراحی:** هر workload ورودی ثابت و کنترل‌شده، VU/duration سقف‌دار، threshold و business outcome مجزا دارد. گزارش میان metric اندازه‌گیری‌شده و حدس ظرفیت فرق می‌گذارد. Replay optimization با شمارش واقعی insert و تست trigger تأیید شد؛ برای availability روی ۴۰۰ seat index حدسی اضافه نشد.

**جایگزین‌ها:** benchmark عمومی، بهینه‌سازی پیش از اندازه‌گیری، یا افزایش pool/CPU بدون پروفایل. نتایج یک host و fixture را نباید به ظرفیت production تعمیم داد.

**شکست قابل بررسی:** identities تکراری بین اجرا، seat pool ناکافی، load نامحدود، metric ترکیبی، polling پرهزینه، یا benchmarkی که Ticketing را نام می‌برد اما زمانش را نمی‌سنجد.

**تمرین:** روی دیتابیس کاملاً disposable EXPLAIN/BUFFERS و latency query backlog را برای حجم‌های مختلف بگیرید؛ تا پیش از شواهد، index یا poll interval را تغییر ندهید.

## ۱۰. مشاهده‌پذیری و بازیابی خطا

**کد:** `Hosts/CinemaTicket.Api/ObservabilityRegistration.cs`، `MessagingRegistration.cs`، `OutboxPublisher.cs`، `PaymentReconciliationWorker.cs`، `FulfillmentWorker.cs`، `perf/otel-collector.yaml` و گزارش بار فاز ۶.

**مسئله و دلیل طراحی:** telemetry اختیاری و با labelهای کنترل‌شده است؛ backlog، age، latency و pool به فهم recovery کمک می‌کنند. telemetry نباید جزئی از صحت تراکنش یا مانع durable work باشد. Publisher و workerها lease و retry را پس از restart ادامه می‌دهند.

**جایگزین‌ها:** log-only، metrics-only یا tracing کامل بدون sampling. هر سیگنال cardinality و storage هزینه دارد؛ tracing این پروژه نمونه‌برداری می‌شود.

**شکست قابل بررسی:** scrape callback exception، label پرکاردینالیتی، backlog gauge stale، یا log کردن payload/secret.

**تمرین:** collector آزمایشی را قطع کنید و workerها را ادامه دهید؛ بررسی کنید backlog به‌روزرسانی می‌شود، عملیات durable پیش می‌رود و دادهٔ حساس در metric/log نیست.

## ۱۱. Trade-off و رهبری فنی

**کد:** ADRهای ۰۰۰۱ تا ۰۰۰۵، `docs/phases/PHASE-01..06*.md`، `docs/audits/PERSISTENCE-REVIEW-001.md`، `docs/audits/AUDIT-001-RESOLUTION.md`، `KNOWN-LIMITATIONS.md` و CI.

**مسئله و دلیل طراحی:** ADR دلیل انتخاب و هزینهٔ جایگزین را ثبت می‌کند. Audit severity را به evidence گره می‌زند؛ limitation باز با وعدهٔ production پوشانده نمی‌شود. پروژه برای آموزش رفتار توزیع‌شده کوچک نگه داشته شده است.

**جایگزین‌ها:** پوشاندن ناتمامی با abstractionهای اضافی، scope creep به CRUD کامل Catalog، یا ادعای production readiness از روی تست سبز.

**شکست قابل بررسی:** اجرای migration روی DB اشتباه، پاک‌کردن Inbox بدون replay contract، تغییر قرارداد بدون نسخه، یا آغاز optimization بدون baseline.

**تمرین:** برای یک تغییر آینده ADR یک‌صفحه‌ای بنویسید: زمینه، invariant، گزینه‌ها، شواهد، پیامد، rollback و چه مدرکی تصمیم را عوض می‌کند.

## توالی اجرای آزمایش

1. ابتدا تست‌های Unit و Architecture را اجرا کنید.
2. برای PostgreSQL و RabbitMQ فقط محیط disposable و دستورات `docs/Development-Database.md` را به کار ببرید.
3. Migration، transitive NuGet Audit، Release build و تست‌های واقعی infrastructure را اجرا کنید.
4. پیش از هر benchmark، fixture و limitهای runbook را بررسی کنید.
5. نتیجه، command، تعداد تست، skip و limitation را در checkpoint ثبت کنید؛ هیچگاه نتیجهٔ محلی را به production تعمیم ندهید.

برای پرسش‌های مصاحبهٔ مبتنی بر همین کد به [راهنمای مصاحبه](INTERVIEW-GUIDE.fa.md) مراجعه کنید.
