<div dir="rtl" lang="fa">

# بانک پرسش مصاحبهٔ <span dir="ltr">Senior / Tech Lead / Architect</span>

پاسخ‌ها بر اساس پیاده‌سازی فعلی <span dir="ltr">CinemaTicket</span> هستند. هر سؤال به کد اشاره دارد تا پاسخ از توضیح عمومی جدا بماند. جزئیات طولانی هر موضوع در [نقشهٔ مطالعه](STUDY-ROADMAP.fa.md) و راهنماهای فاز ۱ تا ۶ است.

## <span dir="ltr">Senior Engineer</span>

### <span dir="ltr">DDD</span> و مرز ماژول

**سؤال: چرا <span dir="ltr">Booking</span> موجودی صندلی خودش را دارد، درحالی‌که <span dir="ltr">Catalog</span> هم <span dir="ltr">Seat</span> دارد؟**

**پاسخ:** <span dir="ltr">Catalog</span> مالک چیدمان فیزیکی سالن است؛ <span dir="ltr">Scheduling snapshot</span> صندلی‌های فعال را برای یک <span dir="ltr">screening</span> ثبت می‌کند؛ <span dir="ltr">Booking</span> موجودی رزروپذیر و مالک فعلی هر صندلی را در <span dir="ltr">schema</span> خودش نگه می‌دارد. این داده‌ها معنا و <span dir="ltr">lifecycle</span> متفاوت دارند. ارتباط با شناسه و <span dir="ltr">contract</span> انجام می‌شود، نه <span dir="ltr">FK</span> بین ماژول‌ها. مسیرها: <span dir="ltr">`Catalog.Domain/Auditoriums/Auditorium.cs`</span>، <span dir="ltr">`Scheduling.Infrastructure/SchedulingDbContext.cs`</span> و <span dir="ltr">`Booking.Infrastructure/BookingDbContext.cs`</span>.

**سؤال: <span dir="ltr">DDD aggregate</span> چه چیزی را تضمین می‌کند و چه چیزی را نه؟**

**پاسخ:** <span dir="ltr">Aggregate</span> مرز <span dir="ltr">invariant</span>های هم‌زمان داخل مدل دامنه است؛ دیتابیس <span dir="ltr">transaction</span> و <span dir="ltr">concurrency policy</span> باید تغییرات پایدار را نیز درست اعمال کنند. <span dir="ltr">`Auditorium.Revision`</span> <span dir="ltr">stale aggregate write</span> را کشف می‌کند. صندلی‌های <span dir="ltr">Booking</span> در <span dir="ltr">transaction</span> خودش با <span dir="ltr">lock</span>، <span dir="ltr">conditional update</span> و <span dir="ltr">ownership predicate</span> محافظت می‌شوند؛ یک <span dir="ltr">aggregate</span> بزرگ مشترک بین ماژول‌ها وجود ندارد.

### تراکنش و هم‌زمانی <span dir="ltr">PostgreSQL</span>

**سؤال: چرا <span dir="ltr">availability read</span> تضمین رزرو نیست؟**

**پاسخ:** <span dir="ltr">Read</span> ممکن است قبل از <span dir="ltr">commit</span> درخواست رقیب انجام شود. تصمیم نهایی در <span dir="ltr">`BookingStore`</span> با <span dir="ltr">lock</span>های مرتب، شرط وضعیت/مالک و شمارش ردیف‌های تغییرکرده گرفته می‌شود. <span dir="ltr">Conflict</span> نتیجهٔ مورد انتظار است؛ <span dir="ltr">read</span> قبلی فقط مشاهدهٔ لحظه‌ای بود.

**سؤال: چرا <span dir="ltr">`clock_timestamp()`</span> در بعضی تصمیم‌ها لازم است؟**

