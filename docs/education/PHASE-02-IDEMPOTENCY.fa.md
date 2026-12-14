<div dir="rtl" lang="fa">

# <span dir="ltr">Idempotency</span> پایدار، مرز تراکنش و بازیابی پس از <span dir="ltr">Crash</span>

این سند رفتار پیاده‌سازی <span dir="ltr">Phase 2</span> در <span dir="ltr">CinemaTicket</span> را توضیح می‌دهد. هدف این تمرین، ادعای «تحویل دقیقاً یک‌بار» نیست؛ هدف این است که یک درخواست موفقِ <span dir="ltr">Booking</span> در برابر <span dir="ltr">retry</span>های همان درخواست، اثر تجاری تکراری نسازد و پاسخ اولیه را از <span dir="ltr">PostgreSQL</span> بازیابی کند. آزمایش <span dir="ltr">Lease</span> در پایان، یک نمونه‌ی مستقل و صرفاً <span dir="ltr">test-only</span> است و به <span dir="ltr">endpoint</span> رزرو متصل نیست.

## مسئله و واژگان

**<span dir="ltr">Idempotency</span>** ویژگی عملیاتی یک درخواست است: تکرار همان درخواست با همان هویت، پس از موفقیت پایدار، همان نتیجه‌ی موفق را برمی‌گرداند و اثر تجاری تازه‌ای ایجاد نمی‌کند. **<span dir="ltr">Deduplication</span>** تشخیص یا حذف پیام/درخواست تکراری است. <span dir="ltr">Deduplication</span> ممکن است فقط در بازه‌ای محدود، فقط در حافظه، یا فقط برای پیام‌های شناخته‌شده عمل کند؛ به‌تنهایی تضمین نمی‌کند که نتیجه‌ی درخواست قبلی قابل بازیابی باشد.

**<span dir="ltr">Request identity</span>** در این <span dir="ltr">endpoint</span> از <span dir="ltr">Actor</span>، شناسه‌ی <span dir="ltr">Operation</span> و <span dir="ltr">`Idempotency-Key`</span> ساخته می‌شود. **<span dir="ltr">Business identity</span>** هویت رزرو و صندلی‌های متعلق به آن است. این دو یکی نیستند: یک رزرو ممکن است از چند درخواست یا <span dir="ltr">payment event</span> اثر بپذیرد، اما یک کلید <span dir="ltr">request</span> باید فقط برای همان عملیات، <span dir="ltr">actor</span> و <span dir="ltr">payload</span> معنایی قفل شود.

شناسه‌ی طبیعی (برای مثال «<span dir="ltr">actor + screening + seat set</span>») گاهی می‌تواند درخواست‌های تکراری را ادغام کند، اما معنای کسب‌وکار را بیش از حد به <span dir="ltr">payload</span> گره می‌زند. اینجا کلاینت یک کلید صریح می‌فرستد؛ <span dir="ltr">fingerprint</span> مستقل از کلید، ورودی معنایی را می‌سنجد تا استفاده‌ی دوباره از کلید برای <span dir="ltr">screening</span> یا صندلی‌های دیگر رد شود.

<span dir="ltr">`MemoryCache`</span> در حافظهٔ یک <span dir="ltr">instance</span> است و با <span dir="ltr">restart</span> یا جابه‌جایی درخواست به <span dir="ltr">instance</span> دیگر، منبع نتیجهٔ قبلی از دست می‌رود. <span dir="ltr">Redis</span> می‌تواند دادهٔ مشترک و حتی پایدار نگه دارد. در این طراحی، ثبت در <span dir="ltr">Redis</span> و <span dir="ltr">commit</span> رزرو در <span dir="ltr">PostgreSQL</span> دو رویداد مستقل هستند. اگر یکی موفق شود و دیگری شکست بخورد، <span dir="ltr">cache</span> ممکن است نتیجه‌ای را نشان دهد که رزرو متناظر ندارد، یا نتیجهٔ یک رزرو <span dir="ltr">commit</span>‌شده را نداند. <span dir="ltr">`BookingStore`</span> <span dir="ltr">claim</span>، اثر تجاری و نتیجهٔ <span dir="ltr">replay</span> را با یک <span dir="ltr">commit</span> در <span dir="ltr">PostgreSQL</span> پایدار می‌کند.

## قرارداد <span dir="ltr">endpoint</span>

