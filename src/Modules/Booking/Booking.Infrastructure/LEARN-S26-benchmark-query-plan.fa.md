<div dir="rtl" lang="fa">

# <span dir="ltr">S26</span> | <span dir="ltr">Benchmark</span>، <span dir="ltr">Query Plan</span> و بهینه‌سازی مبتنی بر شواهد

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 26 از ۳۲ | هفته 7 — <span dir="ltr">Performance</span> و <span dir="ltr">Observability</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md) · [جلسه بعد](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Benchmark</span>، <span dir="ltr">Query Plan</span> و بهینه‌سازی مبتنی بر شواهد» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S25](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync`</span>
2. <span dir="ltr">[idempotency-replay.js](../../../../perf/k6/idempotency-replay.js)</span>
3. <span dir="ltr">[LOAD-TEST-REPORT.md](../../../../docs/performance/LOAD-TEST-REPORT.md)</span>
4. <span dir="ltr">[LOAD-TEST-RUNBOOK.md](../../../../docs/performance/LOAD-TEST-RUNBOOK.md)</span>
5. <span dir="ltr">[PostgresOutbox.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

در گزارش فاز ۶، <span dir="ltr">replay</span> موجود موجب <span dir="ltr">insert attempt</span> اضافی و رشد رابطه <span dir="ltr">idempotency</span> شده بود. مسیر <span dir="ltr">read-first</span> این <span dir="ltr">write amplification</span> را کاهش داد. تست <span dir="ltr">trigger</span> مانع <span dir="ltr">INSERT</span> تکراری شد و شمارنده <span dir="ltr">n_tup_ins</span> در آزمایش مستقیم <span dir="ltr">replay</span> افزایش نیافت. <span dir="ltr">throughput</span> نسخه نهایی <span dir="ltr">replay</span> از <span dir="ltr">baseline</span> پایین‌تر بود؛ بنابراین سود اصلی اندازه‌گیری‌شده کاهش <span dir="ltr">write</span> است، نه بهبود قطعی <span dir="ltr">latency</span>.

برای <span dir="ltr">query availability</span> روی <span dir="ltr">fixture</span> ۴۰۰ صندلی، <span dir="ltr">sequential scan</span> همراه <span dir="ltr">sort</span> کوچک حدود ۰٫۴۷۹ <span dir="ltr">ms</span> گزارش شد. این داده دلیل کافی برای افزودن <span dir="ltr">index</span> روی <span dir="ltr">workload</span> چندسانسی نیست. <span dir="ltr">EXPLAIN</span> <span dir="ltr">(ANALYZE, BUFFERS)</span> <span dir="ltr">plan</span> واقعی و <span dir="ltr">I/O</span> را نشان می‌دهد؛ اجرای <span dir="ltr">ANALYZE</span> روی <span dir="ltr">DML</span> واقعاً <span dir="ltr">write</span> می‌کند. <span dir="ltr">pool</span> بزرگ‌تر نیز ممکن است <span dir="ltr">contention</span> را تشدید کند.

در مقایسه <span dir="ltr">final</span>، <span dir="ltr">telemetry</span> روشن و <span dir="ltr">shared host</span> متغیر بود؛ تفکیک اثر تغییر کد از شرایط آزمایش نیازمند آزمایش کنترل‌شده است.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 380–398 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

دو اجرای <span dir="ltr">replay</span> با شرایط برابر انجام بده و قبل/بعد <span dir="ltr">`pg_stat_user_tables`</span> و اندازه <span dir="ltr">relation</span> را ثبت کن. روی <span dir="ltr">SELECT availability</span> از <span dir="ltr">EXPLAIN</span> <span dir="ltr">(ANALYZE, BUFFERS)</span> استفاده کن؛ <span dir="ltr">plan</span> را با حجم <span dir="ltr">fixture</span> تفسیر کن.

**معیار مشاهده/پذیرش تمرین:** مقایسه با منابع و <span dir="ltr">fixture</span> یکسان باشد؛ شمار <span dir="ltr">insert</span> و <span dir="ltr">latency</span> جدا گزارش شود و بدون <span dir="ltr">evidence index</span> اضافه نشود.

### تست‌های مرجع

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">sequential scan</span> همیشه بد است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ روی جدول کوچک یا خواندن بخش عمده داده ممکن است از <span dir="ltr">index scan</span> ارزان‌تر باشد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

عدد <span dir="ltr">benchmark</span> گزارش‌شده ظرفیت <span dir="ltr">production</span> نیست؛ هیچ <span dir="ltr">write</span> آزمایشی را در <span dir="ltr">DB</span> واقعی انجام نده.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
