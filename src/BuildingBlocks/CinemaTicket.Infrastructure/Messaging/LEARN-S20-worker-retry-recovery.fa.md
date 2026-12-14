<div dir="rtl" lang="fa">

# <span dir="ltr">S20</span> | <span dir="ltr">Outbox Worker</span>، <span dir="ltr">Retry</span> و بازیابی <span dir="ltr">Broker</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 20 از ۳۲ | هفته 5 — <span dir="ltr">Reliable Messaging</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) · [جلسه بعد](../../../Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Outbox Worker</span>، <span dir="ltr">Retry</span> و بازیابی <span dir="ltr">Broker</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S19](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`private async Task ProcessBatchAsync`</span>
2. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span>
3. <span dir="ltr">[OutboxRetentionWorker.cs](OutboxRetentionWorker.cs)</span>
4. <span dir="ltr">[MessagingRegistration.cs](../../../Hosts/CinemaTicket.Api/MessagingRegistration.cs)</span>
5. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Worker</span> در هر دور <span dir="ltr">scope</span> ایجاد می‌کند و برای <span dir="ltr">schema</span>های ثبت‌شده <span dir="ltr">batch</span> پردازش می‌کند. <span dir="ltr">claim wave</span> فقط به اندازه <span dir="ltr">concurrency</span> انجام می‌شود تا کار بدون انتظار طولانی تحت <span dir="ltr">lease</span> بماند. ارسال بیرون از <span dir="ltr">transaction</span> و با <span dir="ltr">timeout</span> انجام می‌شود. <span dir="ltr">backoff</span> نمایی و <span dir="ltr">jitter</span> از <span dir="ltr">retry</span> هم‌زمان شدید جلوگیری می‌کنند؛ پس از سقف تلاش، پیام <span dir="ltr">failed</span> می‌شود و <span dir="ltr">requeue</span> صریح دارد.

در <span dir="ltr">outage</span>، <span dir="ltr">business write</span> می‌تواند <span dir="ltr">commit</span> شود و <span dir="ltr">Outbox pending</span> باقی بماند. پس از بازگشت <span dir="ltr">broker</span> یا <span dir="ltr">restart API</span> همان <span dir="ltr">identity</span> منتشر می‌شود. <span dir="ltr">`UpdateOwnedAsync`</span> هنگام تغییر وضعیت، <span dir="ltr">owner/fence</span> و زمان <span dir="ltr">lease</span> را کنترل می‌کند. <span dir="ltr">retention</span> فقط <span dir="ltr">published</span> قدیمی را حذف می‌کند.

بین <span dir="ltr">failure</span> قابل <span dir="ltr">retry</span> و قرارداد نامعتبر دائمی تمایز بگذار؛ <span dir="ltr">retry</span> بی‌پایان <span dir="ltr">poison message</span> مفید نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 70–81 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
private async Task ProcessBatchAsync(PostgresOutbox store, CancellationToken token)
{
    // A claim wave contains only work that can attempt publication immediately.
    var remaining = options.BatchSize;
    while (remaining > 0)
    {
        var requested = Math.Min(remaining, options.Concurrency);
        var claims = await store.ClaimAsync(_owner, requested, options.LeaseDuration, token);
        await Task.WhenAll(claims.Select(claim => PublishOneAsync(store, claim, token)));
        if (claims.Count < requested)
            break;

```

</div>

## آزمایش و تمرین عملی

طبق <span dir="ltr">runbook</span> روی <span dir="ltr">stack disposable</span>، <span dir="ltr">RabbitMQ</span> را متوقف کن، یک <span dir="ltr">reservation</span> ایجاد کن و <span dir="ltr">MessageId pending</span> را ثبت کن. <span dir="ltr">API</span> را <span dir="ltr">restart</span> و <span dir="ltr">broker</span> را برگردان؛ همان <span dir="ltr">ID</span> باید به <span dir="ltr">published</span> برسد. <span dir="ltr">receipt</span> و اثر <span dir="ltr">business</span> را با <span dir="ltr">SQL read-only</span> بررسی کن.

**معیار مشاهده/پذیرش تمرین:** پیام ابتدا <span dir="ltr">pending</span> و سپس <span dir="ltr">published</span> شود؛ <span dir="ltr">identity</span> ثابت بماند و اثر مصرف فقط یک بار ثبت شود.

### تست‌های مرجع

- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)</span>
- <span dir="ltr">[PublishedOutboxRetentionTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~OutboxPostgresTests|FullyQualifiedName~PublishedOutboxRetentionTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">claim</span> همه پیام‌ها در ابتدای <span dir="ltr">batch</span> بزرگ ریسک دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

کارهای انتهای <span dir="ltr">batch</span> ممکن است قبل از ارسال <span dir="ltr">lease</span> را از دست بدهند؛ <span dir="ltr">claim wave</span> متناسب <span dir="ltr">concurrency</span> این فاصله را محدود می‌کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

در <span dir="ltr">patch</span> نهایی خطای <span dir="ltr">query backlog guard</span> شده؛ کندی خود <span dir="ltr">query</span> همچنان ممکن است پردازش را به تأخیر اندازد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