برای <span dir="ltr">`POST /api/v1/booking/screenings/{screeningId}/reservations`</span> دقیقاً یک <span dir="ltr">`Idempotency-Key`</span> لازم است. مقدار بدون <span dir="ltr">trim</span> بررسی می‌شود و باید با <span dir="ltr">`[A-Za-z0-9._~-]{1,64}`</span> منطبق باشد. مقدار غایب کد <span dir="ltr">`Booking.IdempotencyKey.Required`</span> می‌گیرد؛ مقدار نامعتبر، تکراری، بیش از حد بلند یا دارای نویسه‌ی غیر <span dir="ltr">ASCII</span> کد <span dir="ltr">`Booking.IdempotencyKey.Invalid`</span> می‌گیرد. خطاهای کلید از <span dir="ltr">CQRS validation</span> می‌آیند. سیاست <span dir="ltr">Actor</span> و بدنه‌ی <span dir="ltr">JSON</span> همان <span dir="ltr">Phase 1</span> باقی مانده‌اند.

کلید یک شناسه‌ی <span dir="ltr">opaque</span> از سمت <span dir="ltr">client</span> است؛ در <span dir="ltr">response</span> یا <span dir="ltr">`Location`</span> <span dir="ltr">echo</span> نمی‌شود.

| وضعیت | پاسخ |
|---|---|
| اولین اجرای موفق | <span dir="ltr">`201 Created`</span>، همان <span dir="ltr">`ReservationDto`</span> و <span dir="ltr">`Location`</span> منبع وضعیت |
| همان <span dir="ltr">Actor</span>، <span dir="ltr">Operation</span>، <span dir="ltr">Key</span> و <span dir="ltr">fingerprint</span> پس از موفقیت | <span dir="ltr">`201 Created`</span> با همان شناسه، زمان ایجاد، انقضا، صندلی‌ها، <span dir="ltr">status</span> اولیه و <span dir="ltr">`Location`</span> |
| کلید موفق قبلی، <span dir="ltr">fingerprint</span> متفاوت | <span dir="ltr">`409`</span> با <span dir="ltr">`Booking.Idempotency.FingerprintMismatch`</span> |
| انتظار <span dir="ltr">claim</span> از حد مجاز عبور کند | <span dir="ltr">`503`</span> با <span dir="ltr">`Booking.Idempotency.Busy`</span> |
| رد اعتبارسنجی/قانون کسب‌وکار | خطای معمول <span dir="ltr">Booking</span>؛ <span dir="ltr">claim</span> و هر تغییری در همان <span dir="ltr">transaction rollback</span> می‌شوند |

<span dir="ltr">Replay</span> نمایش تازه‌ای از وضعیت <span dir="ltr">mutable</span> رزرو نیست. پاسخ <span dir="ltr">replay</span> وضعیت ایجادشده‌ی اولیه را برمی‌گرداند؛ برای وضعیت فعلی باید منبع <span dir="ltr">`Location`</span> خوانده شود. <span dir="ltr">Replay</span> زمان انقضا را تمدید نمی‌کند. پس از انقضا نیز پاسخ <span dir="ltr">replay</span> همان نتیجه‌ی ایجاد را بازمی‌گرداند و <span dir="ltr">hold</span> تازه‌ای نمی‌سازد.

## <span dir="ltr">Scope</span> و <span dir="ltr">fingerprint</span>

<span dir="ltr">Scope</span> پایگاه داده کلید مرکب <span dir="ltr">`(actor_id, operation, idempotency_key)`</span> است. <span dir="ltr">Operation</span> فعلی <span dir="ltr">`Booking.Reservations.Create`</span> است. <span dir="ltr">Actor</span> از <span dir="ltr">header</span> موجود می‌آید؛ کلید <span dir="ltr">idempotency</span> نه <span dir="ltr">Actor</span> را جایگزین می‌کند و نه مجوزدهی ایجاد می‌کند.

<span dir="ltr">`ReservationIdempotency.ComputeFingerprint`</span> نسخه‌ی <span dir="ltr">`short`</span> شماره‌ی 1 را تولید می‌کند. ترتیب دقیق بایت‌های ورودی <span dir="ltr">SHA-256</span> چنین است:

