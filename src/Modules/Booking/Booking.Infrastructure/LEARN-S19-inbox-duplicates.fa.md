<div dir="rtl" lang="fa">

# تشخیص پیام تکراری یا ناسازگار با <span dir="ltr">Inbox</span> · <span dir="ltr">S19</span>

> جلسهٔ ۱۹ از ۳۲ · هفتهٔ ۵، پیام‌رسانی قابل بازیابی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)

## مسئلهٔ این جلسه

فرض کن پردازش‌گر تغییرات را ثبت کرده اما پیش از اعلام موفقیت به <span dir="ltr">RabbitMQ</span> از کار افتاده است. پس از راه‌اندازی دوباره همان پیام می‌رسد. سامانه باید میان تحویل دوبارهٔ همان پیام و استفادهٔ دوباره از شناسه برای محتوایی متفاوت فرق بگذارد.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync`</span>
2. <span dir="ltr">[ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)</span>
3. <span dir="ltr">[FulfillmentConsumer.cs](../../Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
4. <span dir="ltr">[PaymentBookingResolution.cs](../../Payments/Payments.Infrastructure/PaymentBookingResolution.cs)</span>
5. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## سازوکار و دلیل انتخاب

در <span dir="ltr">Booking</span>، شناسهٔ مصرف‌کننده و شناسهٔ پیام مشخص می‌کنند کدام تحویل قبلاً پردازش شده است. اثرانگشت محتوا کمک می‌کند برابری معنایی آن بررسی شود. هنگام دریافت دوبارهٔ <span dir="ltr">`ScreeningCreatedV1`</span>، محتوای همسان نباید دوباره موجودی صندلی بسازد. اگر همان شناسه با محتوای دیگری برسد، تعارض باید آشکار شود. تصویر موجود از سانس نیز با هش بررسی می‌شود.

در <span dir="ltr">Fulfillment</span>، رسید <span dir="ltr">Inbox</span>، تغییر وضعیت فرایند و ایجاد کار مرتبط در یک تراکنش قرار دارند. اگر پیام تعارض داشته باشد و تراکنش برگردد، رسیدش هم نباید باقی بماند. در غیر این صورت دریافت دوبارهٔ همان پیام ممکن است به اشتباه پردازش‌شده تلقی شود.

این تضمین تا مرز تراکنش محلی معتبر است. برای اثر جداگانه‌ای مانند صدور بلیت یا بازپرداخت، مقصد هم باید بتواند هویت عملیات را تشخیص دهد. رسید <span dir="ltr">Inbox</span> نقطهٔ شروع تحلیل است و باید آن را تا مقصد دنبال کرد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۳۰–۴۱). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

دو نمونه از تست‌ها را کنار هم بگذار، تحویل دوباره با محتوای یکسان و تحویل با شناسهٔ یکسان و محتوای متفاوت. برای هر کدام تعداد رسیدهای <span dir="ltr">Inbox</span> و تغییرات موجودی یا وضعیت را مقایسه کن.

**نتیجهٔ مورد انتظار**

تکرار همسان نباید اثر تازه ایجاد کند. پیام متعارض باید بدون رسید معتبر و بدون تغییر وضعیت کسب‌وکار رد شود.

### تست‌های مرتبط

- <span dir="ltr">[BookingInboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingInboxPostgresTests.cs)</span>
- <span dir="ltr">[BookingInboxBrokerFailureTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingInboxBrokerFailureTests.cs)</span>
- <span dir="ltr">[FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingInboxPostgresTests|FullyQualifiedName~BookingInboxBrokerFailureTests|FullyQualifiedName~FulfillmentPostgresTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا پیامِ دارای شناسهٔ قبلی و محتوای تغییرکرده را رد می‌کنیم؟

<details>
<summary>پاسخ پیشنهادی</summary>

شناسه یک تحویل منطقی را معرفی می‌کند و اثرانگشت محتوای ثبت‌شدهٔ آن را نشان می‌دهد. پذیرفتن محتوای تازه با همان شناسه می‌تواند خطای تولیدکننده را پنهان کند یا تصمیم قبلی را تغییر دهد.

</details>

## حدود این مثال

پیش از تعیین سیاست حذف <span dir="ltr">Inbox</span>، مشخص کن یک پیام قدیمی تا چه زمانی ممکن است دوباره برسد و پس از آن چه رفتاری برای تعارض پذیرفتنی است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
