<div dir="rtl" lang="fa">

# مسیر پیام در <span dir="ltr">RabbitMQ</span> و تأیید انتشار · <span dir="ltr">S18</span>

> جلسهٔ ۱۸ از ۳۲ · هفتهٔ ۵، پیام‌رسانی قابل بازیابی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S17-transactional-outbox.fa.md) · [جلسه بعد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)

## مسئلهٔ این جلسه

وقتی فرستنده می‌گوید «پیام ارسال شد»، باید بدانیم چه چیزی را دیده است. پذیرفتن پیام توسط <span dir="ltr">RabbitMQ</span> و پایان پردازش آن توسط مصرف‌کننده دو مرحلهٔ مستقل‌اند و شکست میان آن‌ها رفتار سیستم را تعیین می‌کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S17-transactional-outbox.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`class RabbitMqOutboxTransport`</span>
2. <span dir="ltr">[MessagingRegistration.cs](../../../Hosts/CinemaTicket.Api/MessagingRegistration.cs)</span>
3. <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span>
4. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span>
5. <span dir="ltr">[ScreeningCreatedV1.cs](../../../Modules/Scheduling/Scheduling.Contracts/ScreeningCreatedV1.cs)</span>

## سازوکار و دلیل انتخاب

<span dir="ltr">Exchange</span> بر اساس اتصال‌ها پیام را به صف‌ها می‌رساند. صف پیام را برای مصرف نگه می‌دارد. در جریان برداشت وجه، مصرف‌کننده‌های مستقل باید نسخهٔ خودشان را دریافت کنند، بنابراین پیام به صف‌های مرتبط می‌رسد. چند پردازش‌گرِ یک مصرف‌کننده می‌توانند روی یک صف رقابت کنند تا بار کار میانشان تقسیم شود.

تأیید انتشار خبر می‌دهد که کارگزار انتشار را پذیرفته است. <span dir="ltr">ACK</span> مصرف‌کننده به تحویل مشخص مربوط است و پس از رسیدگی به آن اعلام می‌شود. بررسی مسیر‌یابی نیز اهمیت دارد، چون پیام باید صف مقصد قابل استفاده داشته باشد. اگر انتشار یا ثبت وضعیت محلی به مشکل بخورد، فرستنده ممکن است دوباره همان شناسه را منتشر کند.

در <span dir="ltr">`RabbitMqOutboxTransport`</span> مسیر ارسال را ببین و بعد سراغ پیکربندی صف‌ها و اتصال‌ها برو. در آخر مسیر تغییر وضعیت <span dir="ltr">Outbox</span> را دنبال کن تا روشن شود ثبت «منتشر شده» به کدام دریافت تأیید و کدام مالکیت معتبر وابسته است.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[RabbitMqOutboxTransport.cs](RabbitMqOutboxTransport.cs)</span> در نسخهٔ پایه است (خط‌های ۱۲–۲۳). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

در <span dir="ltr">RabbitMQ</span> آزمایشی، <span dir="ltr">Exchange</span> پیام برداشت وجه و صف‌های متصل را پیدا کن. در تست بازیابی ارسال هم وقفهٔ پیش از ثبت وضعیت منتشرشده را علامت بزن و شناسهٔ پیام را در هر دو تلاش مقایسه کن.

**نتیجهٔ مورد انتظار**

در ارسال دوباره، شناسه باید ثابت بماند. برای تأیید انتشار و <span dir="ltr">ACK</span> مصرف‌کننده دو شاهد جدا ثبت کن.

### تست‌های مرتبط

- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~PaymentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

اگر <span dir="ltr">RabbitMQ</span> انتشار را بپذیرد و ثبت وضعیت محلی شکست بخورد، دفعهٔ بعد چه می‌بینیم؟

<details>
<summary>پاسخ پیشنهادی</summary>

رکورد محلی هنوز منتشرشده ثبت نشده و ممکن است پس از پایان اجاره دوباره انتخاب شود. فرستنده همان شناسه را استفاده می‌کند و مصرف‌کننده برای تشخیص تکرار به <span dir="ltr">Inbox</span> نگاه می‌کند.

</details>

## حدود این مثال

از تأیید انتشار می‌توان پذیرش پیام را نتیجه گرفت. برای بررسی اثر نهایی کسب‌وکار یا ترتیب رسیدن چند پیام، شواهد سمت مصرف‌کننده لازم است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
