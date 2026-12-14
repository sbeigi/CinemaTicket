<div dir="rtl" lang="fa">

# <span dir="ltr">S18</span> | <span dir="ltr">RabbitMQ</span>، <span dir="ltr">MassTransit</span> و <span dir="ltr">Publisher Confirm</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 18 از ۳۲ | هفته 5 — <span dir="ltr">Reliable Messaging</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S17-transactional-outbox.fa.md) · [جلسه بعد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">RabbitMQ</span>، <span dir="ltr">MassTransit</span> و <span dir="ltr">Publisher Confirm</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S17](LEARN-S17-transactional-outbox.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`class RabbitMqOutboxTransport`</span>
2. <span dir="ltr">[MessagingRegistration.cs](../../../Hosts/CinemaTicket.Api/MessagingRegistration.cs)</span>
3. <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span>
4. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span>
5. <span dir="ltr">[ScreeningCreatedV1.cs](../../../Modules/Scheduling/Scheduling.Contracts/ScreeningCreatedV1.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Exchange</span> پیام را <span dir="ltr">route</span> می‌کند و <span dir="ltr">Queue</span> آن را برای مصرف نگه می‌دارد. در ثبت <span dir="ltr">Messaging</span>، <span dir="ltr">queue</span>های مستقل برای <span dir="ltr">Screening</span>، اعمال <span dir="ltr">Payment Capture</span> در <span dir="ltr">Booking</span> و <span dir="ltr">Fulfillment</span> وجود دارد. <span dir="ltr">Capture</span> به <span dir="ltr">exchange</span> مشترک <span dir="ltr">fan-out</span> می‌شود تا مصرف‌کننده‌ها با هم برای یک پیام رقابت نکنند. <span dir="ltr">Envelope</span> و <span dir="ltr">message identity</span> حفظ می‌شوند.

<span dir="ltr">Publisher confirm</span> از <span dir="ltr">broker</span> درباره پذیرش <span dir="ltr">publish</span> خبر می‌دهد؛ <span dir="ltr">consumer ACK</span> درباره پایان <span dir="ltr">delivery</span> است و با <span dir="ltr">publisher confirm</span> یکی نیست. <span dir="ltr">Mandatory routing</span> و <span dir="ltr">topology</span> برای جلوگیری از گم‌شدن <span dir="ltr">silent</span> پیام اهمیت دارند. <span dir="ltr">Publisher timeout</span> را به شکست قابل <span dir="ltr">retry</span> تبدیل می‌کند و تنها با <span dir="ltr">fence</span> معتبر وضعیت <span dir="ltr">published</span> را ثبت می‌کند.

یک <span dir="ltr">queue</span> برای چند <span dir="ltr">subscriber</span> مستقل اشتباه است؛ <span dir="ltr">competing consumers</span> برای <span dir="ltr">scale</span> یک <span dir="ltr">subscriber</span> مناسب‌اند، اما هر <span dir="ltr">subscriber</span> نیازمند <span dir="ltr">delivery</span> خودش است.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 12–23 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

در <span dir="ltr">RabbitMQ</span> آزمایشی <span dir="ltr">topology</span> و <span dir="ltr">queue binding</span>ها را مشاهده کن. <span dir="ltr">capture exchange</span> و دو <span dir="ltr">queue</span> مصرف آن را پیدا کن. تست <span dir="ltr">OutboxDeliveryRecovery</span> را برای <span dir="ltr">failure</span> پیش از ثبت <span dir="ltr">published</span> دنبال کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">MessageId</span> در ارسال مجدد ثابت باشد؛ <span dir="ltr">publish confirm</span> و <span dir="ltr">consumer ACK</span> را جدا ثبت کن.

### تست‌های مرجع

- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~PaymentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر <span dir="ltr">Broker</span> پیام را پذیرفته اما <span dir="ltr">MarkPublished</span> شکست بخورد چه می‌شود؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

همان <span dir="ltr">MessageId</span> ممکن است دوباره <span dir="ltr">publish</span> شود؛ <span dir="ltr">Inbox</span> مصرف‌کننده باید <span dir="ltr">replay</span> را تحمل کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">publisher confirm</span> تضمین انجام اثر کسب‌وکار یا ترتیب جهانی پیام نیست.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
