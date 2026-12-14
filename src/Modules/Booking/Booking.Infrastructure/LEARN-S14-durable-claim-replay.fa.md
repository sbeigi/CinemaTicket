<div dir="rtl" lang="fa">

# <span dir="ltr">S14</span> | <span dir="ltr">Durable Claim</span>، <span dir="ltr">Retry</span> و <span dir="ltr">Commit Uncertainty</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 14 از ۳۲ | هفته 4 — <span dir="ltr">Idempotency</span> و <span dir="ltr">Coordination</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S13-idempotency-fingerprint.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Durable Claim</span>، <span dir="ltr">Retry</span> و <span dir="ltr">Commit Uncertainty</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S13](LEARN-S13-idempotency-fingerprint.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync`</span>
2. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
3. <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>
4. <span dir="ltr">[PHASE-02-IDEMPOTENCY.fa.md](../../../../docs/education/PHASE-02-IDEMPOTENCY.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

اگر <span dir="ltr">claim</span> موجود نیست، <span dir="ltr">INSERT</span> ... <span dir="ltr">ON CONFLICT DO NOTHING</span> با کلید یکتا رقابت درخواست‌های نخستین را <span dir="ltr">serialize</span> می‌کند. پس از آن <span dir="ltr">claim</span> خوانده و <span dir="ltr">fingerprint</span> مقایسه می‌شود. <span dir="ltr">lock_timeout</span> محدود برای <span dir="ltr">claim</span> باعث <span dir="ltr">Busy</span> قابل <span dir="ltr">retry</span> می‌شود؛ باقیمانده رزرو در همان <span dir="ltr">transaction</span> ادامه دارد. <span dir="ltr">claim</span> نیمه‌تمام و اثر کسب‌وکار نباید مستقل <span dir="ltr">commit</span> شوند.

در <span dir="ltr">commit uncertainty</span> ممکن است <span dir="ltr">server commit</span> کرده اما <span dir="ltr">client</span> پاسخ دریافت نکرده باشد. <span dir="ltr">retry</span> با همان <span dir="ltr">key</span> و <span dir="ltr">fingerprint</span> می‌تواند نتیجه <span dir="ltr">durable</span> را بازیابی کند. این تضمین در محدوده نگهداری <span dir="ltr">claim</span> است؛ تغییر <span dir="ltr">key</span> یا <span dir="ltr">retry</span> پس از <span dir="ltr">expiry</span> تضمین مشابه ندارد. <span dir="ltr">Cleanup</span> فقط رکوردهای واجد شرایط را <span dir="ltr">batch</span> حذف می‌کند.

<span dir="ltr">Read-first optimization</span> هزینه <span dir="ltr">SELECT</span> در <span dir="ltr">cold path</span> دارد؛ مزیت اندازه‌گیری‌شده حذف <span dir="ltr">INSERT</span> تکراری در <span dir="ltr">replay</span> است، نه افزایش قطعی <span dir="ltr">latency</span>.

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

تست <span dir="ltr">trigger</span> رد <span dir="ltr">INSERT</span> برای <span dir="ltr">replay</span> را بخوان و اجرا کن. سپس دو درخواست هم‌زمان با همان <span dir="ltr">key</span> ایجاد کن و تعداد <span dir="ltr">reservation/outbox</span> و <span dir="ltr">response identity</span> را بررسی کن. قطع پاسخ <span dir="ltr">client</span> را صرفاً به عنوان شبیه‌سازی <span dir="ltr">timeout</span> گزارش کن، نه <span dir="ltr">fault</span> قطعی <span dir="ltr">commit ACK</span>.

**معیار مشاهده/پذیرش تمرین:** برای همان <span dir="ltr">key</span> تنها یک رزرو و یک <span dir="ltr">event</span> ایجاد شود؛ <span dir="ltr">test trigger</span> عدم <span dir="ltr">INSERT</span> مجدد را اثبات کند.

### تست‌های مرجع

- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>
- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[BookingPhase2MigrationTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPhase2MigrationTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests|FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~BookingPhase2MigrationTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر پاسخ <span dir="ltr">Commit</span> گم شود، چرا نباید <span dir="ltr">key</span> جدید بسازیم؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

شاید اثر قبلی ثبت شده باشد؛ <span dir="ltr">key</span> جدید <span dir="ltr">intent</span> تازه است و می‌تواند اثر دوباره ایجاد کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

آزمایش شبکه‌ای دقیق <span dir="ltr">post-commit/pre-ack</span> در پروژه انجام نشده است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
