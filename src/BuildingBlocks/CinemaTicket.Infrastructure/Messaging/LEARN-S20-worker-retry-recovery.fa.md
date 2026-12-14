# S20 | Outbox Worker، Retry و بازیابی Broker

> دوره CinemaTicket — جلسه 20 از ۳۲ | هفته 5 — Reliable Messaging | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) · [جلسه بعد](../../../Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Outbox Worker، Retry و بازیابی Broker» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S19](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [OutboxPublisher.cs](OutboxPublisher.cs) — عبارت جست‌وجو: `private async Task ProcessBatchAsync`
2. [PostgresOutbox.cs](PostgresOutbox.cs)
3. [OutboxRetentionWorker.cs](OutboxRetentionWorker.cs)
4. [MessagingRegistration.cs](../../../Hosts/CinemaTicket.Api/MessagingRegistration.cs)
5. [PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

Worker در هر دور scope ایجاد می‌کند و برای schemaهای ثبت‌شده batch پردازش می‌کند. claim wave فقط به اندازه concurrency انجام می‌شود تا کار بدون انتظار طولانی تحت lease بماند. ارسال بیرون از transaction و با timeout انجام می‌شود. backoff نمایی و jitter از retry هم‌زمان شدید جلوگیری می‌کنند؛ پس از سقف تلاش، پیام failed می‌شود و requeue صریح دارد.

در outage، business write می‌تواند commit شود و Outbox pending باقی بماند. پس از بازگشت broker یا restart API همان identity منتشر می‌شود. `UpdateOwnedAsync` هنگام تغییر وضعیت، owner/fence و زمان lease را کنترل می‌کند. retention فقط published قدیمی را حذف می‌کند.

بین failure قابل retry و قرارداد نامعتبر دائمی تمایز بگذار؛ retry بی‌پایان poison message مفید نیست.

## قطعه‌ای از سورس

گزیده واقعی از [OutboxPublisher.cs](OutboxPublisher.cs) در ZIP مبنا؛ شماره خطوط 70–81 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

طبق runbook روی stack disposable، RabbitMQ را متوقف کن، یک reservation ایجاد کن و MessageId pending را ثبت کن. API را restart و broker را برگردان؛ همان ID باید به published برسد. receipt و اثر business را با SQL read-only بررسی کن.

**معیار مشاهده/پذیرش تمرین:** پیام ابتدا pending و سپس published شود؛ identity ثابت بماند و اثر مصرف فقط یک بار ثبت شود.

### تست‌های مرجع

- [OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)
- [OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)
- [PublishedOutboxRetentionTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~OutboxPostgresTests|FullyQualifiedName~PublishedOutboxRetentionTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا claim همه پیام‌ها در ابتدای batch بزرگ ریسک دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

کارهای انتهای batch ممکن است قبل از ارسال lease را از دست بدهند؛ claim wave متناسب concurrency این فاصله را محدود می‌کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

در patch نهایی خطای query backlog guard شده؛ کندی خود query همچنان ممکن است پردازش را به تأخیر اندازد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