1. <span dir="ltr">ASCII</span> رشته‌ی <span dir="ltr">`CinemaTicket.Booking.Reservations.Create`</span> و یک <span dir="ltr">NUL</span> پایانی؛
2. نسخه به صورت <span dir="ltr">2-byte signed big-endian</span>؛
3. <span dir="ltr">`ScreeningId`</span> به صورت 32 کاراکتر <span dir="ltr">ASCII lowercase</span> از <span dir="ltr">Guid</span> قالب <span dir="ltr">`N`</span>؛
4. تعداد صندلی‌ها به صورت <span dir="ltr">4-byte big-endian</span>؛
5. هر <span dir="ltr">Seat Guid</span> در قالب <span dir="ltr">lowercase</span> <span dir="ltr">`N`</span> و 32 بایت <span dir="ltr">ASCII</span>، مرتب‌شده با مقایسه‌ی <span dir="ltr">ordinal</span>.

<span dir="ltr">Guid</span> به <span dir="ltr">`Guid.ToByteArray()`</span> سپرده نشده تا تفاوت ترتیب بایت بخش‌های <span dir="ltr">Guid</span> بین نمایش‌ها وارد قرارداد پایدار نشود. تعداد صندلی، مرز مجموعه را قطعی می‌کند. <span dir="ltr">Seat order</span> از نظر معنایی بی‌اثر است؛ <span dir="ltr">seat</span>های تکراری پیش از رسیدن به <span dir="ltr">Store</span> با <span dir="ltr">validation</span> رد می‌شوند. <span dir="ltr">Screening</span> داخل <span dir="ltr">fingerprint</span> است و در نتیجه استفاده از یک <span dir="ltr">scoped key</span> برای <span dir="ltr">screening</span> دیگر <span dir="ltr">mismatch</span> خواهد بود. این قالب بخشی از قرارداد ذخیره‌سازی است: تغییرش باید نسخه‌ی <span dir="ltr">fingerprint</span> را افزایش دهد و برای نسخه‌های قبلی تصمیم سازگاری روشن داشته باشد.

## تراکنش و <span dir="ltr">PostgreSQL</span>

<span dir="ltr">`BookingStore`</span> مالک تراکنش است، چون <span dir="ltr">claim</span>، <span dir="ltr">EF</span> <span dir="ltr">`SaveChanges`</span>، <span dir="ltr">SQL</span> خام، تغییر صندلی‌ها و ثبت نتیجه باید در یک مرز اتمیک باشند. <span dir="ltr">CQRS pipeline</span> طبق الگوی موجود <span dir="ltr">logging</span>، زمان‌سنجی، <span dir="ltr">validation</span> و اجرای <span dir="ltr">handler</span> را مدیریت می‌کند. تراکنش این <span dir="ltr">workflow</span> به <span dir="ltr">DbContext</span> و <span dir="ltr">SQL</span> ماژول <span dir="ltr">Booking</span> وابسته است و در محدودهٔ همان ماژول باقی می‌ماند.

