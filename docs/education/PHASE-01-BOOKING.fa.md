<div dir="rtl" lang="fa">

# فاز یک · رزرو صندلی و هم‌زمانی

این گزارش را با یک خرید چندصندلی بخوان. ابتدا مشخص کن <span dir="ltr">Booking</span> صندلی‌های هر سانس را از کجا می‌گیرد. سپس یک درخواست موفق و یک درخواست هم‌پوشان را تا قفل ردیف، ثبت رزرو و آزاد شدن صندلی دنبال کن. هنگام مرور جدول نخست، کنار هر تغییر وضعیت بنویس کدام ماژول حق ثبت آن را دارد. [درس‌های دوره](../../LEARNING.fa.md) مسیر تمرین این رفتارها را نشان می‌دهند.

## مرز مالکیت و وضعیت‌ها

<span dir="ltr">Catalog</span> چیدمان فیزیکی سالن را نگه می‌دارد. <span dir="ltr">Scheduling</span> هنگام ساخت نمایش، مشخصات صندلی‌های فعال را به صورت <span dir="ltr">snapshot</span> ثبت می‌کند. <span dir="ltr">Booking</span> با یک فراخوانی همگام از <span dir="ltr">`IScreeningSnapshotReader`</span> نسخهٔ ثابت را می‌گیرد و سپس موجودی را در تراکنش مستقل خودش می‌سازد. شناسهٔ نمایش و شناسهٔ صندلی در <span dir="ltr">Booking</span> ارجاع‌های منطقی هستند. کلیدهای خارجی فقط به جدول‌های <span dir="ltr">schema</span> خود <span dir="ltr">Booking</span> اشاره می‌کنند.

نشانگر موجودی برای هر نمایش یکتا است. همان تراکنشی که نشانگر را ایجاد می‌کند همهٔ صندلی‌ها را اضافه می‌کند. درخواست دوم پس از پایان تراکنش اول می‌تواند همان <span dir="ltr">snapshot</span> را دوباره بپذیرد یا تغییر محتوا را به صورت <span dir="ltr">Conflict</span> گزارش کند. هیچ‌یک از این دو مسیر وضعیت جاری صندلی‌ها را بازنویسی نمی‌کند.

| عملیات | پیش‌شرط | وضعیت رزرو | وضعیت صندلی |
| --- | --- | --- | --- |
| رزرو | همهٔ صندلی‌ها در همین نمایش <span dir="ltr">Available</span> هستند | <span dir="ltr">Held</span> | <span dir="ltr">Held</span> |
| تأیید داخلی | رزرو <span dir="ltr">Held</span> است، مهلت باقی مانده و مالک هر صندلی همان رزرو است | <span dir="ltr">Confirmed</span> | <span dir="ltr">Booked</span> |
| انقضا | رزرو <span dir="ltr">Held</span> است و مهلت رسیده است | <span dir="ltr">Expired</span> | <span dir="ltr">Available</span> برای صندلی‌های تحت مالکیت آن رزرو |

رابطهٔ تاریخی رزرو با صندلی‌ها پس از انقضا باقی می‌ماند. مالک جاری صندلی با آن رابطه فرق دارد. هنگام خواندن وضعیت رزرو، شناسهٔ <span dir="ltr">actor</span> به همراه شناسهٔ رزرو جست‌وجو می‌شود. در <span dir="ltr">HTTP</span>، مقدار <span dir="ltr">`X-Actor-Id`</span> جایگزین آموزشی هویت احراز‌شده است و فرستنده می‌تواند آن را انتخاب کند. تأیید از قرارداد داخلی <span dir="ltr">`IReservationConfirmation`</span> در دسترس است و مسیر <span dir="ltr">HTTP</span> ندارد. در فاز پرداخت، فراخوانی این قرارداد به یک تصمیم معتبر پرداخت وابسته خواهد بود.

## <span dir="ltr">Race Condition</span> و <span dir="ltr">Lost Update</span>

