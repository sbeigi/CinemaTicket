<div dir="rtl" lang="fa">

# <span dir="ltr">S13</span> | <span dir="ltr">Idempotency Key</span>، <span dir="ltr">Scope</span> و <span dir="ltr">Fingerprint</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 13 از ۳۲ | هفته 4 — <span dir="ltr">Idempotency</span> و <span dir="ltr">Coordination</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) · [جلسه بعد](LEARN-S14-durable-claim-replay.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Idempotency Key</span>، <span dir="ltr">Scope</span> و <span dir="ltr">Fingerprint</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S12](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`var fingerprint = BookingIdempotency.ComputeFingerprint`</span>
2. <span dir="ltr">[BookingContracts.cs](../Booking.Application/BookingContracts.cs)</span>
3. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
4. <span dir="ltr">[PHASE-02-IDEMPOTENCY.fa.md](../../../../docs/education/PHASE-02-IDEMPOTENCY.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Idempotency</span> یعنی <span dir="ltr">retry</span> همان عملیات منطقی اثر تازه ایجاد نکند. کلید در این پروژه <span dir="ltr">`(actor_id, operation, idempotency_key)`</span> است؛ <span dir="ltr">actor</span> دیگر می‌تواند همان <span dir="ltr">key</span> را مستقل استفاده کند. <span dir="ltr">Fingerprint</span> نسخه‌دار از <span dir="ltr">screening</span> و مجموعه مرتب‌شده <span dir="ltr">seat</span>ها ساخته می‌شود. یک کلید با <span dir="ltr">payload</span> متفاوت در همان <span dir="ltr">scope</span> باید <span dir="ltr">conflict</span> بدهد.

ذخیره پاسخ اولیه مهم است: <span dir="ltr">replay</span> بعد از تغییر وضعیت رزرو، <span dir="ltr">snapshot</span> موفق اولیه را برمی‌گرداند نه وضعیت جاری. <span dir="ltr">GET</span> رزرو برای وضعیت فعلی است. خواندن <span dir="ltr">claim</span> موجود قبل از <span dir="ltr">INSERT</span> در <span dir="ltr">Phase 6 write amplification replay</span> را کاهش داده، ولی نخستین درخواست هنوز از <span dir="ltr">unique constraint</span> محافظت می‌شود.

<span dir="ltr">Idempotency</span> با <span dir="ltr">cache response</span> صرف فرق دارد: <span dir="ltr">cache</span> جدا از <span dir="ltr">business write</span> ممکن است در <span dir="ltr">crash</span> میان <span dir="ltr">commit</span> و <span dir="ltr">cache write</span> خالی بماند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 146–157 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

با دو <span dir="ltr">Actor</span> متفاوت همان <span dir="ltr">key</span> را روی صندلی‌های مجزا استفاده کن. سپس با <span dir="ltr">actor</span> اول همان <span dir="ltr">key</span> و <span dir="ltr">seat</span> متفاوت بفرست و <span dir="ltr">conflict</span> را ثبت کن. همان <span dir="ltr">key</span> با ترتیب معکوس همان مجموعه را نیز مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">actor</span> متفاوت <span dir="ltr">scope</span> مستقل داشته باشد؛ <span dir="ltr">fingerprint</span> متفاوت در همان <span dir="ltr">scope</span> رد و ترتیب معکوس همان <span dir="ltr">seat set</span> قابل <span dir="ltr">replay</span> باشد.

### تست‌های مرجع

- <span dir="ltr">[ReservationIdempotencyTests.cs](../../../../tests/CinemaTicket.UnitTests/Booking/ReservationIdempotencyTests.cs)</span>
- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~ReservationIdempotencyTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">hash payload</span> به تنهایی کلید عملیات نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

دو درخواست عمدی با <span dir="ltr">payload</span> برابر می‌توانند عملیات مستقل باشند؛ کلید <span dir="ltr">caller</span> هویت <span dir="ltr">intent</span> را مشخص می‌کند و <span dir="ltr">fingerprint</span> صحت <span dir="ltr">reuse</span> را می‌سنجد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">TTL</span> فعلی <span dir="ltr">idempotency</span> رزرو محدود است؛ تضمین <span dir="ltr">replay</span> همیشگی نیست.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