**پاسخ:** <span dir="ltr">`now()`</span> زمان شروع <span dir="ltr">transaction</span> است. اگر تراکنش پس از آن منتظر <span dir="ltr">lock</span> بماند، زمان جاری را نشان نمی‌دهد. برای <span dir="ltr">deadline</span>ای که پس از <span dir="ltr">lock</span> ارزیابی می‌شود، زمان دیواری در نقطهٔ تصمیم مورد نیاز است. کد انقضا را در <span dir="ltr">`BookingStore.cs`</span> دنبال کنید.

**سؤال: <span dir="ltr">`SKIP LOCKED`</span> چه تضمینی ندارد؟**

**پاسخ:** برای چند <span dir="ltr">worker</span> اجازه می‌دهد ردیف‌های متفاوت را <span dir="ltr">claim</span> کنند و پشت هم قفل نشوند؛ ترتیب سراسری، <span dir="ltr">fairness</span> و عدم تکرار کل فرایند را تضمین نمی‌کند. <span dir="ltr">Lease</span>، <span dir="ltr">fence</span> و <span dir="ltr">idempotent effect</span> بخش‌های مکمل‌اند. در <span dir="ltr">`PostgresOutbox.cs`</span> <span dir="ltr">claim SQL</span> را ببینید.

### <span dir="ltr">Idempotency</span>، پیام و پرداخت

**سؤال: <span dir="ltr">idempotency key</span> را چطور به‌صورت <span dir="ltr">durable</span> پیاده می‌کنید؟**

**پاسخ:** با هویت درخواست، <span dir="ltr">fingerprint</span>، <span dir="ltr">unique constraint</span>، <span dir="ltr">claim</span> و پاسخ موفق ذخیره‌شده در یک <span dir="ltr">transaction</span> با تغییرات کسب‌وکار. <span dir="ltr">Replay</span> پاسخ قبلی را می‌دهد و <span dir="ltr">read state</span> جاری را جای آن نمی‌گذارد. برای <span dir="ltr">claim</span> اولیهٔ هم‌زمان، خود <span dir="ltr">constraint</span> رقابت را <span dir="ltr">serialize</span> می‌کند.

**سؤال: <span dir="ltr">Outbox</span> دقیقاً چه تضمینی دارد؟**

**پاسخ:** <span dir="ltr">business write</span> و پیام خروجی با هم <span dir="ltr">commit</span> می‌شوند تا <span dir="ltr">dual-write</span> جاافتاده نماند. <span dir="ltr">Publish</span> بعداً و خارج <span dir="ltr">transaction</span> انجام می‌شود؛ <span dir="ltr">ACK</span> نامعلوم می‌تواند <span dir="ltr">duplicate</span> بسازد. پس نتیجه <span dir="ltr">at-least-once</span> است. <span dir="ltr">Inbox</span> هویت پیام و اثر محلی را اتمیک ثبت می‌کند.

**سؤال: <span dir="ltr">Payment timeout</span> چه معنایی دارد؟**

**پاسخ:** ممکن است <span dir="ltr">provider</span> اثر را اعمال کرده باشد و پاسخ گم شده باشد؛ بنابراین نتیجه <span dir="ltr">Unknown</span> است. سیستم با <span dir="ltr">stable operation ID</span> همان عملیات را <span dir="ltr">reconcile</span> می‌کند، نه اینکه <span dir="ltr">charge</span> جدید یا <span dir="ltr">failover</span> کور انجام دهد. در آزمایش <span dir="ltr">`timeout-after-effects`</span> را بررسی کنید.

### <span dir="ltr">Saga</span> و <span dir="ltr">Ticketing</span>

**سؤال: چرا <span dir="ltr">refund</span> را <span dir="ltr">compensation</span> می‌گوییم؟**

**پاسخ:** <span dir="ltr">Payment</span> و <span dir="ltr">Booking</span> قبلاً در <span dir="ltr">transaction</span>های جدا <span dir="ltr">commit</span> شده‌اند؛ <span dir="ltr">refund</span> آن‌ها را <span dir="ltr">rollback</span> نمی‌کند، بلکه یک اقدام <span dir="ltr">business</span> جدید با <span dir="ltr">identity</span> و <span dir="ltr">lifecycle</span> پایدار است. <span dir="ltr">Fulfillment</span> وضعیت <span dir="ltr">process</span> را نگه می‌دارد و <span dir="ltr">Ticketing</span> یا <span dir="ltr">refund</span> را بر اساس وضعیت اجرا می‌کند.

