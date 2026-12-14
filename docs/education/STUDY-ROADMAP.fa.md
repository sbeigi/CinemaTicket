<div dir="rtl" lang="fa">

# نقشهٔ مطالعهٔ <span dir="ltr">Senior / Tech Lead</span> با کد <span dir="ltr">CinemaTicket</span>

این مسیر از رفتارهای واقعی مخزن شروع می‌کند. ترتیب پیشنهادی عمداً از مرزهای مدل به سمت تراکنش، پیام، بازیابی، مشاهده‌پذیری و تصمیم‌های رهبری می‌رود. برای هر بخش، اول فایل‌های مشخص‌شده را بخوانید، سپس تست‌ها و گزارش فاز مربوط را دنبال کنید. راهنماهای فاز ۱ تا ۶ جزئیات تکمیلی دارند و در این سند تکرار نشده‌اند.

## ۱. <span dir="ltr">DDD</span> و <span dir="ltr">Modular Monolith</span>

**کد:** <span dir="ltr">`docs/adr/ADR-0001-modular-monolith.md`</span>، <span dir="ltr">`ADR-0005-catalog-aggregate-boundaries.md`</span>، <span dir="ltr">`src/Modules/*/*Domain`</span>، <span dir="ltr">`src/Modules/Catalog/Catalog.Domain/Auditoriums/Auditorium.cs`</span>، <span dir="ltr">`tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs`</span> و <span dir="ltr">`CompiledDependencyTests.cs`</span>.

**مسئله و دلیل طراحی:** <span dir="ltr">Domain</span> هر ماژول قواعدی را نگه می‌دارد که فقط همان ماژول مالک آن است. <span dir="ltr">Scheduling snapshot</span> سالن را می‌سازد؛ <span dir="ltr">Booking</span> موجودی رزروپذیر خودش را دارد. یک <span dir="ltr">deployable</span> ساده اجازه می‌دهد مرزها و قراردادها تمرین شوند بدون هزینهٔ عملیاتی چند سرویس.

**جایگزین‌ها:** لایهٔ یکپارچهٔ مشترک، <span dir="ltr">microservice</span> برای هر ماژول، یا یک دیتابیس/مدل مشترک. هر کدام هزینهٔ تغییر، استقرار و سازگاری متفاوتی دارد.

**شکست قابل بررسی:** ارجاع <span dir="ltr">Infrastructure</span> ماژول دیگر، <span dir="ltr">FK</span> بین <span dir="ltr">schema</span>ها، انتشار <span dir="ltr">Entity</span> داخلی در قرارداد یا بارگیری ناقص <span dir="ltr">aggregate</span> می‌تواند مرز را دور بزند.

**تمرین:** در <span dir="ltr">ArchitectureTests</span> یک <span dir="ltr">edge</span> نامجاز به صورت کنترل‌شده معرفی کنید، تست مرز را اجرا کنید، سپس <span dir="ltr">edge</span> را حذف کنید. بعد توضیح دهید چرا <span dir="ltr">`Auditorium.Revision`</span> با <span dir="ltr">`LayoutVersion`</span> هدف متفاوت دارد.

## ۲. <span dir="ltr">CQRS</span> و <span dir="ltr">application pipeline</span>

