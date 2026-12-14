# S15 | Lease، Fencing Token و صف کار PostgreSQL

> دوره CinemaTicket — جلسه 15 از ۳۲ | هفته 4 — Idempotency و Coordination | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) · [جلسه بعد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Lease، Fencing Token و صف کار PostgreSQL» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S14](../../../Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [PostgresOutbox.cs](PostgresOutbox.cs) — عبارت جست‌وجو: `public async Task<IReadOnlyList<OutboxClaim>> ClaimAsync`
2. [FulfillmentStore.cs](../../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentStore.cs)
3. [PaymentStore.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentStore.cs)
4. [BookingLeaseFencingExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingLeaseFencingExperiment.cs)
5. [PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

Lease مالکیت موقت کار را ثبت می‌کند. `ClaimAsync` ردیف‌های due یا lease-expired را با FOR UPDATE SKIP LOCKED انتخاب می‌کند، owner و زمان پایان را ثبت و fence را افزایش می‌دهد. تراکنش کوتاه قبل از external effect commit می‌شود؛ ارسال شبکه زیر lock بلندمدت انجام نمی‌شود.

بعد از پایان lease، Worker B می‌تواند claim تازه با fence بزرگ‌تر بگیرد. A ممکن است دیر پاسخ بگیرد؛ MarkPublished یا Finish فقط با owner/fence معتبر و lease فعال باید موفق شود. `clock_timestamp()` زمان واقعی PostgreSQL است، نه timestamp ثابت transaction. `SKIP LOCKED` throughput صف را بالا می‌برد ولی exactly-once و fairness قطعی ایجاد نمی‌کند.

Fence اثر قدیمی در دیتابیس را رد می‌کند؛ برای side effect بیرونی به operation ID پایدار و dedupe مقصد نیاز داریم.

## قطعه‌ای از سورس

گزیده واقعی از [PostgresOutbox.cs](PostgresOutbox.cs) در ZIP مبنا؛ شماره خطوط 70–81 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
public async Task<IReadOnlyList<OutboxClaim>> ClaimAsync(Guid owner, int batchSize, TimeSpan leaseDuration,
    CancellationToken token)
{
    ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 200);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
    await using var connection = await OpenAsync(token);
    await using var retire = new NpgsqlCommand($"""
        WITH exhausted AS (
            SELECT message_id FROM {_table}
            WHERE state = 'processing' AND lease_expires_at_utc <= statement_timestamp()
                AND attempt_count >= @maximum
```

## آزمایش و تمرین عملی

در تست lease takeover، owner اول را ثبت کن، lease را با SQL fixture منقضی کن، owner دوم claim بگیرد. fence را مقایسه و Finish قدیمی را اجرا کن. بررسی کن state هنوز pending است تا owner جدید تمام کند.

**معیار مشاهده/پذیرش تمرین:** فنس دوم افزایش یابد و completion owner قدیمی state را تغییر ندهد.

### تست‌های مرجع

- [OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)
- [FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)
- [BookingLeaseFencingExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingLeaseFencingExperiment.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxPostgresTests|FullyQualifiedName~FulfillmentPostgresTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا Lease به تنهایی کافی است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ Worker قدیمی می‌تواند بعد از انقضا برگردد؛ fence و owner check جلوی تکمیل stale را می‌گیرند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

دستکاری lease فقط در DB آزمایشی مجاز است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
