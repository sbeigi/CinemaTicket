# بانک پرسش مصاحبهٔ Senior / Tech Lead / Architect

پاسخ‌ها بر اساس پیاده‌سازی فعلی CinemaTicket هستند. هر سؤال به کد اشاره دارد تا پاسخ از توضیح عمومی جدا بماند. جزئیات طولانی هر موضوع در [نقشهٔ مطالعه](STUDY-ROADMAP.fa.md) و راهنماهای فاز ۱ تا ۶ است.

## Senior Engineer

### DDD و مرز ماژول

**سؤال: چرا Booking موجودی صندلی خودش را دارد، درحالی‌که Catalog هم Seat دارد؟**

**پاسخ:** Catalog مالک چیدمان فیزیکی سالن است؛ Scheduling snapshot صندلی‌های فعال را برای یک screening ثبت می‌کند؛ Booking موجودی رزروپذیر و مالک فعلی هر صندلی را در schema خودش نگه می‌دارد. این داده‌ها معنا و lifecycle متفاوت دارند. ارتباط با شناسه و contract انجام می‌شود، نه FK بین ماژول‌ها. مسیرها: `Catalog.Domain/Auditoriums/Auditorium.cs`، `Scheduling.Infrastructure/SchedulingDbContext.cs` و `Booking.Infrastructure/BookingDbContext.cs`.

**سؤال: DDD aggregate چه چیزی را تضمین می‌کند و چه چیزی را نه؟**

**پاسخ:** Aggregate مرز invariantهای هم‌زمان داخل مدل دامنه است؛ دیتابیس transaction و concurrency policy باید تغییرات پایدار را نیز درست اعمال کنند. `Auditorium.Revision` stale aggregate write را کشف می‌کند. صندلی‌های Booking در transaction خودش با lock، conditional update و ownership predicate محافظت می‌شوند؛ یک aggregate بزرگ مشترک بین ماژول‌ها وجود ندارد.

### تراکنش و هم‌زمانی PostgreSQL

**سؤال: چرا availability read تضمین رزرو نیست؟**

**پاسخ:** Read ممکن است قبل از commit درخواست رقیب انجام شود. تصمیم نهایی در `BookingStore` با lockهای مرتب، شرط وضعیت/مالک و شمارش ردیف‌های تغییرکرده گرفته می‌شود. Conflict نتیجهٔ مورد انتظار است؛ read قبلی فقط مشاهدهٔ لحظه‌ای بود.

**سؤال: چرا `clock_timestamp()` در بعضی تصمیم‌ها لازم است؟**

**پاسخ:** `now()` زمان شروع transaction است. اگر تراکنش پس از آن منتظر lock بماند، زمان جاری را نشان نمی‌دهد. برای deadlineای که پس از lock ارزیابی می‌شود، زمان دیواری در نقطهٔ تصمیم مورد نیاز است. کد انقضا را در `BookingStore.cs` دنبال کنید.

**سؤال: `SKIP LOCKED` چه تضمینی ندارد؟**

**پاسخ:** برای چند worker اجازه می‌دهد ردیف‌های متفاوت را claim کنند و پشت هم قفل نشوند؛ ترتیب سراسری، fairness و عدم تکرار کل فرایند را تضمین نمی‌کند. Lease، fence و idempotent effect بخش‌های مکمل‌اند. در `PostgresOutbox.cs` claim SQL را ببینید.

### Idempotency، پیام و پرداخت

**سؤال: idempotency key را چطور به‌صورت durable پیاده می‌کنید؟**

**پاسخ:** با هویت درخواست، fingerprint، unique constraint، claim و پاسخ موفق ذخیره‌شده در یک transaction با تغییرات کسب‌وکار. Replay پاسخ قبلی را می‌دهد و read state جاری را جای آن نمی‌گذارد. برای claim اولیهٔ هم‌زمان، خود constraint رقابت را serialize می‌کند.

**سؤال: Outbox دقیقاً چه تضمینی دارد؟**

