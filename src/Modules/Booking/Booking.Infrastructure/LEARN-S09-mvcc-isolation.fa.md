# S09 | MVCC و Isolation Level در PostgreSQL

> دوره CinemaTicket — جلسه 09 از ۳۲ | هفته 3 — PostgreSQL و Concurrency | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md) · [جلسه بعد](LEARN-S10-row-locks-deadlocks.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «MVCC و Isolation Level در PostgreSQL» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S08](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `var orderedSeatIds = seatIds.Order().ToArray();`
2. [BookingDbContext.cs](BookingDbContext.cs)
3. [Reservation.cs](../Booking.Domain/Reservation.cs)
4. [PHASE-01-BOOKING.fa.md](../../../../docs/education/PHASE-01-BOOKING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

در PostgreSQL، MVCC امکان خواندن نسخه commit‌شده مناسب snapshot را فراهم می‌کند؛ در Read Committed هر statement snapshot جدید دارد. این سطح به‌تنهایی check-then-act را اتمیک نمی‌کند. مسیر رزرو پس از claim، ردیف‌های مورد نظر را قفل و شرط availability را هنگام update دوباره کنترل می‌کند.

وقتی تراکنش دوم روی قفل منتظر می‌ماند، پس از commit اول در Read Committed نسخه به‌روز ردیف را می‌بیند و Hold نامعتبر را رد می‌کند. زمان انقضا بعد از انتظار قفل از ساعت دیتابیس گرفته می‌شود. Serializable جایگزین ممکن است اما serialization failure نیازمند retry کامل تراکنش است.

تفاوت isolation با atomicity را تفکیک کن: isolation رفتار رقابت است؛ atomicity تضمین همه یا هیچ writeهای همان transaction.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 145–160 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

در دو session روی DB disposable، یک صندلی موجود را با SELECT ... FOR NO KEY UPDATE قفل کن؛ session دوم را منتظر بگذار. اول rollback کن و رفتار دوم را مشاهده کن؛ آزمایش را با commit تغییر وضعیت تکرار کن.

**معیار مشاهده/پذیرش تمرین:** session دوم منتظر lock بماند و بعد از پایان تراکنش اول نسخه معتبر جاری را ببیند.

### تست‌های مرجع

- [BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)
- [BookingConcurrencyExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingConcurrencyExperiment.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا Read Committed به‌تنهایی از double booking جلوگیری نمی‌کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

هر دو تراکنش ممکن است پیش از write یک وضعیت available ببینند؛ قفل یا update شرطی و بررسی row count لازم است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

آزمایش دستی باید در transaction کوتاه و با ROLLBACK/COMMIT صریح پایان یابد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
