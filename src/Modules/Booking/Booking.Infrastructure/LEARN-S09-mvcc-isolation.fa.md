<div dir="rtl" lang="fa">

# <span dir="ltr">S09</span> | <span dir="ltr">MVCC</span> و <span dir="ltr">Isolation Level</span> در <span dir="ltr">PostgreSQL</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 09 از ۳۲ | هفته 3 — <span dir="ltr">PostgreSQL</span> و <span dir="ltr">Concurrency</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) · [جلسه بعد](LEARN-S10-row-locks-deadlocks.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">MVCC</span> و <span dir="ltr">Isolation Level</span> در <span dir="ltr">PostgreSQL</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S08](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`var orderedSeatIds = seatIds.Order().ToArray();`</span>
2. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
3. <span dir="ltr">[Reservation.cs](../Booking.Domain/Reservation.cs)</span>
4. <span dir="ltr">[PHASE-01-BOOKING.fa.md](../../../../docs/education/PHASE-01-BOOKING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

در <span dir="ltr">PostgreSQL</span>، <span dir="ltr">MVCC</span> امکان خواندن نسخه <span dir="ltr">commit</span>‌شده مناسب <span dir="ltr">snapshot</span> را فراهم می‌کند؛ در <span dir="ltr">Read Committed</span> هر <span dir="ltr">statement snapshot</span> جدید دارد. این سطح به‌تنهایی <span dir="ltr">check-then-act</span> را اتمیک نمی‌کند. مسیر رزرو پس از <span dir="ltr">claim</span>، ردیف‌های مورد نظر را قفل و شرط <span dir="ltr">availability</span> را هنگام <span dir="ltr">update</span> دوباره کنترل می‌کند.

وقتی تراکنش دوم روی قفل منتظر می‌ماند، پس از <span dir="ltr">commit</span> اول در <span dir="ltr">Read Committed</span> نسخه به‌روز ردیف را می‌بیند و <span dir="ltr">Hold</span> نامعتبر را رد می‌کند. زمان انقضا بعد از انتظار قفل از ساعت دیتابیس گرفته می‌شود. <span dir="ltr">Serializable</span> جایگزین ممکن است اما <span dir="ltr">serialization failure</span> نیازمند <span dir="ltr">retry</span> کامل تراکنش است.

تفاوت <span dir="ltr">isolation</span> با <span dir="ltr">atomicity</span> را تفکیک کن: <span dir="ltr">isolation</span> رفتار رقابت است؛ <span dir="ltr">atomicity</span> تضمین همه یا هیچ <span dir="ltr">write</span>های همان <span dir="ltr">transaction</span>.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 145–160 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

در دو <span dir="ltr">session</span> روی <span dir="ltr">DB disposable</span>، یک صندلی موجود را با <span dir="ltr">SELECT</span> ... <span dir="ltr">FOR NO KEY UPDATE</span> قفل کن؛ <span dir="ltr">session</span> دوم را منتظر بگذار. اول <span dir="ltr">rollback</span> کن و رفتار دوم را مشاهده کن؛ آزمایش را با <span dir="ltr">commit</span> تغییر وضعیت تکرار کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">session</span> دوم منتظر <span dir="ltr">lock</span> بماند و بعد از پایان تراکنش اول نسخه معتبر جاری را ببیند.

### تست‌های مرجع

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[BookingConcurrencyExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingConcurrencyExperiment.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">Read Committed</span> به‌تنهایی از <span dir="ltr">double booking</span> جلوگیری نمی‌کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

هر دو تراکنش ممکن است پیش از <span dir="ltr">write</span> یک وضعیت <span dir="ltr">available</span> ببینند؛ قفل یا <span dir="ltr">update</span> شرطی و بررسی <span dir="ltr">row count</span> لازم است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

آزمایش دستی باید در <span dir="ltr">transaction</span> کوتاه و با <span dir="ltr">ROLLBACK/COMMIT</span> صریح پایان یابد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