**پاسخ:** business write و پیام خروجی با هم commit می‌شوند تا dual-write جاافتاده نماند. Publish بعداً و خارج transaction انجام می‌شود؛ ACK نامعلوم می‌تواند duplicate بسازد. پس نتیجه at-least-once است. Inbox هویت پیام و اثر محلی را اتمیک ثبت می‌کند.

**سؤال: Payment timeout چه معنایی دارد؟**

**پاسخ:** ممکن است provider اثر را اعمال کرده باشد و پاسخ گم شده باشد؛ بنابراین نتیجه Unknown است. سیستم با stable operation ID همان عملیات را reconcile می‌کند، نه اینکه charge جدید یا failover کور انجام دهد. در آزمایش `timeout-after-effects` را بررسی کنید.

### Saga و Ticketing

**سؤال: چرا refund را compensation می‌گوییم؟**

**پاسخ:** Payment و Booking قبلاً در transactionهای جدا commit شده‌اند؛ refund آن‌ها را rollback نمی‌کند، بلکه یک اقدام business جدید با identity و lifecycle پایدار است. Fulfillment وضعیت process را نگه می‌دارد و Ticketing یا refund را بر اساس وضعیت اجرا می‌کند.

**سؤال: آیا k6 latency نتیجهٔ Ticketing را شامل می‌شود؟**

**پاسخ:** خیر. `payment-ticket.js` تا Captured و Booking Confirmed صبر می‌کند و زمان را همان‌جا ثبت می‌کند. Issuance و تطبیق seatها پس از workload با query بررسی شده‌اند، بدون اندازه‌گیری زمان Ticketing.

## Tech Lead

### سیاست معماری و تیم

**سؤال: چطور جلوی وابستگی دوری بین ماژول‌ها را می‌گیرید؟**

**پاسخ:** Application/Infrastructure مصرف‌کننده به contract عمومی وابسته می‌شود، نه implementation یا schema ماژول دیگر. ArchitectureTests هم csproj graph و هم assembly references را بررسی می‌کنند. این پوشش static است و جای integration test و code review را نمی‌گیرد.

**سؤال: چه زمانی باید Catalog را بیشتر توسعه داد؟**

**پاسخ:** فقط وقتی vertical slice موردنیاز واقعا به یک قابلیت حداقلی نیاز داشته باشد. اولویت repository Booking، Payments و consistency است؛ گسترش CRUD کامل Catalog scope را زیاد می‌کند ولی ارزش آموزشی فعلی را کم.

**سؤال: چگونه مشخص می‌کنید که performance optimization موجه است؟**

**پاسخ:** workload قابل تکرار، fixture و resource limit ثابت، metric مربوط به bottleneck و پیش/پس مقایسه لازم است. Replay insert amplifier با شمارش tuple و trigger regression اثبات شد. availability scan روی ۴۰۰ seat در ۰٫۴۷۹ms به تنهایی دلیل index نیست. هزینهٔ backlog query در جدول بزرگ هنوز اندازه‌گیری نشده.

### بازیابی و عملیات

**سؤال: lease به تنهایی چه مشکلی دارد؟**

**پاسخ:** worker متوقف‌شده ممکن است پس از expiry دوباره ادامه دهد. Lease takeover تک‌اجرایی را تضمین نمی‌کند. Fence صعودی در predicate write مانع ثبت نتیجه توسط owner قدیمی می‌شود.

**سؤال: چرا Inbox را بدون مهلت replay حذف نمی‌کنیم؟**

**پاسخ:** receipt هم duplicate و هم MessageId reuse با fingerprint متفاوت را تشخیص می‌دهد. اگر broker پیام دیرهنگام بفرستد، حذف receipt می‌تواند همان اثر را مجدداً مجاز کند. قرارداد فعلی حداکثر عمر replay ندارد، پس retention نامحدود یک محدودیت رشد شناخته‌شده است.

**سؤال: تیم باید با commit acknowledgement نامعلوم چه کند؟**

**پاسخ:** commit ممکن است انجام شده باشد. عملیات را با identity اصلی resolve/replay کنید؛ آن را به conflict نگاشت نکنید و write جدید نسازید. این پنجره در این آزمایش با network fault تزریق نشده و باید صادقانه به عنوان پوشش‌نداده ثبت شود.

