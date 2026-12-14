<div dir="rtl" lang="fa">

# ثبت پایدار درخواست و نتیجهٔ نامعلوم تراکنش · <span dir="ltr">S14</span>

> جلسهٔ ۱۴ از ۳۲ · هفتهٔ ۴، تکرار امن عملیات و هماهنگی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S13-idempotency-fingerprint.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)

## مسئلهٔ این جلسه

فرض کن برنامه هنگام ثبت نهایی تراکنش ارتباطش را از دست می‌دهد. شاید پایگاه داده رزرو را ثبت کرده باشد و شاید هیچ تغییری ثبت نشده باشد. در این وضعیت، ساخت یک درخواست تازه با کلیدی دیگر می‌تواند مسئلهٔ تازه‌ای ایجاد کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S13-idempotency-fingerprint.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync`</span>
2. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
3. <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>
4. <span dir="ltr">[PHASE-02-IDEMPOTENCY.fa.md](../../../../docs/education/PHASE-02-IDEMPOTENCY.fa.md)</span>

## سازوکار و دلیل انتخاب

وقتی رکورد کلید وجود ندارد، <span dir="ltr">`INSERT ... ON CONFLICT DO NOTHING`</span> به کمک قید یکتا، رقابت اولین تلاش‌ها را هماهنگ می‌کند. سپس اثرانگشت از روی رکورد به دست می‌آید و با درخواست مقایسه می‌شود. اگر گرفتن قفل ثبت اولیه بیش از زمان تعیین‌شده طول بکشد، پاسخ قابل تلاش مجدد برگردانده می‌شود. رکورد کلید، دادهٔ رزرو و نتیجه در یک تراکنش ثبت می‌شوند.

در نتیجهٔ نامعلوم، هویت اولیهٔ درخواست ابزار بازیابی است. با همان کلید و همان محتوا، سیستم می‌تواند پاسخ ثبت‌شده را پیدا کند. تغییر دادن کلید، مسیر شناسایی درخواست قبلی را از بین می‌برد. حذف رکورد پس از پایان بازهٔ نگهداری هم به این معنی است که همان پاسخ دیگر تضمین‌شده نیست.

خواندن قبل از نوشتن برای اولین درخواست هزینهٔ یک خواندن اضافه دارد، اما برای درخواست‌های تکراری نوشتن اضافی کم می‌شود. اثر این تغییر بر تعداد نوشتن را جدا از اثر آن بر زمان پاسخ اندازه بگیر.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۳۸۰–۳۹۸). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync(string actorId, string key, byte[] fingerprint, CancellationToken token)
{
    var existing = await FindIdempotencyClaimAsync(actorId, key, token);
    if (existing is not null) return existing;

    for (var attempt = 0; attempt < 3; attempt++)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO booking.reservation_idempotency
                (actor_id, operation, idempotency_key, fingerprint_version, request_fingerprint, created_at_utc)
            VALUES ({actorId}, {BookingIdempotency.Operation}, {key}, {BookingIdempotency.FingerprintVersion}, {fingerprint}, clock_timestamp())
            ON CONFLICT (actor_id, operation, idempotency_key) DO NOTHING
            """, token);
        var claim = await FindIdempotencyClaimAsync(actorId, key, token);
        if (claim is not null) return claim;
    }
    throw new InvalidOperationException("Idempotency claim was repeatedly removed while being acquired.");
}

```

</div>

## تمرین و روش سنجش

تست جلوگیری از <span dir="ltr">INSERT</span> تکراری را بخوان. در آزمایش محلی، دو درخواست با کلید و محتوای یکسان بفرست و شناسهٔ پاسخ، تعداد رزرو و پیام خروجی را مقایسه کن. پیش از اجرا بگو کدام رکوردها باید مشترک باشند.

**نتیجهٔ مورد انتظار**

باید فقط یک رزرو و یک پیام مرتبط ثبت شود و درخواست معتبر تکراری نتیجهٔ همان رزرو را بگیرد. تست تریگر باید نشان دهد مسیر بازیابی به درج دوباره تکیه ندارد.

### تست‌های مرتبط

- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>
- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[BookingPhase2MigrationTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPhase2MigrationTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests|FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~BookingPhase2MigrationTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

اگر پاسخ ثبت تراکنش نرسد، چرا کلید تازه خطر دارد؟

<details>
<summary>پاسخ پیشنهادی</summary>

ممکن است تراکنش اول موفق شده باشد. کلید تازه اجازه می‌دهد درخواست به‌عنوان عملیاتی دیگر بررسی شود، در حالی که همان کلید و محتوا راه بازیابی نتیجهٔ ثبت‌شده‌اند.

</details>

## حدود این مثال

قطع پاسخ از سمت مشتری را به‌عنوان شبیه‌سازی قطع ارتباط ثبت کن. آزمون دقیق قطع تأیید در فاصلهٔ پس از ثبت قطعی تراکنش در پوشش فعلی پروژه نیست.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