فرض کنید دو تراکنش صندلی <span dir="ltr">A1</span> را <span dir="ltr">Available</span> می‌بینند. هر دو نتیجه می‌گیرند که می‌توانند آن را نگه دارند. اگر هر دو پس از این خواندن تنها با شرط شناسه بنویسند، <span dir="ltr">PostgreSQL</span> دو نوشتن را به ترتیب انجام می‌دهد و نوشتن دوم مقدار اول را می‌پوشاند. این <span dir="ltr">Lost Update</span> می‌تواند دو پاسخ موفق برای یک صندلی ایجاد کند. قفل داخلی خود <span dir="ltr">UPDATE</span> جلوی بازنویسی تصمیم قدیمی برنامه را نمی‌گیرد.

در **<span dir="ltr">Optimistic Concurrency</span>** همان نسخه‌ای که خوانده‌ایم در شرط نوشتن می‌آید. اگر نسخه عوض شده باشد، هیچ ردیفی تغییر نمی‌کند و <span dir="ltr">caller</span> باید وضعیت را دوباره ارزیابی کند. این راه برای رقابت کم ساده است. زیر رقابت شدید هزینهٔ خواندن و آماده‌سازی در درخواست‌های بازنده تکرار می‌شود.

در **<span dir="ltr">Pessimistic Concurrency</span>** رکوردهای مقصد ابتدا قفل می‌شوند و تصمیم با مقادیر معتبر پس از قفل گرفته می‌شود. این انتخاب انتظار را به ابتدای بخش حساس منتقل می‌کند. در فاز یک، <span dir="ltr">Booking</span> این روش را با **<span dir="ltr">Atomic Conditional Update</span>** ترکیب می‌کند. پیش از هر تغییر، صندلی‌ها در ترتیب <span dir="ltr">UUID</span> خود <span dir="ltr">PostgreSQL</span> قفل می‌شوند. سپس <span dir="ltr">UPDATE</span> شرط وضعیت و تعداد ردیف‌های تغییرکرده را بررسی می‌کند. شرط به خود نوشتن متصل است و اختلاف تعداد باعث می‌شود مجموعهٔ صندلی‌ها به شکل ناقص <span dir="ltr">commit</span> نشود.

## <span dir="ltr">MVCC</span> و سطح ایزولیشن

<span dir="ltr">MVCC</span> به خواننده اجازه می‌دهد بر اساس <span dir="ltr">snapshot</span> مناسب، نسخهٔ <span dir="ltr">commit</span> شدهٔ ردیف را ببیند. کاربر ممکن است در <span dir="ltr">availability</span> مقدار <span dir="ltr">Available</span> را ببیند و یک لحظه بعد هنگام رزرو 409 دریافت کند، چون تراکنش دیگری بین خواندن و نوشتن مالکیت را ثبت کرده است.

