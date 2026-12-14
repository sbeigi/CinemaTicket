# S26 | Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد

> دوره CinemaTicket — جلسه 26 از ۳۲ | هفته 7 — Performance و Observability | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md) · [جلسه بعد](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Benchmark، Query Plan و بهینه‌سازی مبتنی بر شواهد» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S25](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync`
2. [idempotency-replay.js](../../../../perf/k6/idempotency-replay.js)
3. [LOAD-TEST-REPORT.md](../../../../docs/performance/LOAD-TEST-REPORT.md)
4. [LOAD-TEST-RUNBOOK.md](../../../../docs/performance/LOAD-TEST-RUNBOOK.md)
5. [PostgresOutbox.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs)

## تحلیل پیاده‌سازی و Trade-off

در گزارش فاز ۶، replay موجود موجب insert attempt اضافی و رشد رابطه idempotency شده بود. مسیر read-first این write amplification را کاهش داد. تست trigger مانع INSERT تکراری شد و شمارنده n_tup_ins در آزمایش مستقیم replay افزایش نیافت. throughput نسخه نهایی replay از baseline پایین‌تر بود؛ بنابراین سود اصلی اندازه‌گیری‌شده کاهش write است، نه بهبود قطعی latency.

برای query availability روی fixture ۴۰۰ صندلی، sequential scan همراه sort کوچک حدود ۰٫۴۷۹ ms گزارش شد. این داده دلیل کافی برای افزودن index روی workload چندسانسی نیست. EXPLAIN (ANALYZE, BUFFERS) plan واقعی و I/O را نشان می‌دهد؛ اجرای ANALYZE روی DML واقعاً write می‌کند. pool بزرگ‌تر نیز ممکن است contention را تشدید کند.

در مقایسه final، telemetry روشن و shared host متغیر بود؛ تفکیک اثر تغییر کد از شرایط آزمایش نیازمند آزمایش کنترل‌شده است.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 380–398 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

دو اجرای replay با شرایط برابر انجام بده و قبل/بعد `pg_stat_user_tables` و اندازه relation را ثبت کن. روی SELECT availability از EXPLAIN (ANALYZE, BUFFERS) استفاده کن؛ plan را با حجم fixture تفسیر کن.

**معیار مشاهده/پذیرش تمرین:** مقایسه با منابع و fixture یکسان باشد؛ شمار insert و latency جدا گزارش شود و بدون evidence index اضافه نشود.

### تست‌های مرجع

- [BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا sequential scan همیشه بد است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ روی جدول کوچک یا خواندن بخش عمده داده ممکن است از index scan ارزان‌تر باشد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

عدد benchmark گزارش‌شده ظرفیت production نیست؛ هیچ write آزمایشی را در DB واقعی انجام نده.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
