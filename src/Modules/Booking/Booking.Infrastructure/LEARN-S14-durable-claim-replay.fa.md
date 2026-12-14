# S14 | Durable Claim، Retry و Commit Uncertainty

> دوره CinemaTicket — جلسه 14 از ۳۲ | هفته 4 — Idempotency و Coordination | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S13-idempotency-fingerprint.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Durable Claim، Retry و Commit Uncertainty» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S13](LEARN-S13-idempotency-fingerprint.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `private async Task<ReservationIdempotencyEntity> AcquireIdempotencyClaimAsync`
2. [BookingDbContext.cs](BookingDbContext.cs)
3. [BookingExpirationWorker.cs](BookingExpirationWorker.cs)
4. [PHASE-02-IDEMPOTENCY.fa.md](../../../../docs/education/PHASE-02-IDEMPOTENCY.fa.md)

## تحلیل پیاده‌سازی و Trade-off

اگر claim موجود نیست، INSERT ... ON CONFLICT DO NOTHING با کلید یکتا رقابت درخواست‌های نخستین را serialize می‌کند. پس از آن claim خوانده و fingerprint مقایسه می‌شود. lock_timeout محدود برای claim باعث Busy قابل retry می‌شود؛ باقیمانده رزرو در همان transaction ادامه دارد. claim نیمه‌تمام و اثر کسب‌وکار نباید مستقل commit شوند.

در commit uncertainty ممکن است server commit کرده اما client پاسخ دریافت نکرده باشد. retry با همان key و fingerprint می‌تواند نتیجه durable را بازیابی کند. این تضمین در محدوده نگهداری claim است؛ تغییر key یا retry پس از expiry تضمین مشابه ندارد. Cleanup فقط رکوردهای واجد شرایط را batch حذف می‌کند.

Read-first optimization هزینه SELECT در cold path دارد؛ مزیت اندازه‌گیری‌شده حذف INSERT تکراری در replay است، نه افزایش قطعی latency.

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

تست trigger رد INSERT برای replay را بخوان و اجرا کن. سپس دو درخواست هم‌زمان با همان key ایجاد کن و تعداد reservation/outbox و response identity را بررسی کن. قطع پاسخ client را صرفاً به عنوان شبیه‌سازی timeout گزارش کن، نه fault قطعی commit ACK.

**معیار مشاهده/پذیرش تمرین:** برای همان key تنها یک رزرو و یک event ایجاد شود؛ test trigger عدم INSERT مجدد را اثبات کند.

### تست‌های مرجع

- [BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)
- [BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)
- [BookingPhase2MigrationTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPhase2MigrationTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests|FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~BookingPhase2MigrationTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر پاسخ Commit گم شود، چرا نباید key جدید بسازیم؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

شاید اثر قبلی ثبت شده باشد؛ key جدید intent تازه است و می‌تواند اثر دوباره ایجاد کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

آزمایش شبکه‌ای دقیق post-commit/pre-ack در پروژه انجام نشده است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
