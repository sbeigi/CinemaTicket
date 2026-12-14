<div dir="rtl" lang="fa">

# نسخه‌های ردیف و سطح جداسازی در <span dir="ltr">PostgreSQL</span> · <span dir="ltr">S09</span>

> جلسهٔ ۹ از ۳۲ · هفتهٔ ۳، پایگاه داده و هم‌زمانی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) · [جلسه بعد](LEARN-S10-row-locks-deadlocks.fa.md)

## مسئلهٔ این جلسه

دو نفر در یک لحظه یک صندلی را آزاد می‌بینند. هر مشاهده در لحظهٔ خودش ممکن است درست باشد. مسئله این است که کدام تراکنش حق دارد آن مشاهده را به رزرو تبدیل کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`var orderedSeatIds = seatIds.Order().ToArray();`</span>
2. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
3. <span dir="ltr">[Reservation.cs](../Booking.Domain/Reservation.cs)</span>
4. <span dir="ltr">[PHASE-01-BOOKING.fa.md](../../../../docs/education/PHASE-01-BOOKING.fa.md)</span>

## سازوکار و دلیل انتخاب

کنترل هم‌زمانی چندنسخه‌ای <span dir="ltr">(MVCC)</span> به <span dir="ltr">PostgreSQL</span> امکان می‌دهد برای خواندن، نسخهٔ مناسب و ثبت‌شدهٔ ردیف را انتخاب کند. در سطح <span dir="ltr">Read Committed</span> هر دستور دید تازه‌ای دارد. بنابراین خواندن وضعیت آزاد در یک دستور، برای آزاد بودن صندلی هنگام نوشتن تضمین نمی‌سازد. <span dir="ltr">Booking</span> ردیف‌های مربوط را قفل می‌کند و هنگام به‌روزرسانی شرط در دسترس بودن را دوباره می‌سنجد.

فرض کن تراکنش دوم منتظر قفل صندلی است. اگر تراکنش اول وضعیت صندلی را عوض و ثبت کند، تراکنش دوم پس از انتظار باید وضعیت جدید را مبنای تصمیم بگیرد. زمان هم اهمیت دارد. محاسبهٔ مهلت پس از انتظار با ساعت پایگاه داده انجام می‌شود تا زمان انتظار از تصمیم حذف نشود.

جداسازی تعیین می‌کند عملیات هم‌زمان چه اثری بر یکدیگر دارند. اتمی بودن تعیین می‌کند تغییرات یک تراکنش با هم ثبت یا با هم لغو شوند. سطح <span dir="ltr">Serializable</span> گزینهٔ دیگری است که در صورت خطای جداسازی، سازوکار تلاش مجدد برای کل تراکنش می‌خواهد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۱۴۵–۱۶۰). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
var orderedSeatIds = seatIds.Order().ToArray();
var fingerprint = BookingIdempotency.ComputeFingerprint(screeningId, orderedSeatIds);
await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
var originalLockTimeout = await db.Database
    .SqlQueryRaw<string>("SELECT current_setting('lock_timeout') AS \"Value\"").SingleAsync(token);
await db.Database.ExecuteSqlRawAsync("SET LOCAL lock_timeout = '5s'", token);

ReservationIdempotencyEntity claim;
try
{
    claim = await AcquireIdempotencyClaimAsync(actorId, idempotencyKey, fingerprint, token);
}
catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.LockNotAvailable)
{
    token.ThrowIfCancellationRequested();
    return Result<ReservationDto>.Failure(new Error("Booking.Idempotency.Busy", "The idempotency request is currently busy. Retry shortly.", ErrorType.Unavailable));
```

</div>

## تمرین و روش سنجش

در دو نشست پایگاه دادهٔ آزمایشی، یک ردیف صندلی را قفل کن و بعد همان قفل را در نشست دوم بخواه. ابتدا با بازگرداندن تراکنش اول آزمایش کن و بار دوم با ثبت تغییر وضعیت. تفاوت رفتار نشست دوم را یادداشت کن.

**نتیجهٔ مورد انتظار**

ثبت کن نشست دوم کجا منتظر شد و در پایان هر آزمایش کدام وضعیت را دید. این مشاهده را به بررسی دوبارهٔ وضعیت در کد رزرو مربوط کن.

### تست‌های مرتبط

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[BookingConcurrencyExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingConcurrencyExperiment.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا دو خواندن موفق در <span dir="ltr">Read Committed</span> برای جلوگیری از دو رزرو کافی نیستند؟

<details>
<summary>پاسخ پیشنهادی</summary>

هر دو تراکنش می‌توانند همان نسخهٔ ثبت‌شده را پیش از تغییر ببینند. بررسی نهایی هنگام نوشتن، همراه با قفل ردیف و کنترل نتیجهٔ به‌روزرسانی، تعیین می‌کند کدام تراکنش واقعاً صندلی را گرفته است.

</details>

## حدود این مثال

نمونهٔ دستی را روی دادهٔ آزمایشی و در تراکنش کوتاه اجرا کن. با پایان آزمایش، هر دو نشست را به وضعیت عادی برگردان.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