- در **<span dir="ltr">Read Committed</span>** هر <span dir="ltr">statement</span> دید جداگانه‌ای به داده‌های <span dir="ltr">commit</span> شده دارد. یک <span dir="ltr">SELECT</span> قفل‌دار ممکن است منتظر نویسنده بماند و پس از پایان آن، نسخهٔ جدید ردیف را بگیرد. <span dir="ltr">Booking</span> در همین سطح با ترتیب صریح قفل و شرط‌های نوشتن کار می‌کند.
- در **<span dir="ltr">Repeatable Read</span>** دید تراکنش پایدار است. <span dir="ltr">PostgreSQL</span> در مواجهه با تغییر هم‌زمان بعضی ردیف‌ها می‌تواند خطای <span dir="ltr">serialization</span> بدهد، زیرا نوشتن با <span dir="ltr">snapshot</span> قبلی سازگار نیست. پایداری <span dir="ltr">snapshot</span> به تنهایی همهٔ قواعد چندردیفی را تضمین نمی‌کند.
- در **<span dir="ltr">Serializable</span>** <span dir="ltr">PostgreSQL</span> وابستگی‌های خواندن و نوشتن را نیز دنبال می‌کند. یک ترتیب نامعتبر می‌تواند به <span dir="ltr">SQLSTATE</span> <span dir="ltr">`40001`</span> منجر شود. طراحی عملی باید در صورت <span dir="ltr">retry</span>، کل تراکنش و تصمیم آن را بازسازی کند و بین <span dir="ltr">rollback</span> قطعی و نتیجهٔ نامعلوم <span dir="ltr">commit</span> فرق بگذارد. [سطوح ایزولیشن در <span dir="ltr">PostgreSQL 18</span>](https://www.postgresql.org/docs/18/transaction-iso.html)

## زمان، قفل و بازیابی

مهلت با ساعت <span dir="ltr">PostgreSQL</span> تعیین می‌شود. تأیید تنها وقتی معتبر است که زمان مشاهده‌شده بعد از گرفتن قفل‌های لازم از <span dir="ltr">`ExpiresAtUtc`</span> کوچک‌تر باشد. در لحظهٔ برابری، رزرو قابل انقضا است. <span dir="ltr">`now()`</span> در <span dir="ltr">PostgreSQL</span> معادل زمان آغاز تراکنش است، بنابراین برای تصمیمی که ممکن است پس از انتظار روی قفل گرفته شود کافی نیست. <span dir="ltr">`statement_timestamp()`</span> برای انتخاب ثابت کار یک <span dir="ltr">statement</span> مناسب است و <span dir="ltr">`clock_timestamp()`</span> زمان واقعی تصمیم بعد از انتظار را می‌دهد. [توابع زمانی <span dir="ltr">PostgreSQL</span>](https://www.postgresql.org/docs/18/functions-datetime.html#FUNCTIONS-DATETIME-CURRENT)

<span dir="ltr">`FOR UPDATE SKIP LOCKED`</span> برای پردازش صف انقضا است. اگر <span dir="ltr">worker</span> دیگری رزرو را گرفته باشد، این <span dir="ltr">worker</span> می‌تواند مورد بعدی را انتخاب کند. <span dir="ltr">Booking</span> برای خود رزرو صندلی از انتظار و ارزیابی دوباره استفاده می‌کند. بنابراین صندلی صرفاً به‌خاطر در اختیار بودن موقتی قفل، به عنوان ردیف مفقود تلقی نمی‌شود. [گزینه‌های قفل در <span dir="ltr">SELECT</span>](https://www.postgresql.org/docs/18/sql-select.html#SQL-FOR-UPDATE-SHARE)

تأیید و انقضا ابتدا رکورد رزرو را می‌گیرند و سپس صندلی‌ها را به ترتیب ثابت می‌گیرند. رزرو تازه روی صندلی‌های خودش قفل می‌گیرد و رزرو جدید می‌سازد. ترتیب ثابت، چرخهٔ قابل پیش‌بینی ناشی از گرفتن صندلی‌های مشترک در ترتیب معکوس را برطرف می‌کند. <span dir="ltr">deadlock</span> ناشی از مسیرهای <span dir="ltr">SQL</span> دیگر همچنان ممکن است و <span dir="ltr">PostgreSQL</span> یکی از تراکنش‌ها را با <span dir="ltr">`40P01`</span> خاتمه می‌دهد. [قفل ردیفی و <span dir="ltr">deadlock</span>](https://www.postgresql.org/docs/18/explicit-locking.html)

رزرو و صندلی‌های آن در یک تراکنش تغییر می‌کنند. با قطع فرایند قبل از <span dir="ltr">commit</span>، <span dir="ltr">PostgreSQL</span> تراکنش باز را <span dir="ltr">rollback</span> می‌کند و کارگر بعدی رزرو پایدار را دوباره می‌بیند. اگر اتصال هنگام <span dir="ltr">commit</span> قطع شود، ممکن است <span dir="ltr">commit</span> انجام شده باشد و پاسخ به برنامه نرسیده باشد. کد نباید این خطا را به 409 تبدیل کند یا عملیات را کورکورانه تکرار کند. لغو درخواست از مسیر <span dir="ltr">cancellation</span> به <span dir="ltr">SQL</span> می‌رسد و تضمینی دربارهٔ نتیجهٔ یک <span dir="ltr">commit</span> از قبل ارسال‌شده نمی‌دهد.

قفل <span dir="ltr">Redis</span> به تنهایی نمی‌تواند <span dir="ltr">commit</span> پایگاه داده و پایان <span dir="ltr">lease</span> را در یک تراکنش قرار دهد. اگر <span dir="ltr">lease</span> منقضی شود و دارندهٔ قبلی همچنان بنویسد، برای جلوگیری از اثر <span dir="ltr">stale writer</span> باید پایگاه داده شرط مالکیت یا <span dir="ltr">fencing</span> را بررسی کند. در این پیاده‌سازی خود ردیف <span dir="ltr">PostgreSQL</span> محل ثبت مالکیت و کنترل رقابت است. همچنین عمداً کل نمایش یک <span dir="ltr">aggregate</span> قابل‌تغییر با <span dir="ltr">concurrency token</span> مشترک نیست. دو درخواست روی صندلی‌های جداگانه نیازی به رقابت برای یک <span dir="ltr">token</span> مشترک ندارند.

## نمونه از پیاده‌سازی

در <span dir="ltr">`Booking.Domain/Reservation.cs`</span>، تأیید فقط از <span dir="ltr">Held</span> و پیش از <span dir="ltr">deadline</span> انجام می‌شود. <span dir="ltr">`BookingStore`</span> این تصمیم را زیر قفل می‌گیرد و سپس همان پیش‌شرط‌ها را در <span dir="ltr">SQL</span> بررسی می‌کند.

<div dir="ltr" align="left">

```csharp
if (Status != ReservationStatus.Held || nowUtc >= ExpiresAtUtc) return false;
Status = ReservationStatus.Confirmed;
return true;
```

</div>

در <span dir="ltr">`Booking.Infrastructure/BookingStore.cs`</span>، ذخیرهٔ رزرو و رابطهٔ صندلی‌ها قبل از تغییر وضعیت صندلی‌ها اجرا می‌شود. این بخش پس از <span dir="ltr">UPDATE</span> شرطی مشخص می‌کند که آیا تراکنش حق <span dir="ltr">commit</span> دارد.

<div dir="ltr" align="left">

```csharp
if (changed != orderedSeatIds.Length)
    return Result<ReservationDto>.Failure(new Error("Booking.Seats.Unavailable", "One or more requested seats are unavailable.", ErrorType.Conflict));

await transaction.CommitAsync(token);
return Result<ReservationDto>.Success(ToDto(hold));
```

</div>

### <span dir="ltr">SQL</span> ثبت‌شده در اجرای <span dir="ltr">PostgreSQL</span>

این دستورات از لاگ اجرای تست یکپارچه برداشته شده‌اند. پارامترها در لاگ به شکل <span dir="ltr">placeholder</span> ثبت شدند و هیچ مقدار <span dir="ltr">actor</span> یا شناسهٔ واقعی در نمونه نیامده است. شمارهٔ یک پارامتر فقط در محدودهٔ همان <span dir="ltr">statement</span> معنا دارد.

<div dir="ltr" align="left">

```sql
SELECT screening_id, seat_id, number, row_number, position, category, availability, current_reservation_id
FROM booking.inventory_seats
WHERE screening_id = @p0 AND seat_id = ANY (@p1)
ORDER BY seat_id
FOR NO KEY UPDATE
```

</div>

<div dir="ltr" align="left">

```sql
UPDATE booking.inventory_seats
SET availability = @p0, current_reservation_id = @p1
WHERE screening_id = @p2 AND seat_id = ANY (@p3)
  AND availability = @p4 AND current_reservation_id IS NULL
```

</div>

<div dir="ltr" align="left">

```sql
SELECT id, screening_id, actor_id, created_at_utc, expires_at_utc, status
FROM booking.reservations
WHERE status = 0 AND expires_at_utc <= statement_timestamp()
ORDER BY expires_at_utc, id
LIMIT 1
FOR UPDATE SKIP LOCKED
```

</div>

<div dir="ltr" align="left">

```sql
UPDATE booking.inventory_seats SET availability = @p0, current_reservation_id = NULL
WHERE screening_id = @p1 AND seat_id = ANY (@p2)
  AND current_reservation_id = @p3 AND availability = @p4
```

</div>

<span dir="ltr">`status = 0`</span> در کوئری <span dir="ltr">worker</span> به <span dir="ltr">Held</span> در <span dir="ltr">enum</span> رزرو اشاره می‌کند. <span dir="ltr">Held</span> در <span dir="ltr">enum</span> صندلی مقدار ۱ دارد. <span dir="ltr">predicate</span> ثابتِ <span dir="ltr">claim</span> با شرط <span dir="ltr">index</span> جزئی بر <span dir="ltr">`(expires_at_utc, id)`</span> منطبق است. عملیات آزادسازی از شرط مستقل <span dir="ltr">`current_reservation_id`</span> برای مالکیت استفاده می‌کند. [شاخص‌های جزئی <span dir="ltr">PostgreSQL</span>](https://www.postgresql.org/docs/18/indexes-partial.html)

## نتیجهٔ آزمایش هم‌زمانی

تست <span dir="ltr">`BookingConcurrencyExperiment`</span> در پروژهٔ <span dir="ltr">IntegrationTests</span> هر روش را روی یک ردیف آزمایشی جدا از جدول‌های اصلی <span dir="ltr">Booking</span> اجرا کرد. اجرا شامل پنج موج با ۱۲ درخواست برای یک صندلی بود. هر روش ۶۰ نمونه داشت. <span dir="ltr">PostgreSQL 18.7</span> در <span dir="ltr">Docker</span> داخل <span dir="ltr">WSL2</span> و روی <span dir="ltr">tmpfs</span> اجرا شد. کلاینت <span dir="ltr">Windows 11</span> و ‎<span dir="ltr">.NET 10.0.16</span> روی <span dir="ltr">Intel i5-12400</span> با ۶ هسته و ۱۲ <span dir="ltr">CPU</span> منطقی بود. سقف <span dir="ltr">pool</span> برابر ۴۰ اتصال بود.

| روش | پاسخ موفق | <span dir="ltr">Conflict</span> | تلاش در ثانیه | <span dir="ltr">P50 / P95 / P99</span> بر حسب <span dir="ltr">ms</span> |
| --- | ---: | ---: | ---: | --- |
| <span dir="ltr">Read-then-write</span> ساده | 60 | 0 | 344.1 | 2.19 / 89.36 / 92.67 |
| <span dir="ltr">Optimistic token</span> | 5 | 55 | 2973.3 | 1.97 / 5.37 / 5.42 |
| <span dir="ltr">Pessimistic row lock</span> | 5 | 55 | 1509.2 | 4.36 / 8.24 / 9.29 |
| <span dir="ltr">Atomic conditional update</span> | 5 | 55 | 5669.3 | 0.91 / 1.17 / 1.29 |

روش ساده در هر موج به ۱۲ درخواست پاسخ موفق داد، در حالی که یک صندلی از حالت آزاد خارج شد. هر سه روش دیگر به ازای هر موج دقیقاً یک موفقیت و یازده <span dir="ltr">Conflict</span> داشتند. هیچ خطای پیش‌بینی‌نشده، <span dir="ltr">deadlock</span> یا <span dir="ltr">serialization failure</span> ثبت نشد. مشاهده‌گر برای <span dir="ltr">row lock</span>، ۲۳ نمونهٔ <span dir="ltr">backend</span> در حال انتظار ثبت کرد. نمونه‌برداری تقریباً هر ۱۰ میلی‌ثانیه انجام شد و انتظارهای کوتاه‌تر می‌توانند بین نمونه‌ها بمانند.

اندازه‌گیری <span dir="ltr">wall time</span> شامل <span dir="ltr">checkout</span> اتصال، هماهنگی درخواست‌ها، <span dir="ltr">reset</span> و بررسی وضعیت بود. روش ساده اول اجرا شد و هزینهٔ <span dir="ltr">pool</span> سرد در نتایجش دیده می‌شود. در روش <span dir="ltr">UPDATE</span> شرطی، درخواست‌های بازنده با یک <span dir="ltr">statement</span> پاسخ گرفتند. در روش قفل‌دار، خواندن وضعیت و نگه داشتن <span dir="ltr">transaction</span> مسیر متفاوتی به وجود آورد. این اندازه‌گیری به رقابت روی یک ردیف محدود است. رزرو واقعی این پروژه باید مالکیت، تاریخچه، چند صندلی و <span dir="ltr">rollback</span> را هم مدیریت کند. [گزارش کامل فاز](../phases/PHASE-01-BOOKING.md#educational-experiment)

## پرسش‌های مصاحبه

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ <span dir="ltr">[Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md)</span> دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.

</div>
