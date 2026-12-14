<div dir="rtl" lang="fa">

# <span dir="ltr">S19</span> | <span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 19 از ۳۲ | هفته 5 — <span dir="ltr">Reliable Messaging</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Inbox</span>، <span dir="ltr">Duplicate</span> و پیام ناسازگار» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S18](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync`</span>
2. <span dir="ltr">[ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)</span>
3. <span dir="ltr">[FulfillmentConsumer.cs](../../Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
4. <span dir="ltr">[PaymentBookingResolution.cs](../../Payments/Payments.Infrastructure/PaymentBookingResolution.cs)</span>
5. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Inbox receipt</span> و اثر محلی باید در یک <span dir="ltr">transaction</span> ثبت شوند. <span dir="ltr">Booking</span> برای <span dir="ltr">ScreeningCreated</span> از هویت <span dir="ltr">consumer/message</span> و <span dir="ltr">fingerprint</span> قرارداد استفاده می‌کند؛ <span dir="ltr">duplicate</span> همانی بدون تکرار اثر پذیرفته می‌شود، اما <span dir="ltr">reuse</span> یک <span dir="ltr">MessageId</span> با محتوای متفاوت خطای قرارداد است. <span dir="ltr">Snapshot</span> موجود نیز با <span dir="ltr">hash</span> بررسی می‌شود.

در <span dir="ltr">Fulfillment receipt</span> و <span dir="ltr">state transition</span> و <span dir="ltr">job</span> در یک <span dir="ltr">transaction</span> هستند. در <span dir="ltr">conflict</span>، <span dir="ltr">rollback</span> صریح <span dir="ltr">receipt</span> مانع پذیرفته‌شدن بعدی پیام ناسازگار می‌شود. <span dir="ltr">Delivery</span> پس از <span dir="ltr">commit</span> و قبل از <span dir="ltr">consumer ACK</span> ممکن است دوباره برسد. این حالت به جای اتکا به <span dir="ltr">exactly-once broker</span> در سطح مصرف‌کننده مدیریت می‌شود.

اثر بین ماژولی که <span dir="ltr">transaction</span> جدا دارد نیازمند <span dir="ltr">business idempotency</span> نیز هست؛ <span dir="ltr">Inbox</span> به تنهایی برای پرداخت یا <span dir="ltr">Ticket</span> کافی نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 30–41 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync(ScreeningCreatedV1 message, CancellationToken token)
{
    ArgumentNullException.ThrowIfNull(message);
    if (message.MessageId == Guid.Empty || message.OccurredAtUtc == default || message.OccurredAtUtc.Offset != TimeSpan.Zero ||
        message.CorrelationId == Guid.Empty || message.CausationId == Guid.Empty)
        return Result<ScreeningEventProcessingOutcome>.Failure(new Error("Booking.ScreeningEvent.Invalid", "The screening event metadata is invalid.", ErrorType.Validation));
    var snapshot = new ScreeningSnapshot(message.ScreeningId, message.LayoutVersion, message.Seats);
    var validation = ValidateSnapshot(snapshot);
    if (validation is not null) return Result<ScreeningEventProcessingOutcome>.Failure(validation);

    // Keep the V1 projection stable when adding fields to the wire contract.
    var fingerprint = SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
```

</div>

## آزمایش و تمرین عملی

تست <span dir="ltr">duplicate</span> با <span dir="ltr">MessageId</span> یکسان و <span dir="ltr">fingerprint</span> متفاوت را پیدا کن. تعداد <span dir="ltr">receipt</span> و <span dir="ltr">inventory/process</span> قبل و بعد را مقایسه کن. سپس تست <span dir="ltr">broker failure</span> پس از <span dir="ltr">commit</span> پیش از <span dir="ltr">ACK</span> را بخوان و دلیل <span dir="ltr">replay</span> را توضیح بده.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">replay</span> همانی اثر جدید نداشته باشد؛ <span dir="ltr">fingerprint</span> ناسازگار <span dir="ltr">receipt</span> یا تغییر <span dir="ltr">state</span> معتبر نسازد.

### تست‌های مرجع

- <span dir="ltr">[BookingInboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingInboxPostgresTests.cs)</span>
- <span dir="ltr">[BookingInboxBrokerFailureTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingInboxBrokerFailureTests.cs)</span>
- <span dir="ltr">[FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingInboxPostgresTests|FullyQualifiedName~BookingInboxBrokerFailureTests|FullyQualifiedName~FulfillmentPostgresTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">duplicate</span> پیام با <span dir="ltr">fingerprint</span> متفاوت نباید موفق تلقی شود؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

ممکن است <span dir="ltr">corruption</span> یا <span dir="ltr">reuse</span> نادرست <span dir="ltr">identity</span> باشد؛ پذیرفتن آن یک خطای قرارداد را پنهان می‌کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

حذف <span dir="ltr">Inbox</span> بدون <span dir="ltr">replay horizon</span>، <span dir="ltr">conflict detection</span> آینده را تضعیف می‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
