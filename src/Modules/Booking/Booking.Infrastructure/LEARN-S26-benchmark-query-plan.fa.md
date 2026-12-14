<div dir="rtl" lang="fa">

# بهینه‌سازی با اندازه‌گیری و خواندن طرح اجرای پرس‌وجو · <span dir="ltr">S26</span>

> جلسهٔ ۲۶ از ۳۲ · هفتهٔ ۷، کارایی و مشاهده‌پذیری · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md) · [جلسه بعد](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)

## مسئلهٔ این جلسه

پیشنهاد «یک ایندکس اضافه کنیم» تا وقتی مسئله و معیارش روشن نشده، یک حدس است. این جلسه دو مثال واقعی دارد، نوشتن اضافی هنگام تکرار رزرو و هزینهٔ خواندن موجودی صندلی.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync`</span>
2. <span dir="ltr">[idempotency-replay.js](../../../../perf/k6/idempotency-replay.js)</span>
3. <span dir="ltr">[LOAD-TEST-REPORT.md](../../../../docs/performance/LOAD-TEST-REPORT.md)</span>
4. <span dir="ltr">[LOAD-TEST-RUNBOOK.md](../../../../docs/performance/LOAD-TEST-RUNBOOK.md)</span>
5. <span dir="ltr">[PostgresOutbox.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs)</span>

## سازوکار و دلیل انتخاب

در گزارش فاز ۶، مسیر قدیمی تکرار رزرو تلاش اضافه برای درج رکورد داشت. تغییر به خواندنِ اول، این نوشتن تکراری را در آزمایش حذف کرد. تستِ تریگر هم به این پرسش مشخص پاسخ می‌دهد که آیا مسیر بازیابی دوباره <span dir="ltr">INSERT</span> می‌زند. نرخ پاسخ‌گویی آزمایشِ نسخهٔ نهایی از خط مبنا پایین‌تر بود، بنابراین شاهد موجود دربارهٔ کاهش نوشتن قوی‌تر از شاهد بهبود زمان پاسخ است.

در دادهٔ ۴۰۰ صندلی، برای خواندن موجودی، پویش ترتیبی همراه مرتب‌سازی کوچک حدود ۰٫۴۷۹ میلی‌ثانیه گزارش شده است. برای دادهٔ بزرگ‌تر یا چند سانس هم‌زمان باید دوباره اندازه‌گیری کرد. <span dir="ltr">`EXPLAIN (ANALYZE, BUFFERS)`</span> عمل واقعی پرس‌وجو و مراجعه به بافرها را نشان می‌دهد. اگر آن را روی دستور تغییر داده اجرا کنی، خود دستور واقعاً اجرا می‌شود.

وقتی می‌خواهی اثر یک تغییر را اندازه بگیری، عامل‌ها را یکی‌یکی تغییر بده. روشن یا خاموش بودن تله‌متری، منابع میزبان مشترک و اندازهٔ مجموعهٔ داده می‌توانند زمان پاسخ را تغییر دهند، حتی اگر منطق پرس‌وجو ثابت باشد.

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

دو اجرای تکرار درخواست با شرایط برابر انجام بده و شمار درج و اندازهٔ جدول را پیش و پس از اجرا ثبت کن. سپس طرح اجرای پرس‌وجوی خواندنی موجودی را بگیر و آن را در کنار اندازهٔ داده تفسیر کن.

**نتیجهٔ مورد انتظار**

نتیجه باید نشان دهد کدام اندازه‌گیری مربوط به نوشتن و کدام مربوط به زمان پاسخ است. اگر قصد پیشنهاد ایندکس داری، بگو چه آزمایشی اثر آن را نشان خواهد داد.

### تست‌های مرتبط

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چه زمانی پویش ترتیبی انتخاب قابل قبولی است؟

<details>
<summary>پاسخ پیشنهادی</summary>

اگر جدول کوچک است یا بخش زیادی از ردیف‌ها لازم‌اند، خواندن مستقیم ممکن است ارزان‌تر باشد. پیش از پیشنهاد ایندکس، طرح واقعی، تعداد ردیف‌ها، بافرها و اندازهٔ داده را کنار هم ببین.

</details>

## حدود این مثال

اعداد گزارش به داده و محیط همان اجرا محدودند. برای تمرین خواندن طرح اجرا از دادهٔ آزمایشی و پرس‌وجوی خواندنی استفاده کن.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
