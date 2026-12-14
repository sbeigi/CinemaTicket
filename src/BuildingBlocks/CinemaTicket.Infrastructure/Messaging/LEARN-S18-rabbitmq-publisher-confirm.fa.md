# S18 | RabbitMQ، MassTransit و Publisher Confirm

> دوره CinemaTicket — جلسه 18 از ۳۲ | هفته 5 — Reliable Messaging | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S17-transactional-outbox.fa.md) · [جلسه بعد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «RabbitMQ، MassTransit و Publisher Confirm» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S17](LEARN-S17-transactional-outbox.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs) — عبارت جست‌وجو: `class RabbitMqOutboxTransport`
2. [MessagingRegistration.cs](../../../Hosts/CinemaTicket.Api/MessagingRegistration.cs)
3. [OutboxPublisher.cs](OutboxPublisher.cs)
4. [PostgresOutbox.cs](PostgresOutbox.cs)
5. [ScreeningCreatedV1.cs](../../../Modules/Scheduling/Scheduling.Contracts/ScreeningCreatedV1.cs)

## تحلیل پیاده‌سازی و Trade-off

Exchange پیام را route می‌کند و Queue آن را برای مصرف نگه می‌دارد. در ثبت Messaging، queueهای مستقل برای Screening، اعمال Payment Capture در Booking و Fulfillment وجود دارد. Capture به exchange مشترک fan-out می‌شود تا مصرف‌کننده‌ها با هم برای یک پیام رقابت نکنند. Envelope و message identity حفظ می‌شوند.

Publisher confirm از broker درباره پذیرش publish خبر می‌دهد؛ consumer ACK درباره پایان delivery است و با publisher confirm یکی نیست. Mandatory routing و topology برای جلوگیری از گم‌شدن silent پیام اهمیت دارند. Publisher timeout را به شکست قابل retry تبدیل می‌کند و تنها با fence معتبر وضعیت published را ثبت می‌کند.

یک queue برای چند subscriber مستقل اشتباه است؛ competing consumers برای scale یک subscriber مناسب‌اند، اما هر subscriber نیازمند delivery خودش است.

## قطعه‌ای از سورس

گزیده واقعی از [RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs) در ZIP مبنا؛ شماره خطوط 12–23 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
public sealed class RabbitMqOutboxTransport(ISendEndpointProvider endpoints, IEnumerable<OutboxRoute> routes)
    : IOutboxTransport
{
    public async Task PublishAsync(OutboxClaim claim, CancellationToken token)
    {
        var route = routes.SingleOrDefault(route =>
            route.EventType == claim.EventType && route.ContractVersion == claim.ContractVersion);
        if (route is null)
            throw new OutboxPublishException(OutboxFailure.InvalidContract);

        JsonElement payload;
        try
```

## آزمایش و تمرین عملی

در RabbitMQ آزمایشی topology و queue bindingها را مشاهده کن. capture exchange و دو queue مصرف آن را پیدا کن. تست OutboxDeliveryRecovery را برای failure پیش از ثبت published دنبال کن.

**معیار مشاهده/پذیرش تمرین:** MessageId در ارسال مجدد ثابت باشد؛ publish confirm و consumer ACK را جدا ثبت کن.

### تست‌های مرجع

- [OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)
- [PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~PaymentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر Broker پیام را پذیرفته اما MarkPublished شکست بخورد چه می‌شود؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

همان MessageId ممکن است دوباره publish شود؛ Inbox مصرف‌کننده باید replay را تحمل کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

publisher confirm تضمین انجام اثر کسب‌وکار یا ترتیب جهانی پیام نیست.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
