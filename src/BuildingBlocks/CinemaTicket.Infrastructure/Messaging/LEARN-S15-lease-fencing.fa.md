<div dir="rtl" lang="fa">

# <span dir="ltr">S15</span> | <span dir="ltr">Lease</span>، <span dir="ltr">Fencing Token</span> و صف کار <span dir="ltr">PostgreSQL</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 15 از ۳۲ | هفته 4 — <span dir="ltr">Idempotency</span> و <span dir="ltr">Coordination</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) · [جلسه بعد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Lease</span>، <span dir="ltr">Fencing Token</span> و صف کار <span dir="ltr">PostgreSQL</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S14](../../../Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public async Task<IReadOnlyList<OutboxClaim>> ClaimAsync`</span>
2. <span dir="ltr">[FulfillmentStore.cs](../../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
3. <span dir="ltr">[PaymentStore.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentStore.cs)</span>
4. <span dir="ltr">[BookingLeaseFencingExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingLeaseFencingExperiment.cs)</span>
5. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Lease</span> مالکیت موقت کار را ثبت می‌کند. <span dir="ltr">`ClaimAsync`</span> ردیف‌های <span dir="ltr">due</span> یا <span dir="ltr">lease-expired</span> را با <span dir="ltr">FOR UPDATE SKIP LOCKED</span> انتخاب می‌کند، <span dir="ltr">owner</span> و زمان پایان را ثبت و <span dir="ltr">fence</span> را افزایش می‌دهد. تراکنش کوتاه قبل از <span dir="ltr">external effect commit</span> می‌شود؛ ارسال شبکه زیر <span dir="ltr">lock</span> بلندمدت انجام نمی‌شود.

بعد از پایان <span dir="ltr">lease</span>، <span dir="ltr">Worker B</span> می‌تواند <span dir="ltr">claim</span> تازه با <span dir="ltr">fence</span> بزرگ‌تر بگیرد. <span dir="ltr">A</span> ممکن است دیر پاسخ بگیرد؛ <span dir="ltr">MarkPublished</span> یا <span dir="ltr">Finish</span> فقط با <span dir="ltr">owner/fence</span> معتبر و <span dir="ltr">lease</span> فعال باید موفق شود. <span dir="ltr">`clock_timestamp()`</span> زمان واقعی <span dir="ltr">PostgreSQL</span> است، نه <span dir="ltr">timestamp</span> ثابت <span dir="ltr">transaction</span>. <span dir="ltr">`SKIP LOCKED`</span> <span dir="ltr">throughput</span> صف را بالا می‌برد ولی <span dir="ltr">exactly-once</span> و <span dir="ltr">fairness</span> قطعی ایجاد نمی‌کند.

<span dir="ltr">Fence</span> اثر قدیمی در دیتابیس را رد می‌کند؛ برای <span dir="ltr">side effect</span> بیرونی به <span dir="ltr">operation ID</span> پایدار و <span dir="ltr">dedupe</span> مقصد نیاز داریم.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 70–81 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

در تست <span dir="ltr">lease takeover</span>، <span dir="ltr">owner</span> اول را ثبت کن، <span dir="ltr">lease</span> را با <span dir="ltr">SQL fixture</span> منقضی کن، <span dir="ltr">owner</span> دوم <span dir="ltr">claim</span> بگیرد. <span dir="ltr">fence</span> را مقایسه و <span dir="ltr">Finish</span> قدیمی را اجرا کن. بررسی کن <span dir="ltr">state</span> هنوز <span dir="ltr">pending</span> است تا <span dir="ltr">owner</span> جدید تمام کند.

**معیار مشاهده/پذیرش تمرین:** فنس دوم افزایش یابد و <span dir="ltr">completion owner</span> قدیمی <span dir="ltr">state</span> را تغییر ندهد.

### تست‌های مرجع

- <span dir="ltr">[OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)</span>
- <span dir="ltr">[FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)</span>
- <span dir="ltr">[BookingLeaseFencingExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingLeaseFencingExperiment.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxPostgresTests|FullyQualifiedName~FulfillmentPostgresTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">Lease</span> به تنهایی کافی است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ <span dir="ltr">Worker</span> قدیمی می‌تواند بعد از انقضا برگردد؛ <span dir="ltr">fence</span> و <span dir="ltr">owner check</span> جلوی تکمیل <span dir="ltr">stale</span> را می‌گیرند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

دستکاری <span dir="ltr">lease</span> فقط در <span dir="ltr">DB</span> آزمایشی مجاز است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