سطح <span dir="ltr">isolation</span> پیش‌فرض <span dir="ltr">PostgreSQL</span> یعنی <span dir="ltr">`Read Committed`</span> کافی است: <span dir="ltr">uniqueness</span> روی <span dir="ltr">scope</span> مرجع نهایی <span dir="ltr">claim</span> است، و <span dir="ltr">`INSERT ... ON CONFLICT`</span> با رقیب روی همان کلید هماهنگ می‌شود. <span dir="ltr">PostgreSQL</span> در این سطح هر <span dir="ltr">statement</span> را با <span dir="ltr">snapshot</span> تازه اجرا می‌کند و <span dir="ltr">`ON CONFLICT`</span> می‌تواند درباره‌ی ردیفی که در <span dir="ltr">snapshot</span> اولیه قابل مشاهده نیست، منتظر نتیجه‌ی <span dir="ltr">transaction</span> دیگر بماند. [مستند <span dir="ltr">PostgreSQL</span> درباره‌ی <span dir="ltr">Transaction Isolation</span>](https://www.postgresql.org/docs/current/transaction-iso.html) و <span dir="ltr">[INSERT / ON CONFLICT](https://www.postgresql.org/docs/current/sql-insert.html)</span> جزئیات را توضیح می‌دهند.

طرح ساده‌شده‌ی <span dir="ltr">claim</span> در <span dir="ltr">Store</span>:

<div dir="ltr" align="left">

```sql
INSERT INTO booking.reservation_idempotency
    (actor_id, operation, idempotency_key, fingerprint_version,
     request_fingerprint, created_at_utc)
VALUES (@actor, @operation, @key, @version, @fingerprint, clock_timestamp())
ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING;
```

</div>

سپس <span dir="ltr">Store</span> ردیف <span dir="ltr">claim</span> را در همان <span dir="ltr">transaction</span> می‌خواند، <span dir="ltr">fingerprint/version</span> را مقایسه می‌کند و اگر کامل‌شده باشد <span dir="ltr">DTO</span> ذخیره‌شده را <span dir="ltr">replay</span> می‌کند. برای درخواست جدید، صندلی‌ها با ترتیب پایدار قفل می‌شوند، رزرو و <span dir="ltr">link</span>های صندلی نوشته می‌شوند، مالکیت <span dir="ltr">inventory</span> به‌صورت <span dir="ltr">conditional update</span> تغییر می‌کند و نتیجه در همان ردیف <span dir="ltr">idempotency</span> ثبت می‌شود. در انتها <span dir="ltr">transaction commit</span> می‌شود. این <span dir="ltr">DML</span>ها <span dir="ltr">parameterized</span> هستند؛ <span dir="ltr">request body</span> خام یا <span dir="ltr">arbitrary HTTP headers</span> ذخیره نمی‌شوند.

در <span dir="ltr">`BookingStore.ReserveAsync`</span>، پس از نوشتن صندلی‌ها و اجرای دستور ثبت نتیجه، شرط زیر پیش از <span dir="ltr">commit</span> بررسی می‌شود.

<div dir="ltr" align="left">

```csharp
if (completed != 1) throw new InvalidOperationException("Idempotency completion lost its transactional claim.");

await transaction.CommitAsync(token);
return Result<ReservationDto>.Success(ToDto(hold));
```

</div>

جدول <span dir="ltr">`booking.reservation_idempotency`</span> کمترین داده‌ی لازم را نگه می‌دارد: <span dir="ltr">scope</span>، نسخه و <span dir="ltr">32-byte fingerprint</span>، زمان ایجاد/تکمیل، شناسه‌ی رزرو، <span dir="ltr">screening</span>، <span dir="ltr">seat IDs</span> و <span dir="ltr">timestamp</span>های اصلی رزرو. کلید اصلی <span dir="ltr">scope</span> یکتا است؛ <span dir="ltr">check constraint</span>ها طول و فرمت کلید، اندازه‌ی <span dir="ltr">fingerprint</span> و کامل یا ناتمام بودن <span dir="ltr">result</span> را محدود می‌کنند. <span dir="ltr">FK</span> به رزرو از <span dir="ltr">result</span> یتیم جلوگیری می‌کند. <span dir="ltr">trigger constraint deferred</span> تضمین می‌کند <span dir="ltr">claim</span> ناتمام تا <span dir="ltr">commit</span> باقی نماند.

<span dir="ltr">`INSERT ... ON CONFLICT`</span> جایگزین <span dir="ltr">check-then-insert</span> ساده است. الگوی «اول <span dir="ltr">SELECT</span>، بعد <span dir="ltr">INSERT</span>» بدون <span dir="ltr">uniqueness</span> هم‌زمانی را نمی‌بندد: دو <span dir="ltr">connection</span> می‌توانند هر دو عدم وجود را ببینند. حتی با <span dir="ltr">unique key</span>، در نهایت یکی باید <span dir="ltr">conflict</span> را مدیریت کند؛ <span dir="ltr">atomic upsert</span> این نقطه را شفاف و <span dir="ltr">database-authoritative</span> می‌کند.

### <span dir="ltr">EF Core</span> و <span dir="ltr">SQL</span> خام

<span dir="ltr">`SaveChanges`</span> وقتی تنها یک فراخوانی باشد، برای نوشته‌های همان فراخوانی <span dir="ltr">transaction</span> می‌سازد. اما این <span dir="ltr">endpoint</span> چند <span dir="ltr">statement EF</span> و <span dir="ltr">SQL</span> خام را در یک <span dir="ltr">workflow</span> دارد، پس <span dir="ltr">transaction</span> صریح لازم است. یک <span dir="ltr">connection/context scoped</span> و <span dir="ltr">transaction</span> واحد اجازه می‌دهد <span dir="ltr">command</span>های <span dir="ltr">EF</span> و <span dir="ltr">SQL</span> خام به همان مرز بپیوندند. <span dir="ltr">EF Core</span> وقتی <span dir="ltr">`SaveChanges`</span> داخل <span dir="ltr">transaction</span> موجود اجرا می‌شود معمولاً <span dir="ltr">savepoint</span> می‌سازد و در صورت شکست می‌تواند به آن برگردد؛ <span dir="ltr">rollback</span> به <span dir="ltr">savepoint</span>، کل <span dir="ltr">reservation workflow</span> را <span dir="ltr">commit</span> نمی‌کند. سیاست این <span dir="ltr">workflow</span> برای رد یا شکست پیش از <span dir="ltr">commit</span>، <span dir="ltr">rollback</span> کل <span dir="ltr">transaction</span> است. جزئیات <span dir="ltr">provider</span> را در [راهنمای <span dir="ltr">Transaction</span>های <span dir="ltr">EF Core</span>](https://learn.microsoft.com/en-us/ef/core/saving/transactions) ببینید.

در نتیجه، خطا بعد از نوشتن <span dir="ltr">reservation</span> ولی پیش از تکمیل <span dir="ltr">idempotency</span> باید هر دو را <span dir="ltr">rollback</span> کند؛ خطا پس از ثبت <span dir="ltr">result</span> ولی پیش از <span dir="ltr">commit</span> نیز هر دو را <span dir="ltr">rollback</span> می‌کند. <span dir="ltr">Transaction ownership</span> به لایه‌ای داده شده که هر دو شکل <span dir="ltr">write</span> را می‌بیند. هیچ <span dir="ltr">transaction</span> محیطی برای کل برنامه یا <span dir="ltr">transaction</span> توزیع‌شده‌ی بین ماژول‌ها ایجاد نشده است.

### خطای مورد انتظار و خطای زیرساخت

<span dir="ltr">Validation</span>، <span dir="ltr">mismatch</span> و <span dir="ltr">seat unavailable</span> نتیجه‌های مورد انتظار <span dir="ltr">`Result`</span> هستند؛ <span dir="ltr">mapping</span> وضعیت <span dir="ltr">HTTP</span> در <span dir="ltr">Presentation</span> می‌ماند. <span dir="ltr">Timeout</span> رقابت <span dir="ltr">claim</span> به <span dir="ltr">`503 Booking.Idempotency.Busy`</span> نگاشت می‌شود. خطای غیرمنتظره‌ی <span dir="ltr">PostgreSQL</span> نباید به متن خام <span dir="ltr">exception</span> یا داده‌ی حساس درخواست در پاسخ تبدیل شود؛ <span dir="ltr">Host boundary</span> مسئول <span dir="ltr">log</span> یک‌باره با <span dir="ltr">context</span> ساختاریافته است. <span dir="ltr">Cancellation</span> به فراخوانی‌های <span dir="ltr">DB</span> پاس داده می‌شود. در <span dir="ltr">commit</span> مبهم <span dir="ltr">retry</span> خودکار <span dir="ltr">write</span> نمی‌زنیم: <span dir="ltr">client</span> با همان <span dir="ltr">key retry</span> می‌کند و <span dir="ltr">state</span> پایدار تعیین می‌کند <span dir="ltr">commit</span> اتفاق افتاده یا نه.

## <span dir="ltr">Replay</span>، <span dir="ltr">commit</span> نامعلوم و تضمین‌ها

اگر <span dir="ltr">PostgreSQL commit</span> کند ولی <span dir="ltr">HTTP response</span> در شبکه گم شود، <span dir="ltr">retry</span> در <span dir="ltr">scope</span> یکسان به ردیف کامل‌شده می‌رسد و نتیجه‌ی همان رزرو را می‌خواند. اگر <span dir="ltr">DB commit</span> نکرده باشد، <span dir="ltr">transaction claim</span> را هم <span dir="ltr">rollback</span> کرده و <span dir="ltr">retry</span> می‌تواند <span dir="ltr">fresh execution</span> انجام دهد. اگر اتصال هنگام <span dir="ltr">commit</span> قطع شود، <span dir="ltr">client</span> یا <span dir="ltr">Host</span> نمی‌تواند تنها از روی <span dir="ltr">exception</span> بداند <span dir="ltr">commit</span> پایدار شده یا نه. قاعده‌ی امن این است که همان کلید و همان <span dir="ltr">semantic request</span> دوباره ارسال شود؛ خود <span dir="ltr">Booking</span> خودکار یک <span dir="ltr">write</span> تازه را <span dir="ltr">retry</span> نمی‌کند.

تا پیش از <span dir="ltr">commit</span>، بقیه‌ی <span dir="ltr">transaction</span>ها <span dir="ltr">claim</span> ناتمام را نمی‌بینند. حتی اگر <span dir="ltr">process</span> پس از <span dir="ltr">insert claim</span> از کار بیفتد، <span dir="ltr">connection close</span> باعث <span dir="ltr">rollback</span> می‌شود. <span dir="ltr">check constraint trigger</span> نیز جلوی <span dir="ltr">commit</span> ردیف ناتمام را می‌گیرد. قفل <span dir="ltr">uniqueness</span> باعث می‌شود درخواست هم‌زمان برای همان <span dir="ltr">scope</span> صبر کند و سپس نتیجه‌ی برنده را ببیند، یا پس از <span dir="ltr">lock timeout</span> <span dir="ltr">`Busy`</span> بگیرد. <span dir="ltr">Business rejection</span> موفقیت پایدار ثبت نمی‌کند؛ پس کلید <span dir="ltr">mismatch protection</span> را فقط برای کلیدهای موفق و <span dir="ltr">retained</span> می‌دهد.

## <span dir="ltr">Retention</span>

<span dir="ltr">Cleanup</span> فعلی، <span dir="ltr">claim</span>های موفق با <span dir="ltr">`completed_at_utc`</span> قدیمی‌تر از 24 ساعت را در <span dir="ltr">batch</span> محدود و با <span dir="ltr">`FOR UPDATE SKIP LOCKED`</span> حذف می‌کند. مقایسه از <span dir="ltr">PostgreSQL</span> <span dir="ltr">`statement_timestamp()`</span> استفاده می‌کند. مدت <span dir="ltr">reservation</span> حداکثر 30 دقیقه است و مقدار پیش‌فرض 5 دقیقه؛ 24 ساعت پنجره‌ی <span dir="ltr">retry</span> موفق را از بیشینه‌ی <span dir="ltr">hold</span> جدا می‌کند. راه‌اندازی <span dir="ltr">Worker</span> اختیاری است؛ اگر فعال شود، <span dir="ltr">cleanup</span> با اندازه‌ی <span dir="ltr">batch</span> محدود اجرا می‌شود.

حذف ردیف پایان ضمانت <span dir="ltr">deduplication</span> برای آن <span dir="ltr">scope/key</span> است. پس از حذف، همان <span dir="ltr">key</span> می‌تواند اجرای جدید بسازد، اگر صندلی‌ها در دسترس باشند. نگهداری نامحدود هم رایگان نیست: ایندکس و جدول رشد می‌کنند و داده‌ی <span dir="ltr">replay</span> برای همیشه زنده می‌ماند. قرارداد <span dir="ltr">client</span> باید بازه‌ی <span dir="ltr">retry</span> را با <span dir="ltr">retention</span> هماهنگ کند؛ این پیاده‌سازی پاسخ را دست‌کم 24 ساعت پس از <span dir="ltr">completion</span> نگه می‌دارد، اما چون <span dir="ltr">cleanup</span> دوره‌ای است ممکن است مدت بیشتری بماند.

## <span dir="ltr">Lease</span> و <span dir="ltr">Fencing</span> در آزمایش <span dir="ltr">test-only</span>

<span dir="ltr">`BookingLeaseFencingExperiment`</span> یک <span dir="ltr">schema</span> تصادفی در <span dir="ltr">PostgreSQL test database</span> می‌سازد و پس از <span dir="ltr">test</span> آن را حذف می‌کند. جدول آزمایش تنها شامل <span dir="ltr">WorkKey</span>، <span dir="ltr">Owner</span>، <span dir="ltr">`lease_expires_at`</span>، <span dir="ltr">token</span> افزایشی، <span dir="ltr">state</span> و زمان <span dir="ltr">completion</span> است. این جدول و الگوریتم، <span dir="ltr">production code</span> نیستند و با <span dir="ltr">reservation endpoint</span> ارتباط ندارند.

هر دور رقابت یک <span dir="ltr">connection winner</span> را در <span dir="ltr">transaction</span> باز نگه می‌دارد. هشت <span dir="ltr">connection</span> مستقل <span dir="ltr">claim</span> یکسان را اجرا می‌کنند. تست تا زمانی که <span dir="ltr">`pg_stat_activity`</span> و <span dir="ltr">`pg_blocking_pids(pid)`</span> نشان دهند هر هشت <span dir="ltr">contender</span> پشت <span dir="ltr">winner</span> منتظرند، <span dir="ltr">winner</span> را <span dir="ltr">commit</span> نمی‌کند. بنابراین نتیجه به <span dir="ltr">sleep</span> حدسی وابسته نیست. تمام <span dir="ltr">timestamp</span>ها با <span dir="ltr">`clock_timestamp()`</span> ساخته می‌شوند؛ انقضا هم با <span dir="ltr">update SQL</span> صریح به <span dir="ltr">`clock_timestamp() - interval '1 second'`</span> آماده می‌شود.

<span dir="ltr">SQL claim</span> آزمایشی:

<div dir="ltr" align="left">

```sql
INSERT INTO lab.work_item (work_key, owner_id, lease_expires_at, fencing_token, state)
VALUES (@work_key, @owner_id, clock_timestamp() + interval '30 minutes', 1, 'processing')
ON CONFLICT (work_key) DO UPDATE
SET owner_id = EXCLUDED.owner_id,
    lease_expires_at = clock_timestamp() + interval '30 minutes',
    fencing_token = lab.work_item.fencing_token + 1
WHERE lab.work_item.state = 'processing'
  AND lab.work_item.lease_expires_at <= clock_timestamp()
RETURNING owner_id, fencing_token;
```

</div>

پس از <span dir="ltr">commit</span> اولیه، همهٔ <span dir="ltr">connection</span>های آن مرحله بسته می‌شوند و یک <span dir="ltr">connection</span> تازه ردیف <span dir="ltr">Processing</span> را می‌بیند. این وضعیت، توقف پردازش پیش از تکمیل را شبیه‌سازی می‌کند. پس از آماده کردن زمان انقضا در <span dir="ltr">PostgreSQL</span>، یک <span dir="ltr">transaction</span> برنده و هشت <span dir="ltr">contender</span> دوباره برای <span dir="ltr">takeover</span> وارد رقابت می‌شوند. متدهای <span dir="ltr">Complete</span> و <span dir="ltr">Renew</span> روی <span dir="ltr">WorkKey</span>، <span dir="ltr">Owner</span>، <span dir="ltr">FencingToken</span> و <span dir="ltr">state</span> شرط دارند و مهلت <span dir="ltr">lease</span> را نیز بررسی می‌کنند. پس از <span dir="ltr">takeover</span>، درخواست‌های <span dir="ltr">owner</span> قدیمی صفر ردیف را تغییر می‌دهند.

**خروجی اجرای نهایی روی <span dir="ltr">PostgreSQL 18.7</span>**

<div dir="ltr" align="left">

```text
ContendersPerRace=8; InitialWinners=1; InitialFence=1;
PersistedProcessingSurvivedConnectionDisposal=true;
TakeoverWinners=1; TakeoverFence=2; StaleCompleteAffectedRows=0;
StaleRenewalAffectedRows=0; CurrentOwnerRenewAffectedRows=1;
CurrentOwnerCompleteAffectedRows=1; FinalState=completed.
```

</div>

**<span dir="ltr">SQL</span> ثبت‌شده از اجرای <span dir="ltr">PostgreSQL</span>**

<div dir="ltr" align="left">

```sql
INSERT INTO booking.reservation_idempotency
    (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
VALUES (@p0, @p1, @p2, @p3, @p4, clock_timestamp())
ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING
```

</div>

<div dir="ltr" align="left">

```sql
UPDATE booking.reservation_idempotency
SET completed_at_utc = clock_timestamp(), reservation_id = @p0, screening_id = @p1,
    seat_ids = @p2, original_created_at_utc = @p3, original_expires_at_utc = @p4
WHERE actor_id = @p5 AND operation = @p6 AND idempotency_key = @p7
  AND completed_at_utc IS NULL
```

</div>

لاگ مقادیر <span dir="ltr">actor</span>، کلید، <span dir="ltr">fingerprint</span> و شناسه‌ها را پوشانده است. شمارهٔ هر <span dir="ltr">parameter</span> فقط در محدودهٔ همان <span dir="ltr">statement</span> معنا دارد.

<span dir="ltr">Lease</span> فقط اجازه‌ی زمان‌بندی را مدیریت می‌کند؛ خودش جلوگیری از کار تکراری را تضمین نمی‌کند. <span dir="ltr">Worker</span> قدیمی ممکن است بعد از <span dir="ltr">expiry</span> همچنان در حال کار باشد. <span dir="ltr">Fencing token</span> زمانی مفید است که منبع نهایی اثر، <span dir="ltr">token</span> را ذخیره و مقدار قدیمی‌تر را رد کند. این آزمایش فقط <span dir="ltr">PostgreSQL row</span> را محافظت می‌کند؛ اگر <span dir="ltr">worker</span> قبل از تکمیل به <span dir="ltr">provider</span> خارجی درخواست بفرستد، <span dir="ltr">provider</span> باید <span dir="ltr">idempotency key</span> داشته باشد یا اثرش <span dir="ltr">reconcile</span> شود. <span dir="ltr">PostgreSQL</span> برای رفتار <span dir="ltr">lock</span> و <span dir="ltr">concurrency</span> به <span dir="ltr">[Explicit Locking](https://www.postgresql.org/docs/current/explicit-locking.html)</span> و <span dir="ltr">[Concurrency Control](https://www.postgresql.org/docs/current/mvcc.html)</span> مراجعه می‌کند.

## <span dir="ltr">Exactly-once delivery</span> و <span dir="ltr">side effects</span>

شبکه و <span dir="ltr">broker</span> معمولاً اجازه نمی‌دهند فرستنده مطمئن شود که <span dir="ltr">acknowledgement</span> گم‌شده به معنی اجرا نشدن است. تحویل ممکن است <span dir="ltr">at-least-once</span> باشد. پایگاه داده‌ی محلی می‌تواند <span dir="ltr">unique scope</span> و <span dir="ltr">transaction</span> را برای یک اثر محلی فراهم کند؛ این یعنی «اثر کسب‌وکار محلی یک‌بار در آن <span dir="ltr">scope</span>»، نه «پیام یک‌بار تحویل شده» و نه «تراکنش جهانی دقیقاً یک‌بار». ایمیل، درگاه پرداخت، فایل، یا سرویس دیگر خارج از <span dir="ltr">transaction PostgreSQL</span> است. برای آن‌ها <span dir="ltr">operation identity</span> سمت <span dir="ltr">provider</span>، <span dir="ltr">Outbox/Inbox</span>، <span dir="ltr">reconciliation</span> یا <span dir="ltr">compensation</span> لازم است. در این <span dir="ltr">Phase</span> درگاه واقعی، <span dir="ltr">Outbox/Inbox</span> و <span dir="ltr">Saga</span> پیاده نشده‌اند.

قرارداد تأیید فعلی، رزروی را که قبلاً <span dir="ltr">Confirmed</span> شده رد می‌کند. در فاز پرداخت، <span dir="ltr">receipt</span> معتبر باید به یک شناسهٔ پایدار از عملیات پرداخت و رزرو متصل شود. <span dir="ltr">retry</span> همان عملیات معتبر می‌تواند نتیجهٔ ثبت‌شده را برگرداند. پرداخت دیگری برای همان رزرو نیاز به <span dir="ltr">reconciliation</span> دارد. پرداخت ثبت‌شده برای رزرو منقضی نیز به فرایند <span dir="ltr">compensation</span> مانند <span dir="ltr">void</span> یا <span dir="ltr">refund</span> با هویت عملیاتی خودش نیاز دارد.

## پرسش‌های <span dir="ltr">Senior / Tech Lead / Architect</span>

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ <span dir="ltr">[Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md)</span> دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

## نتیجهٔ آزمون و محدودیت

در اجرای نهایی، ۱۹۸ تست شامل ۷۲ تست <span dir="ltr">PostgreSQL</span> با موفقیت گذشتند و هیچ تستی <span dir="ltr">skip</span> نشد. در تست رقابت، ۱۲ درخواست هم‌هویت در نهایت پاسخ یک رزرو را گرفتند. در تست خطای پس از <span dir="ltr">commit</span>، <span dir="ltr">PostgreSQL</span> پاسخ <span dir="ltr">COMMIT</span> را داده بود و یک <span dir="ltr">interceptor</span> آزمایشی خطا ایجاد کرد. درخواست تازه همان شناسه و <span dir="ltr">timestamp</span>های ثبت‌شده را بازیابی کرد. قطع واقعی ارتباط در لحظهٔ <span dir="ltr">acknowledgement</span> و هماهنگی با <span dir="ltr">provider</span> خارجی خارج از شرایط این آزمایش بودند. [گزارش اجرای فاز](../phases/PHASE-02-IDEMPOTENCY.md#verification-report)

</div>