**سؤال: آیا <span dir="ltr">k6 latency</span> نتیجهٔ <span dir="ltr">Ticketing</span> را شامل می‌شود؟**

**پاسخ:** خیر. <span dir="ltr">`payment-ticket.js`</span> تا <span dir="ltr">Captured</span> و <span dir="ltr">Booking Confirmed</span> صبر می‌کند و زمان را همان‌جا ثبت می‌کند. <span dir="ltr">Issuance</span> و تطبیق <span dir="ltr">seat</span>ها پس از <span dir="ltr">workload</span> با <span dir="ltr">query</span> بررسی شده‌اند، بدون اندازه‌گیری زمان <span dir="ltr">Ticketing</span>.

## <span dir="ltr">Tech Lead</span>

### سیاست معماری و تیم

**سؤال: چطور جلوی وابستگی دوری بین ماژول‌ها را می‌گیرید؟**

**پاسخ:** <span dir="ltr">Application/Infrastructure</span> مصرف‌کننده به <span dir="ltr">contract</span> عمومی وابسته می‌شود، نه <span dir="ltr">implementation</span> یا <span dir="ltr">schema</span> ماژول دیگر. <span dir="ltr">ArchitectureTests</span> هم <span dir="ltr">csproj graph</span> و هم <span dir="ltr">assembly references</span> را بررسی می‌کنند. این پوشش <span dir="ltr">static</span> است و جای <span dir="ltr">integration test</span> و <span dir="ltr">code review</span> را نمی‌گیرد.

**سؤال: چه زمانی باید <span dir="ltr">Catalog</span> را بیشتر توسعه داد؟**

**پاسخ:** فقط وقتی <span dir="ltr">vertical slice</span> موردنیاز واقعا به یک قابلیت حداقلی نیاز داشته باشد. اولویت <span dir="ltr">repository Booking</span>، <span dir="ltr">Payments</span> و <span dir="ltr">consistency</span> است؛ گسترش <span dir="ltr">CRUD</span> کامل <span dir="ltr">Catalog scope</span> را زیاد می‌کند ولی ارزش آموزشی فعلی را کم.

**سؤال: چگونه مشخص می‌کنید که <span dir="ltr">performance optimization</span> موجه است؟**

**پاسخ:** <span dir="ltr">workload</span> قابل تکرار، <span dir="ltr">fixture</span> و <span dir="ltr">resource limit</span> ثابت، <span dir="ltr">metric</span> مربوط به <span dir="ltr">bottleneck</span> و پیش/پس مقایسه لازم است. <span dir="ltr">Replay insert amplifier</span> با شمارش <span dir="ltr">tuple</span> و <span dir="ltr">trigger regression</span> اثبات شد. <span dir="ltr">availability scan</span> روی ۴۰۰ <span dir="ltr">seat</span> در ۰٫۴۷۹<span dir="ltr">ms</span> به تنهایی دلیل <span dir="ltr">index</span> نیست. هزینهٔ <span dir="ltr">backlog query</span> در جدول بزرگ هنوز اندازه‌گیری نشده.

### بازیابی و عملیات

**سؤال: <span dir="ltr">lease</span> به تنهایی چه مشکلی دارد؟**

**پاسخ:** <span dir="ltr">worker</span> متوقف‌شده ممکن است پس از <span dir="ltr">expiry</span> دوباره ادامه دهد. <span dir="ltr">Lease takeover</span> تک‌اجرایی را تضمین نمی‌کند. <span dir="ltr">Fence</span> صعودی در <span dir="ltr">predicate write</span> مانع ثبت نتیجه توسط <span dir="ltr">owner</span> قدیمی می‌شود.

