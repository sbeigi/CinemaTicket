# S19 | Inbox، Duplicate و پیام ناسازگار

> دوره CinemaTicket — جلسه 19 از ۳۲ | هفته 5 — Reliable Messaging | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Inbox، Duplicate و پیام ناسازگار» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S18](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S18-rabbitmq-publisher-confirm.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `public async Task<Result<ScreeningEventProcessingOutcome>> ProcessAsync`
2. [ScreeningCreatedConsumer.cs](Messaging/ScreeningCreatedConsumer.cs)
3. [FulfillmentConsumer.cs](../../Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)
4. [PaymentBookingResolution.cs](../../Payments/Payments.Infrastructure/PaymentBookingResolution.cs)
5. [PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

Inbox receipt و اثر محلی باید در یک transaction ثبت شوند. Booking برای ScreeningCreated از هویت consumer/message و fingerprint قرارداد استفاده می‌کند؛ duplicate همانی بدون تکرار اثر پذیرفته می‌شود، اما reuse یک MessageId با محتوای متفاوت خطای قرارداد است. Snapshot موجود نیز با hash بررسی می‌شود.

در Fulfillment receipt و state transition و job در یک transaction هستند. در conflict، rollback صریح receipt مانع پذیرفته‌شدن بعدی پیام ناسازگار می‌شود. Delivery پس از commit و قبل از consumer ACK ممکن است دوباره برسد. این حالت به جای اتکا به exactly-once broker در سطح مصرف‌کننده مدیریت می‌شود.

اثر بین ماژولی که transaction جدا دارد نیازمند business idempotency نیز هست؛ Inbox به تنهایی برای پرداخت یا Ticket کافی نیست.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 30–41 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست duplicate با MessageId یکسان و fingerprint متفاوت را پیدا کن. تعداد receipt و inventory/process قبل و بعد را مقایسه کن. سپس تست broker failure پس از commit پیش از ACK را بخوان و دلیل replay را توضیح بده.

**معیار مشاهده/پذیرش تمرین:** replay همانی اثر جدید نداشته باشد؛ fingerprint ناسازگار receipt یا تغییر state معتبر نسازد.

### تست‌های مرجع

- [BookingInboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingInboxPostgresTests.cs)
- [BookingInboxBrokerFailureTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingInboxBrokerFailureTests.cs)
- [FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingInboxPostgresTests|FullyQualifiedName~BookingInboxBrokerFailureTests|FullyQualifiedName~FulfillmentPostgresTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا duplicate پیام با fingerprint متفاوت نباید موفق تلقی شود؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

ممکن است corruption یا reuse نادرست identity باشد؛ پذیرفتن آن یک خطای قرارداد را پنهان می‌کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

حذف Inbox بدون replay horizon، conflict detection آینده را تضعیف می‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