**کد:** <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Application/Cqrs/*`</span>، <span dir="ltr">`DependencyInjection.cs`</span>، <span dir="ltr">`docs/adr/ADR-0004-application-dispatcher.md`</span>، <span dir="ltr">`Booking.Application/BookingContracts.cs`</span>، <span dir="ltr">`Payments.Application/PaymentRequests.cs`</span>، و <span dir="ltr">`tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs`</span>.

**مسئله و دلیل طراحی:** <span dir="ltr">Command</span> و <span dir="ltr">Query</span> قراردادهای جدا و <span dir="ltr">handler</span>های <span dir="ltr">scoped</span> دارند؛ <span dir="ltr">pipeline</span> ترتیب <span dir="ltr">logging</span>، <span dir="ltr">timing</span> و <span dir="ltr">validation</span> را هماهنگ می‌کند. این جداسازی درون برنامه است و به معنی <span dir="ltr">Event Sourcing</span> یا دیتابیس مجزا نیست.

**جایگزین‌ها:** فراخوانی مستقیم سرویس‌ها، <span dir="ltr">mediator</span> آماده، یا <span dir="ltr">pipeline</span>های مستقل برای هر <span dir="ltr">endpoint</span>. انتخاب فعلی <span dir="ltr">dependency</span> کم و نقاط آموزشی قابل مشاهده دارد اما بخشی از قابلیت‌ها را خود پروژه نگه‌داری می‌کند.

**شکست قابل بررسی:** ثبت دو <span dir="ltr">handler</span> برای یک قرارداد، <span dir="ltr">resolve</span> کردن <span dir="ltr">dispatcher</span> از <span dir="ltr">singleton</span>، نادیده‌گرفتن <span dir="ltr">cancellation</span> یا تبدیل خطای مورد انتظار به <span dir="ltr">exception</span>.

**تمرین:** <span dir="ltr">command</span> تستی با <span dir="ltr">validator</span> و دو <span dir="ltr">behavior</span> بسازید؛ ترتیب اجرا و <span dir="ltr">cancellation</span> را در تست بررسی کنید و سرویس را در یک <span dir="ltr">scope</span> تازه <span dir="ltr">resolve</span> کنید.

## ۳. <span dir="ltr">EF Core</span> و <span dir="ltr">PostgreSQL</span> پیشرفته

**کد:** <span dir="ltr">`Catalog.Infrastructure/CatalogDbContext.cs`</span> و <span dir="ltr">`Persistence/Configurations/*`</span>، نمونه‌برداری از <span dir="ltr">`BookingDbContext.cs`</span> و <span dir="ltr">`PaymentsDbContext.cs`</span>، <span dir="ltr">migration</span> و <span dir="ltr">snapshot</span>های شش ماژول، <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs`</span>.

**مسئله و دلیل طراحی:** هر ماژول <span dir="ltr">schema</span>، <span dir="ltr">context</span> و <span dir="ltr">migration</span> خودش را دارد. نگاشت‌ها صریح‌اند و قیود مهم در <span dir="ltr">PostgreSQL</span> نیز اعمال می‌شوند. <span dir="ltr">SQL</span>های <span dir="ltr">claim/lock</span> در مسیرهای رقابتی به جای اتکا به رفتار ضمنی <span dir="ltr">ORM</span> صریح‌اند.

**جایگزین‌ها:** <span dir="ltr">schema</span> مشترک، <span dir="ltr">`EnsureCreated`</span>، نگاشت‌های <span dir="ltr">convention-only</span>، یا <span dir="ltr">ORM/SQL</span> دست‌نویس کامل. <span dir="ltr">migration</span>ها برای تکامل <span dir="ltr">schema</span> قابل تکرارند؛ <span dir="ltr">`EnsureCreated`</span> چرخهٔ <span dir="ltr">migration</span> را دور می‌زند.

**شکست قابل بررسی:** <span dir="ltr">snapshot</span> قدیمی، اختلاف مدل و <span dir="ltr">migration</span>، <span dir="ltr">query</span> روی دادهٔ <span dir="ltr">stale</span>، قید یکتا یا <span dir="ltr">ordering</span> ناقص، و <span dir="ltr">materialization</span> با <span dir="ltr">constructor</span> ناسازگار.

**تمرین:** <span dir="ltr">migration history</span> هر <span dir="ltr">context</span> را روی پایگاه‌دادهٔ <span dir="ltr">disposable</span> از صفر بسازید، مدل را دوباره بررسی کنید و <span dir="ltr">`has-pending-model-changes`</span> را برای هر شش ماژول اجرا کنید.

## ۴. تراکنش‌ها و هم‌زمانی

**کد:** <span dir="ltr">`Booking.Infrastructure/BookingStore.cs`</span>، <span dir="ltr">`BookingExpirationWorker.cs`</span>، <span dir="ltr">`Catalog.Domain/Auditoriums/Auditorium.cs`</span>، <span dir="ltr">`tests/CinemaTicket.IntegrationTests/AuditoriumConcurrencyTests.cs`</span> و <span dir="ltr">`docs/education/PHASE-01-BOOKING.fa.md`</span>.

**مسئله و دلیل طراحی:** رزرو چند صندلی باید یک‌جا موفق یا <span dir="ltr">rollback</span> شود. قفل با ترتیب پایدار، <span dir="ltr">UPDATE</span> شرطی و بررسی تعداد ردیف‌ها تصمیم را به <span dir="ltr">write</span> متصل می‌کند. <span dir="ltr">Revision</span> سالن نمونهٔ <span dir="ltr">concurrency token aggregate</span> است؛ موجودی <span dir="ltr">Booking</span> برای رقابت صندلی از مالکیت خود ردیف استفاده می‌کند.

**جایگزین‌ها:** <span dir="ltr">optimistic retry</span>، <span dir="ltr">pessimistic locking</span>، <span dir="ltr">Serializable</span>، یا <span dir="ltr">compare-and-swap</span>. هر روش در <span dir="ltr">contention</span>، <span dir="ltr">deadlock</span> و <span dir="ltr">retry</span> هزینهٔ متفاوتی دارد.

**شکست قابل بررسی:** دو موفقیت برای یک صندلی، <span dir="ltr">deadlock</span> در ترتیب معکوس، <span dir="ltr">partial commit</span>، آزادسازی صندلی رزرو دیگر، یا تصمیم زمانی مبتنی بر زمان شروع <span dir="ltr">transaction</span> پس از انتظار روی <span dir="ltr">lock</span>.

**تمرین:** یک تست واقعی <span dir="ltr">PostgreSQL</span> با دو <span dir="ltr">DbContext</span> بنویسید که به‌طور هم‌زمان همان <span dir="ltr">seat</span> را رزرو می‌کنند؛ دقیقاً یک موفقیت و یک <span dir="ltr">conflict</span> و <span dir="ltr">rollback</span> کامل بازنده را اثبات کنید.

## ۵. <span dir="ltr">Durable idempotency</span>

**کد:** <span dir="ltr">`Booking.Infrastructure/BookingStore.cs`</span> و <span dir="ltr">`BookingDbContext.cs`</span>، <span dir="ltr">migration</span> <span dir="ltr">`DurableReservationIdempotency`</span>، <span dir="ltr">`tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs`</span> (نام دقیق تست را با <span dir="ltr">`rg --files tests`</span> بیابید)، <span dir="ltr">`docs/education/PHASE-02-IDEMPOTENCY.fa.md`</span>.

**مسئله و دلیل طراحی:** <span dir="ltr">retry</span> همان درخواست پس از <span dir="ltr">timeout</span> باید نتیجهٔ اولیه را بدهد. کلید، <span dir="ltr">actor/endpoint</span> و <span dir="ltr">fingerprint</span> درخواست، <span dir="ltr">claim</span> یکتا و <span dir="ltr">snapshot</span> پاسخ در تراکنش با رزرو و رویداد ذخیره می‌شوند. پاسخ <span dir="ltr">replay</span> از <span dir="ltr">read state</span> جاری رزرو مستقل است.

**جایگزین‌ها:** <span dir="ltr">cache</span> کوتاه‌مدت، قفل توزیع‌شده، یا تکرار آزاد عملیات. <span dir="ltr">cache</span> به‌تنهایی دوام، اتمیک بودن با <span dir="ltr">business write</span> یا نتیجهٔ <span dir="ltr">commit</span> نامعلوم را پوشش نمی‌دهد.

**شکست قابل بررسی:** دو <span dir="ltr">claim</span> اولیهٔ هم‌زمان، <span dir="ltr">reuse</span> کلید با <span dir="ltr">payload</span> متفاوت، <span dir="ltr">duplicate insert</span> در <span dir="ltr">replay</span>، انقضای زودهنگام، یا <span dir="ltr">retry</span> کور پس از قطع <span dir="ltr">ACK commit</span>.

**تمرین:** درخواست را پس از <span dir="ltr">commit</span> ولی قبل از پاسخ از دید <span dir="ltr">client</span> قطع کنید؛ همان کلید را دوباره بفرستید و پاسخ ذخیره‌شده را با <span dir="ltr">status</span> جاری رزرو مقایسه کنید.

## ۶. <span dir="ltr">RabbitMQ</span>، <span dir="ltr">Outbox</span> و <span dir="ltr">Inbox</span>

**کد:** <span dir="ltr">`src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/*`</span>، <span dir="ltr">`Hosts/CinemaTicket.Api/MessagingRegistration.cs`</span>، <span dir="ltr">`Scheduling.Infrastructure/Registration.cs`</span>، <span dir="ltr">`Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs`</span>، <span dir="ltr">`Fulfillment.Infrastructure/FulfillmentConsumer.cs`</span> و راهنمای فاز ۳.

**مسئله و دلیل طراحی:** <span dir="ltr">Outbox</span> تغییر کسب‌وکار و پیام را در یک <span dir="ltr">commit</span> می‌نویسد؛ <span dir="ltr">publisher</span> بعداً <span dir="ltr">at-least-once</span> می‌فرستد؛ <span dir="ltr">Inbox identity</span> و <span dir="ltr">local effect</span> را با هم <span dir="ltr">commit</span> می‌کند. <span dir="ltr">Contract</span> نسخه‌دار است و <span dir="ltr">identity conflict</span> از <span dir="ltr">duplicate</span> همانی جدا می‌شود.

**جایگزین‌ها:** <span dir="ltr">dual-write</span> مستقیم، <span dir="ltr">CDC</span>، <span dir="ltr">inbox</span> بدون <span dir="ltr">outbox</span>، یا <span dir="ltr">exactly-once</span> ادعایی. هیچ‌یک، شبکه و دیتابیس را به یک تراکنش اتمیک مشترک تبدیل نمی‌کنند.

**شکست قابل بررسی:** <span dir="ltr">broker</span> در دسترس نیست، <span dir="ltr">ACK publish</span> نامعلوم است، پیام به صف نمی‌رسد، مصرف‌کننده پس از <span dir="ltr">effect</span> و پیش از <span dir="ltr">ACK crash</span> می‌کند، یا همان <span dir="ltr">MessageId</span> با <span dir="ltr">fingerprint</span> متفاوت می‌آید.

**تمرین:** <span dir="ltr">RabbitMQ</span> را در <span dir="ltr">stack disposable</span> خاموش کنید، یک پیام بسازید، <span dir="ltr">API</span> را <span dir="ltr">restart</span> کنید، <span dir="ltr">broker</span> را برگردانید و ثابت کنید همان <span dir="ltr">Outbox ID</span> منتشر و اثر <span dir="ltr">consumer</span> یک‌بار ثبت شده است.

## ۷. تاب‌آوری <span dir="ltr">Payment</span>

**کد:** <span dir="ltr">`Payments.Domain/PaymentIntent.cs`</span>، <span dir="ltr">`Payments.Infrastructure/PaymentStore.cs`</span>، <span dir="ltr">`PaymentReconciliationWorker.cs`</span>، <span dir="ltr">`SimulatedGateways.cs`</span>، <span dir="ltr">`GatewayWebhook.cs`</span>، <span dir="ltr">`Payments.Application/ResolveCapturedPayment.cs`</span>، راهنمای فاز ۴.

**مسئله و دلیل طراحی:** <span dir="ltr">timeout</span> بعد از انجام <span dir="ltr">side effect</span> نتیجهٔ <span dir="ltr">Unknown</span> دارد. <span dir="ltr">stable operation ID</span> و <span dir="ltr">reconciliation</span> از <span dir="ltr">charge</span> تکراری جلوگیری می‌کنند؛ <span dir="ltr">failover</span> به <span dir="ltr">gateway</span> دیگر مجاز نیست تا نتیجهٔ عملیات قبلی روشن شود. <span dir="ltr">Circuit breaker</span> محلی جلوی تماس پرتکرار با شبیه‌ساز مشکل‌دار را می‌گیرد.

**جایگزین‌ها:** فوری <span dir="ltr">Declined</span> دانستن <span dir="ltr">timeout</span>، <span dir="ltr">failover</span> فوری، یا اتکای کامل به <span dir="ltr">webhook</span>. هر کدام می‌تواند <span dir="ltr">charge/booking</span> متناقض بسازد یا <span dir="ltr">notification</span> را از دست بدهد.

**شکست قابل بررسی:** <span dir="ltr">timeout</span> قبل/بعد اثر، <span dir="ltr">webhook</span> تکراری یا <span dir="ltr">identity conflict</span>، <span dir="ltr">open breaker</span>، <span dir="ltr">probe</span> نیمه‌باز هم‌زمان، و <span dir="ltr">shutdown</span> هنگام <span dir="ltr">probe</span>.

**تمرین:** <span dir="ltr">mode</span>های <span dir="ltr">`timeout-after-effects`</span> و <span dir="ltr">`permanently-unavailable`</span> را با دیتابیس <span dir="ltr">disposable</span> امتحان کنید و <span dir="ltr">ledger</span> شبیه‌ساز، تعداد <span dir="ltr">operation</span>های <span dir="ltr">gateway</span> و نتیجهٔ <span dir="ltr">reconciliation</span> را مقایسه کنید.

## ۸. <span dir="ltr">Saga</span> و جبران

**کد:** <span dir="ltr">`Fulfillment.Domain/FulfillmentProcess.cs`</span>، <span dir="ltr">`Fulfillment.Infrastructure/FulfillmentStore.cs`</span>، <span dir="ltr">`FulfillmentConsumer.cs`</span>، <span dir="ltr">`FulfillmentWorker.cs`</span>، <span dir="ltr">`Payments.Infrastructure/PaymentRefunds.cs`</span>، <span dir="ltr">`Ticketing.Infrastructure/TicketingStore.cs`</span> و راهنمای فاز ۵.

**مسئله و دلیل طراحی:** <span dir="ltr">Payment</span>، <span dir="ltr">Booking</span> و <span dir="ltr">Ticketing</span> تراکنش مشترک ندارند. <span dir="ltr">Fulfillment</span> وضعیت فرایند را ذخیره می‌کند و مرحلهٔ بعد یا جبران را با <span dir="ltr">identity</span> پایدار اجرا می‌کند. <span dir="ltr">Refund rollback</span> پایگاه‌داده‌ای نیست؛ خودش <span dir="ltr">command</span> و نتیجهٔ پایدار دارد.

**جایگزین‌ها:** <span dir="ltr">orchestration</span>، <span dir="ltr">choreography</span>، یا تلاش برای <span dir="ltr">distributed transaction</span>. <span dir="ltr">Orchestrator</span> دید متمرکز و <span dir="ltr">state</span> اضافی می‌آورد؛ <span dir="ltr">choreography coupling</span> پیام‌ها را بیشتر می‌کند.

**شکست قابل بررسی:** <span dir="ltr">payment captured</span> ولی <span dir="ltr">Booking</span> دیر شده، <span dir="ltr">ticket issuance</span> تکرار شود، <span dir="ltr">refund timeout</span> شود، <span dir="ltr">worker</span> وسط <span dir="ltr">effect</span> متوقف شود، یا <span dir="ltr">job</span> قدیمی پس از <span dir="ltr">takeover</span> بنویسد.

**تمرین:** <span dir="ltr">Booking</span> را به‌طور کنترل‌شده در حالت رد/دیرکرد قرار دهید، مسیر <span dir="ltr">refund</span> را دنبال کنید، سپس <span dir="ltr">worker</span> را <span dir="ltr">restart</span> و اثر تکراری را بررسی کنید.

## ۹. مهندسی کارایی

**کد:** <span dir="ltr">`perf/compose.yaml`</span>، <span dir="ltr">`perf/k6/common.js`</span> و <span dir="ltr">workload</span>ها، <span dir="ltr">`docs/performance/LOAD-TEST-RUNBOOK.md`</span> و <span dir="ltr">`LOAD-TEST-REPORT.md`</span>، <span dir="ltr">`BookingStore.AcquireIdempotencyClaimAsync`</span> و <span dir="ltr">`OutboxRetentionWorker.cs`</span>.

**مسئله و دلیل طراحی:** هر <span dir="ltr">workload</span> ورودی ثابت و کنترل‌شده، <span dir="ltr">VU/duration</span> سقف‌دار، <span dir="ltr">threshold</span> و <span dir="ltr">business outcome</span> مجزا دارد. گزارش میان <span dir="ltr">metric</span> اندازه‌گیری‌شده و حدس ظرفیت فرق می‌گذارد. <span dir="ltr">Replay optimization</span> با شمارش واقعی <span dir="ltr">insert</span> و تست <span dir="ltr">trigger</span> تأیید شد؛ برای <span dir="ltr">availability</span> روی ۴۰۰ <span dir="ltr">seat index</span> حدسی اضافه نشد.

**جایگزین‌ها:** <span dir="ltr">benchmark</span> عمومی، بهینه‌سازی پیش از اندازه‌گیری، یا افزایش <span dir="ltr">pool/CPU</span> بدون پروفایل. نتایج یک <span dir="ltr">host</span> و <span dir="ltr">fixture</span> را نباید به ظرفیت <span dir="ltr">production</span> تعمیم داد.

**شکست قابل بررسی:** <span dir="ltr">identities</span> تکراری بین اجرا، <span dir="ltr">seat pool</span> ناکافی، <span dir="ltr">load</span> نامحدود، <span dir="ltr">metric</span> ترکیبی، <span dir="ltr">polling</span> پرهزینه، یا <span dir="ltr">benchmark</span>ی که <span dir="ltr">Ticketing</span> را نام می‌برد اما زمانش را نمی‌سنجد.

**تمرین:** روی دیتابیس کاملاً <span dir="ltr">disposable EXPLAIN/BUFFERS</span> و <span dir="ltr">latency query backlog</span> را برای حجم‌های مختلف بگیرید؛ تا پیش از شواهد، <span dir="ltr">index</span> یا <span dir="ltr">poll interval</span> را تغییر ندهید.

## ۱۰. مشاهده‌پذیری و بازیابی خطا

**کد:** <span dir="ltr">`Hosts/CinemaTicket.Api/ObservabilityRegistration.cs`</span>، <span dir="ltr">`MessagingRegistration.cs`</span>، <span dir="ltr">`OutboxPublisher.cs`</span>، <span dir="ltr">`PaymentReconciliationWorker.cs`</span>، <span dir="ltr">`FulfillmentWorker.cs`</span>، <span dir="ltr">`perf/otel-collector.yaml`</span> و گزارش بار فاز ۶.

**مسئله و دلیل طراحی:** <span dir="ltr">telemetry</span> اختیاری و با <span dir="ltr">label</span>های کنترل‌شده است؛ <span dir="ltr">backlog</span>، <span dir="ltr">age</span>، <span dir="ltr">latency</span> و <span dir="ltr">pool</span> به فهم <span dir="ltr">recovery</span> کمک می‌کنند. <span dir="ltr">telemetry</span> نباید جزئی از صحت تراکنش یا مانع <span dir="ltr">durable work</span> باشد. <span dir="ltr">Publisher</span> و <span dir="ltr">worker</span>ها <span dir="ltr">lease</span> و <span dir="ltr">retry</span> را پس از <span dir="ltr">restart</span> ادامه می‌دهند.

**جایگزین‌ها:** <span dir="ltr">log-only</span>، <span dir="ltr">metrics-only</span> یا <span dir="ltr">tracing</span> کامل بدون <span dir="ltr">sampling</span>. هر سیگنال <span dir="ltr">cardinality</span> و <span dir="ltr">storage</span> هزینه دارد؛ <span dir="ltr">tracing</span> این پروژه نمونه‌برداری می‌شود.

**شکست قابل بررسی:** <span dir="ltr">scrape callback exception</span>، <span dir="ltr">label</span> پرکاردینالیتی، <span dir="ltr">backlog gauge stale</span>، یا <span dir="ltr">log</span> کردن <span dir="ltr">payload/secret</span>.

**تمرین:** <span dir="ltr">collector</span> آزمایشی را قطع کنید و <span dir="ltr">worker</span>ها را ادامه دهید؛ بررسی کنید <span dir="ltr">backlog</span> به‌روزرسانی می‌شود، عملیات <span dir="ltr">durable</span> پیش می‌رود و دادهٔ حساس در <span dir="ltr">metric/log</span> نیست.

## ۱۱. <span dir="ltr">Trade-off</span> و رهبری فنی

**کد:** <span dir="ltr">ADR</span>های ۰۰۰۱ تا ۰۰۰۵، <span dir="ltr">`docs/phases/PHASE-01..06*.md`</span>، <span dir="ltr">`docs/audits/PERSISTENCE-REVIEW-001.md`</span>، <span dir="ltr">`docs/audits/AUDIT-001-RESOLUTION.md`</span>، <span dir="ltr">`KNOWN-LIMITATIONS.md`</span> و <span dir="ltr">CI</span>.

**مسئله و دلیل طراحی:** <span dir="ltr">ADR</span> دلیل انتخاب و هزینهٔ جایگزین را ثبت می‌کند. <span dir="ltr">Audit severity</span> را به <span dir="ltr">evidence</span> گره می‌زند؛ <span dir="ltr">limitation</span> باز با وعدهٔ <span dir="ltr">production</span> پوشانده نمی‌شود. پروژه برای آموزش رفتار توزیع‌شده کوچک نگه داشته شده است.

**جایگزین‌ها:** پوشاندن ناتمامی با <span dir="ltr">abstraction</span>های اضافی، <span dir="ltr">scope creep</span> به <span dir="ltr">CRUD</span> کامل <span dir="ltr">Catalog</span>، یا ادعای <span dir="ltr">production readiness</span> از روی تست سبز.

**شکست قابل بررسی:** اجرای <span dir="ltr">migration</span> روی <span dir="ltr">DB</span> اشتباه، پاک‌کردن <span dir="ltr">Inbox</span> بدون <span dir="ltr">replay contract</span>، تغییر قرارداد بدون نسخه، یا آغاز <span dir="ltr">optimization</span> بدون <span dir="ltr">baseline</span>.

**تمرین:** برای یک تغییر آینده <span dir="ltr">ADR</span> یک‌صفحه‌ای بنویسید: زمینه، <span dir="ltr">invariant</span>، گزینه‌ها، شواهد، پیامد، <span dir="ltr">rollback</span> و چه مدرکی تصمیم را عوض می‌کند.

## توالی اجرای آزمایش

1. ابتدا تست‌های <span dir="ltr">Unit</span> و <span dir="ltr">Architecture</span> را اجرا کنید.
2. برای <span dir="ltr">PostgreSQL</span> و <span dir="ltr">RabbitMQ</span> فقط محیط <span dir="ltr">disposable</span> و دستورات <span dir="ltr">`docs/Development-Database.md`</span> را به کار ببرید.
3. <span dir="ltr">Migration</span>، <span dir="ltr">transitive NuGet Audit</span>، <span dir="ltr">Release build</span> و تست‌های واقعی <span dir="ltr">infrastructure</span> را اجرا کنید.
4. پیش از هر <span dir="ltr">benchmark</span>، <span dir="ltr">fixture</span> و <span dir="ltr">limit</span>های <span dir="ltr">runbook</span> را بررسی کنید.
5. نتیجه، <span dir="ltr">command</span>، تعداد تست، <span dir="ltr">skip</span> و <span dir="ltr">limitation</span> را در <span dir="ltr">checkpoint</span> ثبت کنید؛ هیچگاه نتیجهٔ محلی را به <span dir="ltr">production</span> تعمیم ندهید.

برای پرسش‌های مصاحبهٔ مبتنی بر همین کد به [راهنمای مصاحبه](INTERVIEW-GUIDE.fa.md) مراجعه کنید.

</div>