**سؤال: چرا <span dir="ltr">Inbox</span> را بدون مهلت <span dir="ltr">replay</span> حذف نمی‌کنیم؟**

**پاسخ:** <span dir="ltr">receipt</span> هم <span dir="ltr">duplicate</span> و هم <span dir="ltr">MessageId reuse</span> با <span dir="ltr">fingerprint</span> متفاوت را تشخیص می‌دهد. اگر <span dir="ltr">broker</span> پیام دیرهنگام بفرستد، حذف <span dir="ltr">receipt</span> می‌تواند همان اثر را مجدداً مجاز کند. قرارداد فعلی حداکثر عمر <span dir="ltr">replay</span> ندارد، پس <span dir="ltr">retention</span> نامحدود یک محدودیت رشد شناخته‌شده است.

**سؤال: تیم باید با <span dir="ltr">commit acknowledgement</span> نامعلوم چه کند؟**

**پاسخ:** <span dir="ltr">commit</span> ممکن است انجام شده باشد. عملیات را با <span dir="ltr">identity</span> اصلی <span dir="ltr">resolve/replay</span> کنید؛ آن را به <span dir="ltr">conflict</span> نگاشت نکنید و <span dir="ltr">write</span> جدید نسازید. این پنجره در این آزمایش با <span dir="ltr">network fault</span> تزریق نشده و باید صادقانه به عنوان پوشش‌نداده ثبت شود.

## <span dir="ltr">Architect</span>

### مرز توزیع و تضمین

**سؤال: چرا اینجا <span dir="ltr">Microservices</span> یا <span dir="ltr">exactly-once</span> انتخاب نشده؟**

**پاسخ:** هدف آزمایشگاه بررسی مرزها و <span dir="ltr">failure semantics</span> با حداقل هزینهٔ اجراست. <span dir="ltr">Outbox/Inbox</span> و <span dir="ltr">idempotency</span> گارانتی اثر محلی را می‌دهند؛ شبکه <span dir="ltr">exactly-once</span> نمی‌شود. جداکردن <span dir="ltr">deployment</span> وقتی مفید است که استقلال <span dir="ltr">scale</span>، مالکیت تیم یا <span dir="ltr">failure isolation</span> ارزش هزینهٔ <span dir="ltr">consistency</span> و عملیات را داشته باشد.

**سؤال: کدام داده‌ها <span dir="ltr">FK</span> بین <span dir="ltr">schema</span>ها دارند؟**

**پاسخ:** هیچ‌کدام. شناسه‌های خارجی به شکل شناسهٔ منطقی<span dir="ltr">/contract</span> جابه‌جا می‌شوند. هر <span dir="ltr">schema</span> فقط <span dir="ltr">FK</span>های دادهٔ تحت مالکیت خودش را می‌سازد. این کار <span dir="ltr">coupling</span> و <span dir="ltr">migration coordination</span> بین ماژول‌ها را پایین می‌آورد، ولی <span dir="ltr">referential validation</span> بین ماژول‌ها را به <span dir="ltr">contract/workflow</span> می‌سپارد.

**سؤال: یک پیام نسخه‌دار را چطور <span dir="ltr">evolve</span> می‌کنید؟**

**پاسخ:** <span dir="ltr">contract</span>های <span dir="ltr">immutable</span> و <span dir="ltr">logical event type/version</span> را پایدار نگه می‌داریم. تغییر ناسازگار <span dir="ltr">contract</span> نسخهٔ جدید می‌گیرد و <span dir="ltr">route/consumer</span> آن صریح ثبت می‌شود. <span dir="ltr">Inbox fingerprint</span> قرارداد را هم در هویت پردازش لحاظ می‌کند؛ تغییر ناخواسته در <span dir="ltr">fingerprint</span> می‌تواند <span dir="ltr">replay</span> سازگار قدیمی را <span dir="ltr">conflict</span> کند.

### پایداری، حاکمیت و ریسک

**سؤال: چرا <span dir="ltr">circuit breaker</span> توزیع‌شده نیست؟**

