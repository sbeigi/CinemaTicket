# Idempotency پایدار، مرز تراکنش و بازیابی پس از Crash

این سند رفتار پیاده‌سازی Phase 2 در CinemaTicket را توضیح می‌دهد. هدف این تمرین، ادعای «تحویل دقیقاً یک‌بار» نیست؛ هدف این است که یک درخواست موفقِ Booking در برابر retryهای همان درخواست، اثر تجاری تکراری نسازد و پاسخ اولیه را از PostgreSQL بازیابی کند. آزمایش Lease در پایان، یک نمونه‌ی مستقل و صرفاً test-only است و به endpoint رزرو متصل نیست.

## مسئله و واژگان

**Idempotency** ویژگی عملیاتی یک درخواست است: تکرار همان درخواست با همان هویت، پس از موفقیت پایدار، همان نتیجه‌ی موفق را برمی‌گرداند و اثر تجاری تازه‌ای ایجاد نمی‌کند. **Deduplication** تشخیص یا حذف پیام/درخواست تکراری است. Deduplication ممکن است فقط در بازه‌ای محدود، فقط در حافظه، یا فقط برای پیام‌های شناخته‌شده عمل کند؛ به‌تنهایی تضمین نمی‌کند که نتیجه‌ی درخواست قبلی قابل بازیابی باشد.

**Request identity** در این endpoint از Actor، شناسه‌ی Operation و `Idempotency-Key` ساخته می‌شود. **Business identity** هویت رزرو و صندلی‌های متعلق به آن است. این دو یکی نیستند: یک رزرو ممکن است از چند درخواست یا payment event اثر بپذیرد، اما یک کلید request باید فقط برای همان عملیات، actor و payload معنایی قفل شود.

شناسه‌ی طبیعی (برای مثال «actor + screening + seat set») گاهی می‌تواند درخواست‌های تکراری را ادغام کند، اما معنای کسب‌وکار را بیش از حد به payload گره می‌زند. اینجا کلاینت یک کلید صریح می‌فرستد؛ fingerprint مستقل از کلید، ورودی معنایی را می‌سنجد تا استفاده‌ی دوباره از کلید برای screening یا صندلی‌های دیگر رد شود.

`MemoryCache` در حافظهٔ یک instance است و با restart یا جابه‌جایی درخواست به instance دیگر، منبع نتیجهٔ قبلی از دست می‌رود. Redis می‌تواند دادهٔ مشترک و حتی پایدار نگه دارد. در این طراحی، ثبت در Redis و commit رزرو در PostgreSQL دو رویداد مستقل هستند. اگر یکی موفق شود و دیگری شکست بخورد، cache ممکن است نتیجه‌ای را نشان دهد که رزرو متناظر ندارد، یا نتیجهٔ یک رزرو commit‌شده را نداند. `BookingStore` claim، اثر تجاری و نتیجهٔ replay را با یک commit در PostgreSQL پایدار می‌کند.

## قرارداد endpoint

برای `POST /api/v1/booking/screenings/{screeningId}/reservations` دقیقاً یک `Idempotency-Key` لازم است. مقدار بدون trim بررسی می‌شود و باید با `[A-Za-z0-9._~-]{1,64}` منطبق باشد. مقدار غایب کد `Booking.IdempotencyKey.Required` می‌گیرد؛ مقدار نامعتبر، تکراری، بیش از حد بلند یا دارای نویسه‌ی غیر ASCII کد `Booking.IdempotencyKey.Invalid` می‌گیرد. خطاهای کلید از CQRS validation می‌آیند. سیاست Actor و بدنه‌ی JSON همان Phase 1 باقی مانده‌اند.

کلید یک شناسه‌ی opaque از سمت client است؛ در response یا `Location` echo نمی‌شود.

| وضعیت | پاسخ |
|---|---|
| اولین اجرای موفق | `201 Created`، همان `ReservationDto` و `Location` منبع وضعیت |
| همان Actor، Operation، Key و fingerprint پس از موفقیت | `201 Created` با همان شناسه، زمان ایجاد، انقضا، صندلی‌ها، status اولیه و `Location` |
| کلید موفق قبلی، fingerprint متفاوت | `409` با `Booking.Idempotency.FingerprintMismatch` |
| انتظار claim از حد مجاز عبور کند | `503` با `Booking.Idempotency.Busy` |
| رد اعتبارسنجی/قانون کسب‌وکار | خطای معمول Booking؛ claim و هر تغییری در همان transaction rollback می‌شوند |

