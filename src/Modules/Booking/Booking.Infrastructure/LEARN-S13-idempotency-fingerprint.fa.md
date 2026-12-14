# S13 | Idempotency Key، Scope و Fingerprint

> دوره CinemaTicket — جلسه 13 از ۳۲ | هفته 4 — Idempotency و Coordination | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) · [جلسه بعد](LEARN-S14-durable-claim-replay.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Idempotency Key، Scope و Fingerprint» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S12](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `var fingerprint = BookingIdempotency.ComputeFingerprint`
2. [BookingContracts.cs](../Booking.Application/BookingContracts.cs)
3. [BookingDbContext.cs](BookingDbContext.cs)
4. [PHASE-02-IDEMPOTENCY.fa.md](../../../../docs/education/PHASE-02-IDEMPOTENCY.fa.md)

## تحلیل پیاده‌سازی و Trade-off

Idempotency یعنی retry همان عملیات منطقی اثر تازه ایجاد نکند. کلید در این پروژه `(actor_id, operation, idempotency_key)` است؛ actor دیگر می‌تواند همان key را مستقل استفاده کند. Fingerprint نسخه‌دار از screening و مجموعه مرتب‌شده seatها ساخته می‌شود. یک کلید با payload متفاوت در همان scope باید conflict بدهد.

ذخیره پاسخ اولیه مهم است: replay بعد از تغییر وضعیت رزرو، snapshot موفق اولیه را برمی‌گرداند نه وضعیت جاری. GET رزرو برای وضعیت فعلی است. خواندن claim موجود قبل از INSERT در Phase 6 write amplification replay را کاهش داده، ولی نخستین درخواست هنوز از unique constraint محافظت می‌شود.

Idempotency با cache response صرف فرق دارد: cache جدا از business write ممکن است در crash میان commit و cache write خالی بماند.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 146–157 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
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
```

## آزمایش و تمرین عملی

با دو Actor متفاوت همان key را روی صندلی‌های مجزا استفاده کن. سپس با actor اول همان key و seat متفاوت بفرست و conflict را ثبت کن. همان key با ترتیب معکوس همان مجموعه را نیز مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** actor متفاوت scope مستقل داشته باشد؛ fingerprint متفاوت در همان scope رد و ترتیب معکوس همان seat set قابل replay باشد.

### تست‌های مرجع

- [ReservationIdempotencyTests.cs](../../../../tests/CinemaTicket.UnitTests/Booking/ReservationIdempotencyTests.cs)
- [BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~ReservationIdempotencyTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا hash payload به تنهایی کلید عملیات نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

دو درخواست عمدی با payload برابر می‌توانند عملیات مستقل باشند؛ کلید caller هویت intent را مشخص می‌کند و fingerprint صحت reuse را می‌سنجد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

TTL فعلی idempotency رزرو محدود است؛ تضمین replay همیشگی نیست.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