**پاسخ:** <span dir="ltr">breaker</span> شبیه‌ساز <span dir="ltr">state process-local</span> است تا رفتار <span dir="ltr">open/half-open</span> را یاد بگیریم؛ هماهنگی چند <span dir="ltr">host scope</span> پروژه نیست. پرداخت <span dir="ltr">durable operation ID</span>، <span dir="ltr">unique ledger</span> و <span dir="ltr">reconciliation</span> منبع صحت است. در <span dir="ltr">production</span> باید <span dir="ltr">trade-off</span> بین <span dir="ltr">store</span> مرکزی و <span dir="ltr">breaker</span> مستقل و بار <span dir="ltr">provider</span> سنجیده شود.

**سؤال: چه چیزی برای اعلام <span dir="ltr">Production Ready</span> هنوز کم است؟**

**پاسخ:** احراز هویت واقعی، <span dir="ltr">integration</span> واقعی پرداخت، محدودیت <span dir="ltr">replay</span> و سیاست <span dir="ltr">retention</span>، تست <span dir="ltr">commit-ack-loss</span>، <span dir="ltr">backup/restore</span> و عملیات، <span dir="ltr">deployment/high availability</span> و ظرفیت<span dir="ltr">/SLO</span> مبتنی بر بار نماینده. تست سبز یا <span dir="ltr">Hosted CI</span> فقط همان <span dir="ltr">gate</span>های ثبت‌شده را ثابت می‌کند.

**سؤال: چطور این ریسک‌ها را در اولویت قرار می‌دهید؟**

**پاسخ:** <span dir="ltr">Critical</span> و <span dir="ltr">High</span> با <span dir="ltr">evidence</span> و <span dir="ltr">impact</span> تعریف می‌شوند؛ خطر <span dir="ltr">correctness/security</span> پیش از راحتی یا <span dir="ltr">optimization</span> مطرح است. بعد <span dir="ltr">owner</span>، آزمایش تعیین‌کننده، <span dir="ltr">rollback</span> و <span dir="ltr">milestone checkpoint</span> ثبت می‌شود. <span dir="ltr">Inbox retention</span> و <span dir="ltr">commit-ack-loss</span> فعلی صریحاً محدودیت آزمایش‌اند؛ برای بستن‌شان کار خطرناک یا امتیازدهی به درستی انجام نمی‌دهیم.

## پرسش‌های تکمیلی بر اساس کد

- چه تفاوتی بین <span dir="ltr">publisher confirmation</span> و <span dir="ltr">consumer acknowledgement</span> وجود دارد؟ در <span dir="ltr">`docs/education/PHASE-03-MESSAGING.fa.md`</span> به هر دو مرز اشاره کنید.
- چرا <span dir="ltr">Payment state</span> «<span dir="ltr">unknown</span>» را نمی‌توان با <span dir="ltr">Declined</span> ادغام کرد؟ برای پاسخ، <span dir="ltr">ledger</span> شبیه‌ساز و عملیات <span dir="ltr">reconciliation</span> را <span dir="ltr">trace</span> کنید.
- چه وقت <span dir="ltr">Optimistic concurrency</span> بر <span dir="ltr">row lock</span> ترجیح دارد؟ بار رقابت، <span dir="ltr">retry</span> و محدودهٔ <span dir="ltr">invariant</span> را از تست‌های <span dir="ltr">PostgreSQL</span> استخراج کنید.
- چه <span dir="ltr">metrics</span>هایی <span dir="ltr">cardinality</span> خطرناک دارند؟ <span dir="ltr">route template</span> را با <span dir="ltr">concrete URL</span> و شناسهٔ <span dir="ltr">screening</span> مقایسه کنید.
- کدام فرض‌های <span dir="ltr">runbook</span> فقط برای محیط <span dir="ltr">disposable</span> معتبرند؟ <span dir="ltr">CPU cap</span>، ۴۰۰ <span dir="ltr">seat</span>، شبیه‌ساز و <span dir="ltr">host</span> را جداگانه توضیح دهید.

</div>