Replay نمایش تازه‌ای از وضعیت mutable رزرو نیست. پاسخ replay وضعیت ایجادشده‌ی اولیه را برمی‌گرداند؛ برای وضعیت فعلی باید منبع `Location` خوانده شود. Replay زمان انقضا را تمدید نمی‌کند. پس از انقضا نیز پاسخ replay همان نتیجه‌ی ایجاد را بازمی‌گرداند و hold تازه‌ای نمی‌سازد.

## Scope و fingerprint

Scope پایگاه داده کلید مرکب `(actor_id, operation, idempotency_key)` است. Operation فعلی `Booking.Reservations.Create` است. Actor از header موجود می‌آید؛ کلید idempotency نه Actor را جایگزین می‌کند و نه مجوزدهی ایجاد می‌کند.

`ReservationIdempotency.ComputeFingerprint` نسخه‌ی `short` شماره‌ی 1 را تولید می‌کند. ترتیب دقیق بایت‌های ورودی SHA-256 چنین است:

1. ASCII رشته‌ی `CinemaTicket.Booking.Reservations.Create` و یک NUL پایانی؛
2. نسخه به صورت 2-byte signed big-endian؛
3. `ScreeningId` به صورت 32 کاراکتر ASCII lowercase از Guid قالب `N`؛
4. تعداد صندلی‌ها به صورت 4-byte big-endian؛
5. هر Seat Guid در قالب lowercase `N` و 32 بایت ASCII، مرتب‌شده با مقایسه‌ی ordinal.

Guid به `Guid.ToByteArray()` سپرده نشده تا تفاوت ترتیب بایت بخش‌های Guid بین نمایش‌ها وارد قرارداد پایدار نشود. تعداد صندلی، مرز مجموعه را قطعی می‌کند. Seat order از نظر معنایی بی‌اثر است؛ seatهای تکراری پیش از رسیدن به Store با validation رد می‌شوند. Screening داخل fingerprint است و در نتیجه استفاده از یک scoped key برای screening دیگر mismatch خواهد بود. این قالب بخشی از قرارداد ذخیره‌سازی است: تغییرش باید نسخه‌ی fingerprint را افزایش دهد و برای نسخه‌های قبلی تصمیم سازگاری روشن داشته باشد.

## تراکنش و PostgreSQL

`BookingStore` مالک تراکنش است، چون claim، EF `SaveChanges`، SQL خام، تغییر صندلی‌ها و ثبت نتیجه باید در یک مرز اتمیک باشند. CQRS pipeline طبق الگوی موجود logging، زمان‌سنجی، validation و اجرای handler را مدیریت می‌کند. تراکنش این workflow به DbContext و SQL ماژول Booking وابسته است و در محدودهٔ همان ماژول باقی می‌ماند.

