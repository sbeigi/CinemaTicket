<div dir="rtl" lang="fa">

# کلید تکرار درخواست و اثرانگشت محتوا · <span dir="ltr">S13</span>

> جلسهٔ ۱۳ از ۳۲ · هفتهٔ ۴، تکرار امن عملیات و هماهنگی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) · [جلسه بعد](LEARN-S14-durable-claim-replay.fa.md)

## مسئلهٔ این جلسه

فرض کن مشتری پس از زدن دکمهٔ رزرو، پاسخ را به‌دلیل قطع ارتباط نمی‌بیند و دوباره همان درخواست را می‌فرستد. سامانه باید هم درخواست تکراری را تشخیص دهد و هم اجازه ندهد همان کلید برای عملیات متفاوتی استفاده شود.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`var fingerprint = BookingIdempotency.ComputeFingerprint`</span>
2. <span dir="ltr">[BookingContracts.cs](../Booking.Application/BookingContracts.cs)</span>
3. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
4. <span dir="ltr">[PHASE-02-IDEMPOTENCY.fa.md](../../../../docs/education/PHASE-02-IDEMPOTENCY.fa.md)</span>

## سازوکار و دلیل انتخاب

خاصیت <span dir="ltr">Idempotency</span> یعنی تکرار همان عملیات منطقی اثر تازه‌ای ایجاد نکند. دامنهٔ کلید رزرو از شناسهٔ درخواست‌کننده، نوع عملیات و کلید ارسالی به دست می‌آید. برای تشخیص اینکه محتوای عملیات همان قبلی است، اثرانگشت نسخه‌دار از سانس و مجموعهٔ مرتب‌شدهٔ صندلی‌ها ساخته می‌شود. جابه‌جایی ترتیب همان صندلی‌ها محتوای منطقی را عوض نمی‌کند، ولی تعویض یکی از صندلی‌ها آن را عوض می‌کند.

در تکرار معتبر، پاسخ اولیهٔ ذخیره‌شده برمی‌گردد. اگر رزرو در این فاصله تغییر وضعیت داده باشد، باز هم پاسخ همان عملیات بازسازی می‌شود. برای دانستن وضعیت فعلی باید مسیر خواندن رزرو را دنبال کرد. این دو پاسخ از دو پرسش متفاوت می‌آیند.

کد ابتدا دنبال رکورد موجود می‌گردد تا در درخواست‌های تکراری نیازی به تلاش دوباره برای درج نداشته باشد. قید یکتا همچنان رقابت اولین درخواست‌ها را کنترل می‌کند. ذخیرهٔ پاسخ در یک کش جدا از دادهٔ رزرو، فاصله‌ای می‌سازد که در آن رزرو ثبت شده ولی پاسخ قابل بازیابی هنوز ثبت نشده است.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۱۴۶–۱۵۷). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

همان کلید را از دو درخواست‌کننده روی صندلی‌های مجزا بفرست. سپس برای یکی از آن‌ها یک بار فقط ترتیب صندلی‌ها و بار دیگر یکی از صندلی‌ها را تغییر بده. پاسخ و شناسهٔ رزرو هر بار را ثبت کن.

**نتیجهٔ مورد انتظار**

درخواست‌کننده‌ها باید دامنهٔ مستقل داشته باشند. تغییر ترتیب باید همان پاسخ را بازیابی کند و تغییر مجموعه با همان کلید باید تعارض بدهد.

### تست‌های مرتبط

- <span dir="ltr">[ReservationIdempotencyTests.cs](../../../../tests/CinemaTicket.UnitTests/Booking/ReservationIdempotencyTests.cs)</span>
- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~ReservationIdempotencyTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا اثرانگشت محتوا جای کلید درخواست را نمی‌گیرد؟

<details>
<summary>پاسخ پیشنهادی</summary>

ممکن است کسی عامدانه دو عملیات جدا با محتوای یکسان بخواهد. کلید تعیین می‌کند کدام فراخوانی ادامهٔ همان عملیات است. اثرانگشت بررسی می‌کند محتوا پس از استفادهٔ دوباره از کلید عوض نشده باشد.

</details>

## حدود این مثال

بازیابی پاسخ تنها در بازهٔ نگهداری رکورد درخواست تضمین می‌شود. این بازه را از مهلت نگه‌داشتن صندلی جدا در نظر بگیر.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