## Architect

### مرز توزیع و تضمین

**سؤال: چرا اینجا Microservices یا exactly-once انتخاب نشده؟**

**پاسخ:** هدف آزمایشگاه بررسی مرزها و failure semantics با حداقل هزینهٔ اجراست. Outbox/Inbox و idempotency گارانتی اثر محلی را می‌دهند؛ شبکه exactly-once نمی‌شود. جداکردن deployment وقتی مفید است که استقلال scale، مالکیت تیم یا failure isolation ارزش هزینهٔ consistency و عملیات را داشته باشد.

**سؤال: کدام داده‌ها FK بین schemaها دارند؟**

**پاسخ:** هیچ‌کدام. شناسه‌های خارجی به شکل شناسهٔ منطقی/contract جابه‌جا می‌شوند. هر schema فقط FKهای دادهٔ تحت مالکیت خودش را می‌سازد. این کار coupling و migration coordination بین ماژول‌ها را پایین می‌آورد، ولی referential validation بین ماژول‌ها را به contract/workflow می‌سپارد.

**سؤال: یک پیام نسخه‌دار را چطور evolve می‌کنید؟**

**پاسخ:** contractهای immutable و logical event type/version را پایدار نگه می‌داریم. تغییر ناسازگار contract نسخهٔ جدید می‌گیرد و route/consumer آن صریح ثبت می‌شود. Inbox fingerprint قرارداد را هم در هویت پردازش لحاظ می‌کند؛ تغییر ناخواسته در fingerprint می‌تواند replay سازگار قدیمی را conflict کند.

### پایداری، حاکمیت و ریسک

**سؤال: چرا circuit breaker توزیع‌شده نیست؟**

**پاسخ:** breaker شبیه‌ساز state process-local است تا رفتار open/half-open را یاد بگیریم؛ هماهنگی چند host scope پروژه نیست. پرداخت durable operation ID، unique ledger و reconciliation منبع صحت است. در production باید trade-off بین store مرکزی و breaker مستقل و بار provider سنجیده شود.

**سؤال: چه چیزی برای اعلام Production Ready هنوز کم است؟**

**پاسخ:** احراز هویت واقعی، integration واقعی پرداخت، محدودیت replay و سیاست retention، تست commit-ack-loss، backup/restore و عملیات، deployment/high availability و ظرفیت/SLO مبتنی بر بار نماینده. تست سبز یا Hosted CI فقط همان gateهای ثبت‌شده را ثابت می‌کند.

**سؤال: چطور این ریسک‌ها را در اولویت قرار می‌دهید؟**

**پاسخ:** Critical و High با evidence و impact تعریف می‌شوند؛ خطر correctness/security پیش از راحتی یا optimization مطرح است. بعد owner، آزمایش تعیین‌کننده، rollback و milestone checkpoint ثبت می‌شود. Inbox retention و commit-ack-loss فعلی صریحاً محدودیت آزمایش‌اند؛ برای بستن‌شان کار خطرناک یا امتیازدهی به درستی انجام نمی‌دهیم.

## پرسش‌های تکمیلی بر اساس کد

- چه تفاوتی بین publisher confirmation و consumer acknowledgement وجود دارد؟ در `docs/education/PHASE-03-MESSAGING.fa.md` به هر دو مرز اشاره کنید.
- چرا Payment state «unknown» را نمی‌توان با Declined ادغام کرد؟ برای پاسخ، ledger شبیه‌ساز و عملیات reconciliation را trace کنید.
- چه وقت Optimistic concurrency بر row lock ترجیح دارد؟ بار رقابت، retry و محدودهٔ invariant را از تست‌های PostgreSQL استخراج کنید.
- چه metricsهایی cardinality خطرناک دارند؟ route template را با concrete URL و شناسهٔ screening مقایسه کنید.
- کدام فرض‌های runbook فقط برای محیط disposable معتبرند؟ CPU cap، ۴۰۰ seat، شبیه‌ساز و host را جداگانه توضیح دهید.