سطح isolation پیش‌فرض PostgreSQL یعنی `Read Committed` کافی است: uniqueness روی scope مرجع نهایی claim است، و `INSERT ... ON CONFLICT` با رقیب روی همان کلید هماهنگ می‌شود. PostgreSQL در این سطح هر statement را با snapshot تازه اجرا می‌کند و `ON CONFLICT` می‌تواند درباره‌ی ردیفی که در snapshot اولیه قابل مشاهده نیست، منتظر نتیجه‌ی transaction دیگر بماند. [مستند PostgreSQL درباره‌ی Transaction Isolation](https://www.postgresql.org/docs/current/transaction-iso.html) و [INSERT / ON CONFLICT](https://www.postgresql.org/docs/current/sql-insert.html) جزئیات را توضیح می‌دهند.

طرح ساده‌شده‌ی claim در Store:

```sql
INSERT INTO booking.reservation_idempotency
    (actor_id, operation, idempotency_key, fingerprint_version,
     request_fingerprint, created_at_utc)
VALUES (@actor, @operation, @key, @version, @fingerprint, clock_timestamp())
ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING;
```

سپس Store ردیف claim را در همان transaction می‌خواند، fingerprint/version را مقایسه می‌کند و اگر کامل‌شده باشد DTO ذخیره‌شده را replay می‌کند. برای درخواست جدید، صندلی‌ها با ترتیب پایدار قفل می‌شوند، رزرو و linkهای صندلی نوشته می‌شوند، مالکیت inventory به‌صورت conditional update تغییر می‌کند و نتیجه در همان ردیف idempotency ثبت می‌شود. در انتها transaction commit می‌شود. این DMLها parameterized هستند؛ request body خام یا arbitrary HTTP headers ذخیره نمی‌شوند.

در `BookingStore.ReserveAsync`، پس از نوشتن صندلی‌ها و اجرای دستور ثبت نتیجه، شرط زیر پیش از commit بررسی می‌شود.

```csharp
if (completed != 1) throw new InvalidOperationException("Idempotency completion lost its transactional claim.");

await transaction.CommitAsync(token);
return Result<ReservationDto>.Success(ToDto(hold));
```

جدول `booking.reservation_idempotency` کمترین داده‌ی لازم را نگه می‌دارد: scope، نسخه و 32-byte fingerprint، زمان ایجاد/تکمیل، شناسه‌ی رزرو، screening، seat IDs و timestampهای اصلی رزرو. کلید اصلی scope یکتا است؛ check constraintها طول و فرمت کلید، اندازه‌ی fingerprint و کامل یا ناتمام بودن result را محدود می‌کنند. FK به رزرو از result یتیم جلوگیری می‌کند. trigger constraint deferred تضمین می‌کند claim ناتمام تا commit باقی نماند.

`INSERT ... ON CONFLICT` جایگزین check-then-insert ساده است. الگوی «اول SELECT، بعد INSERT» بدون uniqueness هم‌زمانی را نمی‌بندد: دو connection می‌توانند هر دو عدم وجود را ببینند. حتی با unique key، در نهایت یکی باید conflict را مدیریت کند؛ atomic upsert این نقطه را شفاف و database-authoritative می‌کند.

### EF Core و SQL خام

`SaveChanges` وقتی تنها یک فراخوانی باشد، برای نوشته‌های همان فراخوانی transaction می‌سازد. اما این endpoint چند statement EF و SQL خام را در یک workflow دارد، پس transaction صریح لازم است. یک connection/context scoped و transaction واحد اجازه می‌دهد commandهای EF و SQL خام به همان مرز بپیوندند. EF Core وقتی `SaveChanges` داخل transaction موجود اجرا می‌شود معمولاً savepoint می‌سازد و در صورت شکست می‌تواند به آن برگردد؛ rollback به savepoint، کل reservation workflow را commit نمی‌کند. سیاست این workflow برای رد یا شکست پیش از commit، rollback کل transaction است. جزئیات provider را در [راهنمای Transactionهای EF Core](https://learn.microsoft.com/en-us/ef/core/saving/transactions) ببینید.

در نتیجه، خطا بعد از نوشتن reservation ولی پیش از تکمیل idempotency باید هر دو را rollback کند؛ خطا پس از ثبت result ولی پیش از commit نیز هر دو را rollback می‌کند. Transaction ownership به لایه‌ای داده شده که هر دو شکل write را می‌بیند. هیچ transaction محیطی برای کل برنامه یا transaction توزیع‌شده‌ی بین ماژول‌ها ایجاد نشده است.

### خطای مورد انتظار و خطای زیرساخت

Validation، mismatch و seat unavailable نتیجه‌های مورد انتظار `Result` هستند؛ mapping وضعیت HTTP در Presentation می‌ماند. Timeout رقابت claim به `503 Booking.Idempotency.Busy` نگاشت می‌شود. خطای غیرمنتظره‌ی PostgreSQL نباید به متن خام exception یا داده‌ی حساس درخواست در پاسخ تبدیل شود؛ Host boundary مسئول log یک‌باره با context ساختاریافته است. Cancellation به فراخوانی‌های DB پاس داده می‌شود. در commit مبهم retry خودکار write نمی‌زنیم: client با همان key retry می‌کند و state پایدار تعیین می‌کند commit اتفاق افتاده یا نه.

## Replay، commit نامعلوم و تضمین‌ها

اگر PostgreSQL commit کند ولی HTTP response در شبکه گم شود، retry در scope یکسان به ردیف کامل‌شده می‌رسد و نتیجه‌ی همان رزرو را می‌خواند. اگر DB commit نکرده باشد، transaction claim را هم rollback کرده و retry می‌تواند fresh execution انجام دهد. اگر اتصال هنگام commit قطع شود، client یا Host نمی‌تواند تنها از روی exception بداند commit پایدار شده یا نه. قاعده‌ی امن این است که همان کلید و همان semantic request دوباره ارسال شود؛ خود Booking خودکار یک write تازه را retry نمی‌کند.

تا پیش از commit، بقیه‌ی transactionها claim ناتمام را نمی‌بینند. حتی اگر process پس از insert claim از کار بیفتد، connection close باعث rollback می‌شود. check constraint trigger نیز جلوی commit ردیف ناتمام را می‌گیرد. قفل uniqueness باعث می‌شود درخواست هم‌زمان برای همان scope صبر کند و سپس نتیجه‌ی برنده را ببیند، یا پس از lock timeout `Busy` بگیرد. Business rejection موفقیت پایدار ثبت نمی‌کند؛ پس کلید mismatch protection را فقط برای کلیدهای موفق و retained می‌دهد.

## Retention

Cleanup فعلی، claimهای موفق با `completed_at_utc` قدیمی‌تر از 24 ساعت را در batch محدود و با `FOR UPDATE SKIP LOCKED` حذف می‌کند. مقایسه از PostgreSQL `statement_timestamp()` استفاده می‌کند. مدت reservation حداکثر 30 دقیقه است و مقدار پیش‌فرض 5 دقیقه؛ 24 ساعت پنجره‌ی retry موفق را از بیشینه‌ی hold جدا می‌کند. راه‌اندازی Worker اختیاری است؛ اگر فعال شود، cleanup با اندازه‌ی batch محدود اجرا می‌شود.

حذف ردیف پایان ضمانت deduplication برای آن scope/key است. پس از حذف، همان key می‌تواند اجرای جدید بسازد، اگر صندلی‌ها در دسترس باشند. نگهداری نامحدود هم رایگان نیست: ایندکس و جدول رشد می‌کنند و داده‌ی replay برای همیشه زنده می‌ماند. قرارداد client باید بازه‌ی retry را با retention هماهنگ کند؛ این پیاده‌سازی پاسخ را دست‌کم 24 ساعت پس از completion نگه می‌دارد، اما چون cleanup دوره‌ای است ممکن است مدت بیشتری بماند.

## Lease و Fencing در آزمایش test-only

`BookingLeaseFencingExperiment` یک schema تصادفی در PostgreSQL test database می‌سازد و پس از test آن را حذف می‌کند. جدول آزمایش تنها شامل WorkKey، Owner، `lease_expires_at`، token افزایشی، state و زمان completion است. این جدول و الگوریتم، production code نیستند و با reservation endpoint ارتباط ندارند.

هر دور رقابت یک connection winner را در transaction باز نگه می‌دارد. هشت connection مستقل claim یکسان را اجرا می‌کنند. تست تا زمانی که `pg_stat_activity` و `pg_blocking_pids(pid)` نشان دهند هر هشت contender پشت winner منتظرند، winner را commit نمی‌کند. بنابراین نتیجه به sleep حدسی وابسته نیست. تمام timestampها با `clock_timestamp()` ساخته می‌شوند؛ انقضا هم با update SQL صریح به `clock_timestamp() - interval '1 second'` آماده می‌شود.

SQL claim آزمایشی:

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

پس از commit اولیه، همهٔ connectionهای آن مرحله بسته می‌شوند و یک connection تازه ردیف Processing را می‌بیند. این وضعیت، توقف پردازش پیش از تکمیل را شبیه‌سازی می‌کند. پس از آماده کردن زمان انقضا در PostgreSQL، یک transaction برنده و هشت contender دوباره برای takeover وارد رقابت می‌شوند. متدهای Complete و Renew روی WorkKey، Owner، FencingToken و state شرط دارند و مهلت lease را نیز بررسی می‌کنند. پس از takeover، درخواست‌های owner قدیمی صفر ردیف را تغییر می‌دهند.

**خروجی اجرای نهایی روی PostgreSQL 18.7**

```text
ContendersPerRace=8; InitialWinners=1; InitialFence=1;
PersistedProcessingSurvivedConnectionDisposal=true;
TakeoverWinners=1; TakeoverFence=2; StaleCompleteAffectedRows=0;
StaleRenewalAffectedRows=0; CurrentOwnerRenewAffectedRows=1;
CurrentOwnerCompleteAffectedRows=1; FinalState=completed.
```

**SQL ثبت‌شده از اجرای PostgreSQL**

```sql
INSERT INTO booking.reservation_idempotency
    (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
VALUES (@p0, @p1, @p2, @p3, @p4, clock_timestamp())
ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING
```

```sql
UPDATE booking.reservation_idempotency
SET completed_at_utc = clock_timestamp(), reservation_id = @p0, screening_id = @p1,
    seat_ids = @p2, original_created_at_utc = @p3, original_expires_at_utc = @p4
WHERE actor_id = @p5 AND operation = @p6 AND idempotency_key = @p7
  AND completed_at_utc IS NULL
```

لاگ مقادیر actor، کلید، fingerprint و شناسه‌ها را پوشانده است. شمارهٔ هر parameter فقط در محدودهٔ همان statement معنا دارد.

Lease فقط اجازه‌ی زمان‌بندی را مدیریت می‌کند؛ خودش جلوگیری از کار تکراری را تضمین نمی‌کند. Worker قدیمی ممکن است بعد از expiry همچنان در حال کار باشد. Fencing token زمانی مفید است که منبع نهایی اثر، token را ذخیره و مقدار قدیمی‌تر را رد کند. این آزمایش فقط PostgreSQL row را محافظت می‌کند؛ اگر worker قبل از تکمیل به provider خارجی درخواست بفرستد، provider باید idempotency key داشته باشد یا اثرش reconcile شود. PostgreSQL برای رفتار lock و concurrency به [Explicit Locking](https://www.postgresql.org/docs/current/explicit-locking.html) و [Concurrency Control](https://www.postgresql.org/docs/current/mvcc.html) مراجعه می‌کند.

## Exactly-once delivery و side effects

شبکه و broker معمولاً اجازه نمی‌دهند فرستنده مطمئن شود که acknowledgement گم‌شده به معنی اجرا نشدن است. تحویل ممکن است at-least-once باشد. پایگاه داده‌ی محلی می‌تواند unique scope و transaction را برای یک اثر محلی فراهم کند؛ این یعنی «اثر کسب‌وکار محلی یک‌بار در آن scope»، نه «پیام یک‌بار تحویل شده» و نه «تراکنش جهانی دقیقاً یک‌بار». ایمیل، درگاه پرداخت، فایل، یا سرویس دیگر خارج از transaction PostgreSQL است. برای آن‌ها operation identity سمت provider، Outbox/Inbox، reconciliation یا compensation لازم است. در این Phase درگاه واقعی، Outbox/Inbox و Saga پیاده نشده‌اند.

قرارداد تأیید فعلی، رزروی را که قبلاً Confirmed شده رد می‌کند. در فاز پرداخت، receipt معتبر باید به یک شناسهٔ پایدار از عملیات پرداخت و رزرو متصل شود. retry همان عملیات معتبر می‌تواند نتیجهٔ ثبت‌شده را برگرداند. پرداخت دیگری برای همان رزرو نیاز به reconciliation دارد. پرداخت ثبت‌شده برای رزرو منقضی نیز به فرایند compensation مانند void یا refund با هویت عملیاتی خودش نیاز دارد.

## پرسش‌های Senior / Tech Lead / Architect

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ [Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md) دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

## نتیجهٔ آزمون و محدودیت

در اجرای نهایی، ۱۹۸ تست شامل ۷۲ تست PostgreSQL با موفقیت گذشتند و هیچ تستی skip نشد. در تست رقابت، ۱۲ درخواست هم‌هویت در نهایت پاسخ یک رزرو را گرفتند. در تست خطای پس از commit، PostgreSQL پاسخ COMMIT را داده بود و یک interceptor آزمایشی خطا ایجاد کرد. درخواست تازه همان شناسه و timestampهای ثبت‌شده را بازیابی کرد. قطع واقعی ارتباط در لحظهٔ acknowledgement و هماهنگی با provider خارجی خارج از شرایط این آزمایش بودند. [گزارش اجرای فاز](../phases/PHASE-02-IDEMPOTENCY.md#verification-report)
