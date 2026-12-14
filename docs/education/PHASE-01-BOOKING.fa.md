# فاز یک · رزرو صندلی و هم‌زمانی

## مرز مالکیت و وضعیت‌ها

Catalog چیدمان فیزیکی سالن را نگه می‌دارد. Scheduling هنگام ساخت نمایش، مشخصات صندلی‌های فعال را به صورت snapshot ثبت می‌کند. Booking با یک فراخوانی همگام از `IScreeningSnapshotReader` نسخهٔ ثابت را می‌گیرد و سپس موجودی را در تراکنش مستقل خودش می‌سازد. شناسهٔ نمایش و شناسهٔ صندلی در Booking ارجاع‌های منطقی هستند. کلیدهای خارجی فقط به جدول‌های schema خود Booking اشاره می‌کنند.

نشانگر موجودی برای هر نمایش یکتا است. همان تراکنشی که نشانگر را ایجاد می‌کند همهٔ صندلی‌ها را اضافه می‌کند. درخواست دوم پس از پایان تراکنش اول می‌تواند همان snapshot را دوباره بپذیرد یا تغییر محتوا را به صورت Conflict گزارش کند. هیچ‌یک از این دو مسیر وضعیت جاری صندلی‌ها را بازنویسی نمی‌کند.

| عملیات | پیش‌شرط | وضعیت رزرو | وضعیت صندلی |
| --- | --- | --- | --- |
| رزرو | همهٔ صندلی‌ها در همین نمایش Available هستند | Held | Held |
| تأیید داخلی | رزرو Held است، مهلت باقی مانده و مالک هر صندلی همان رزرو است | Confirmed | Booked |
| انقضا | رزرو Held است و مهلت رسیده است | Expired | Available برای صندلی‌های تحت مالکیت آن رزرو |

رابطهٔ تاریخی رزرو با صندلی‌ها پس از انقضا باقی می‌ماند. مالک جاری صندلی با آن رابطه فرق دارد. هنگام خواندن وضعیت رزرو، شناسهٔ actor به همراه شناسهٔ رزرو جست‌وجو می‌شود. در HTTP، مقدار `X-Actor-Id` جایگزین آموزشی هویت احراز‌شده است و فرستنده می‌تواند آن را انتخاب کند. تأیید از قرارداد داخلی `IReservationConfirmation` در دسترس است و مسیر HTTP ندارد. در فاز پرداخت، فراخوانی این قرارداد به یک تصمیم معتبر پرداخت وابسته خواهد بود.

## Race Condition و Lost Update

فرض کنید دو تراکنش صندلی A1 را Available می‌بینند. هر دو نتیجه می‌گیرند که می‌توانند آن را نگه دارند. اگر هر دو پس از این خواندن تنها با شرط شناسه بنویسند، PostgreSQL دو نوشتن را به ترتیب انجام می‌دهد و نوشتن دوم مقدار اول را می‌پوشاند. این Lost Update می‌تواند دو پاسخ موفق برای یک صندلی ایجاد کند. قفل داخلی خود UPDATE جلوی بازنویسی تصمیم قدیمی برنامه را نمی‌گیرد.

در **Optimistic Concurrency** همان نسخه‌ای که خوانده‌ایم در شرط نوشتن می‌آید. اگر نسخه عوض شده باشد، هیچ ردیفی تغییر نمی‌کند و caller باید وضعیت را دوباره ارزیابی کند. این راه برای رقابت کم ساده است. زیر رقابت شدید هزینهٔ خواندن و آماده‌سازی در درخواست‌های بازنده تکرار می‌شود.

در **Pessimistic Concurrency** رکوردهای مقصد ابتدا قفل می‌شوند و تصمیم با مقادیر معتبر پس از قفل گرفته می‌شود. این انتخاب انتظار را به ابتدای بخش حساس منتقل می‌کند. در فاز یک، Booking این روش را با **Atomic Conditional Update** ترکیب می‌کند. پیش از هر تغییر، صندلی‌ها در ترتیب UUID خود PostgreSQL قفل می‌شوند. سپس UPDATE شرط وضعیت و تعداد ردیف‌های تغییرکرده را بررسی می‌کند. شرط به خود نوشتن متصل است و اختلاف تعداد باعث می‌شود مجموعهٔ صندلی‌ها به شکل ناقص commit نشود.

## MVCC و سطح ایزولیشن

MVCC به خواننده اجازه می‌دهد بر اساس snapshot مناسب، نسخهٔ commit شدهٔ ردیف را ببیند. کاربر ممکن است در availability مقدار Available را ببیند و یک لحظه بعد هنگام رزرو 409 دریافت کند، چون تراکنش دیگری بین خواندن و نوشتن مالکیت را ثبت کرده است.

- در **Read Committed** هر statement دید جداگانه‌ای به داده‌های commit شده دارد. یک SELECT قفل‌دار ممکن است منتظر نویسنده بماند و پس از پایان آن، نسخهٔ جدید ردیف را بگیرد. Booking در همین سطح با ترتیب صریح قفل و شرط‌های نوشتن کار می‌کند.
- در **Repeatable Read** دید تراکنش پایدار است. PostgreSQL در مواجهه با تغییر هم‌زمان بعضی ردیف‌ها می‌تواند خطای serialization بدهد، زیرا نوشتن با snapshot قبلی سازگار نیست. پایداری snapshot به تنهایی همهٔ قواعد چندردیفی را تضمین نمی‌کند.
- در **Serializable** PostgreSQL وابستگی‌های خواندن و نوشتن را نیز دنبال می‌کند. یک ترتیب نامعتبر می‌تواند به SQLSTATE `40001` منجر شود. طراحی عملی باید در صورت retry، کل تراکنش و تصمیم آن را بازسازی کند و بین rollback قطعی و نتیجهٔ نامعلوم commit فرق بگذارد. [سطوح ایزولیشن در PostgreSQL 18](https://www.postgresql.org/docs/18/transaction-iso.html)

## زمان، قفل و بازیابی

مهلت با ساعت PostgreSQL تعیین می‌شود. تأیید تنها وقتی معتبر است که زمان مشاهده‌شده بعد از گرفتن قفل‌های لازم از `ExpiresAtUtc` کوچک‌تر باشد. در لحظهٔ برابری، رزرو قابل انقضا است. `now()` در PostgreSQL معادل زمان آغاز تراکنش است، بنابراین برای تصمیمی که ممکن است پس از انتظار روی قفل گرفته شود کافی نیست. `statement_timestamp()` برای انتخاب ثابت کار یک statement مناسب است و `clock_timestamp()` زمان واقعی تصمیم بعد از انتظار را می‌دهد. [توابع زمانی PostgreSQL](https://www.postgresql.org/docs/18/functions-datetime.html#FUNCTIONS-DATETIME-CURRENT)

`FOR UPDATE SKIP LOCKED` برای پردازش صف انقضا است. اگر worker دیگری رزرو را گرفته باشد، این worker می‌تواند مورد بعدی را انتخاب کند. Booking برای خود رزرو صندلی از انتظار و ارزیابی دوباره استفاده می‌کند. بنابراین صندلی صرفاً به‌خاطر در اختیار بودن موقتی قفل، به عنوان ردیف مفقود تلقی نمی‌شود. [گزینه‌های قفل در SELECT](https://www.postgresql.org/docs/18/sql-select.html#SQL-FOR-UPDATE-SHARE)

تأیید و انقضا ابتدا رکورد رزرو را می‌گیرند و سپس صندلی‌ها را به ترتیب ثابت می‌گیرند. رزرو تازه روی صندلی‌های خودش قفل می‌گیرد و رزرو جدید می‌سازد. ترتیب ثابت، چرخهٔ قابل پیش‌بینی ناشی از گرفتن صندلی‌های مشترک در ترتیب معکوس را برطرف می‌کند. deadlock ناشی از مسیرهای SQL دیگر همچنان ممکن است و PostgreSQL یکی از تراکنش‌ها را با `40P01` خاتمه می‌دهد. [قفل ردیفی و deadlock](https://www.postgresql.org/docs/18/explicit-locking.html)

رزرو و صندلی‌های آن در یک تراکنش تغییر می‌کنند. با قطع فرایند قبل از commit، PostgreSQL تراکنش باز را rollback می‌کند و کارگر بعدی رزرو پایدار را دوباره می‌بیند. اگر اتصال هنگام commit قطع شود، ممکن است commit انجام شده باشد و پاسخ به برنامه نرسیده باشد. کد نباید این خطا را به 409 تبدیل کند یا عملیات را کورکورانه تکرار کند. لغو درخواست از مسیر cancellation به SQL می‌رسد و تضمینی دربارهٔ نتیجهٔ یک commit از قبل ارسال‌شده نمی‌دهد.

قفل Redis به تنهایی نمی‌تواند commit پایگاه داده و پایان lease را در یک تراکنش قرار دهد. اگر lease منقضی شود و دارندهٔ قبلی همچنان بنویسد، برای جلوگیری از اثر stale writer باید پایگاه داده شرط مالکیت یا fencing را بررسی کند. در این پیاده‌سازی خود ردیف PostgreSQL محل ثبت مالکیت و کنترل رقابت است. همچنین عمداً کل نمایش یک aggregate قابل‌تغییر با concurrency token مشترک نیست. دو درخواست روی صندلی‌های جداگانه نیازی به رقابت برای یک token مشترک ندارند.

## نمونه از پیاده‌سازی

در `Booking.Domain/Reservation.cs`، تأیید فقط از Held و پیش از deadline انجام می‌شود. `BookingStore` این تصمیم را زیر قفل می‌گیرد و سپس همان پیش‌شرط‌ها را در SQL بررسی می‌کند.

```csharp
if (Status != ReservationStatus.Held || nowUtc >= ExpiresAtUtc) return false;
Status = ReservationStatus.Confirmed;
return true;
```

در `Booking.Infrastructure/BookingStore.cs`، ذخیرهٔ رزرو و رابطهٔ صندلی‌ها قبل از تغییر وضعیت صندلی‌ها اجرا می‌شود. این بخش پس از UPDATE شرطی مشخص می‌کند که آیا تراکنش حق commit دارد.

```csharp
if (changed != orderedSeatIds.Length)
    return Result<ReservationDto>.Failure(new Error("Booking.Seats.Unavailable", "One or more requested seats are unavailable.", ErrorType.Conflict));

await transaction.CommitAsync(token);
return Result<ReservationDto>.Success(ToDto(hold));
```

### SQL ثبت‌شده در اجرای PostgreSQL

این دستورات از لاگ اجرای تست یکپارچه برداشته شده‌اند. پارامترها در لاگ به شکل placeholder ثبت شدند و هیچ مقدار actor یا شناسهٔ واقعی در نمونه نیامده است. شمارهٔ یک پارامتر فقط در محدودهٔ همان statement معنا دارد.

```sql
SELECT screening_id, seat_id, number, row_number, position, category, availability, current_reservation_id
FROM booking.inventory_seats
WHERE screening_id = @p0 AND seat_id = ANY (@p1)
ORDER BY seat_id
FOR NO KEY UPDATE
```

```sql
UPDATE booking.inventory_seats
SET availability = @p0, current_reservation_id = @p1
WHERE screening_id = @p2 AND seat_id = ANY (@p3)
  AND availability = @p4 AND current_reservation_id IS NULL
```

```sql
SELECT id, screening_id, actor_id, created_at_utc, expires_at_utc, status
FROM booking.reservations
WHERE status = 0 AND expires_at_utc <= statement_timestamp()
ORDER BY expires_at_utc, id
LIMIT 1
FOR UPDATE SKIP LOCKED
```

```sql
UPDATE booking.inventory_seats SET availability = @p0, current_reservation_id = NULL
WHERE screening_id = @p1 AND seat_id = ANY (@p2)
  AND current_reservation_id = @p3 AND availability = @p4
```

`status = 0` در کوئری worker به Held در enum رزرو اشاره می‌کند. Held در enum صندلی مقدار ۱ دارد. predicate ثابتِ claim با شرط index جزئی بر `(expires_at_utc, id)` منطبق است. عملیات آزادسازی از شرط مستقل `current_reservation_id` برای مالکیت استفاده می‌کند. [شاخص‌های جزئی PostgreSQL](https://www.postgresql.org/docs/18/indexes-partial.html)

## نتیجهٔ آزمایش هم‌زمانی

تست `BookingConcurrencyExperiment` در پروژهٔ IntegrationTests هر روش را روی یک ردیف آزمایشی جدا از جدول‌های اصلی Booking اجرا کرد. اجرا شامل پنج موج با ۱۲ درخواست برای یک صندلی بود. هر روش ۶۰ نمونه داشت. PostgreSQL 18.7 در Docker داخل WSL2 و روی tmpfs اجرا شد. کلاینت Windows 11 و ‎.NET 10.0.16 روی Intel i5-12400 با ۶ هسته و ۱۲ CPU منطقی بود. سقف pool برابر ۴۰ اتصال بود.

| روش | پاسخ موفق | Conflict | تلاش در ثانیه | P50 / P95 / P99 بر حسب ms |
| --- | ---: | ---: | ---: | --- |
| Read-then-write ساده | 60 | 0 | 344.1 | 2.19 / 89.36 / 92.67 |
| Optimistic token | 5 | 55 | 2973.3 | 1.97 / 5.37 / 5.42 |
| Pessimistic row lock | 5 | 55 | 1509.2 | 4.36 / 8.24 / 9.29 |
| Atomic conditional update | 5 | 55 | 5669.3 | 0.91 / 1.17 / 1.29 |

روش ساده در هر موج به ۱۲ درخواست پاسخ موفق داد، در حالی که یک صندلی از حالت آزاد خارج شد. هر سه روش دیگر به ازای هر موج دقیقاً یک موفقیت و یازده Conflict داشتند. هیچ خطای پیش‌بینی‌نشده، deadlock یا serialization failure ثبت نشد. مشاهده‌گر برای row lock، ۲۳ نمونهٔ backend در حال انتظار ثبت کرد. نمونه‌برداری تقریباً هر ۱۰ میلی‌ثانیه انجام شد و انتظارهای کوتاه‌تر می‌توانند بین نمونه‌ها بمانند.

اندازه‌گیری wall time شامل checkout اتصال، هماهنگی درخواست‌ها، reset و بررسی وضعیت بود. روش ساده اول اجرا شد و هزینهٔ pool سرد در نتایجش دیده می‌شود. در روش UPDATE شرطی، درخواست‌های بازنده با یک statement پاسخ گرفتند. در روش قفل‌دار، خواندن وضعیت و نگه داشتن transaction مسیر متفاوتی به وجود آورد. این اندازه‌گیری به رقابت روی یک ردیف محدود است. رزرو واقعی این پروژه باید مالکیت، تاریخچه، چند صندلی و rollback را هم مدیریت کند. [گزارش کامل فاز](../phases/PHASE-01-BOOKING.md#educational-experiment)

## پرسش‌های مصاحبه

پرسش‌های مصاحبهٔ این فاز در بانک یکپارچهٔ [Senior / Tech Lead / Architect](INTERVIEW-GUIDE.fa.md) دسته‌بندی شده‌اند؛ این راهنمای فاز روی مسیر پیاده‌سازی و شواهد فنی تمرکز دارد.
