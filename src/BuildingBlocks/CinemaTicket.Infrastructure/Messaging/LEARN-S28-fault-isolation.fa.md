<div dir="rtl" lang="fa">

# <span dir="ltr">S28</span> | <span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 28 از ۳۲ | هفته 7 — <span dir="ltr">Performance</span> و <span dir="ltr">Observability</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) · [جلسه بعد](../../../../docs/education/LEARN-S29-architecture-adr.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Fault Isolation</span>، <span dir="ltr">Telemetry Guard</span> و تحلیل بازیابی» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S27](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[TelemetryGuard.cs](TelemetryGuard.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public static void Record`</span>
2. <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span>
3. <span dir="ltr">[PaymentReconciliationWorker.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>
4. <span dir="ltr">[ScreeningCreatedConsumer.cs](../../../Modules/Booking/Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)</span>
5. <span dir="ltr">[PaymentCapturedConsumer.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentCapturedConsumer.cs)</span>
6. <span dir="ltr">[FulfillmentConsumer.cs](../../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
7. <span dir="ltr">[KNOWN-LIMITATIONS.md](../../../../docs/KNOWN-LIMITATIONS.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Telemetry</span> نباید <span dir="ltr">outcome</span> کسب‌وکار را تغییر دهد. <span dir="ltr">`Record`</span> و <span dir="ltr">`Observe`</span> خطاهای <span dir="ltr">callback</span> را ایزوله می‌کنند. در <span dir="ltr">Diff</span> نهایی، <span dir="ltr">`ReadBacklogAsync`</span> هم به <span dir="ltr">guard</span> افزوده شده است: خطای <span dir="ltr">query/publish</span> بلعیده و <span dir="ltr">shutdown cancellation</span> دوباره پرتاب می‌شود. <span dir="ltr">OutboxPublisher</span> و <span dir="ltr">PaymentReconciliationWorker</span> هر دو <span dir="ltr">query backlog</span> را از این مسیر فراخوانی می‌کنند؛ سه <span dir="ltr">Consumer</span> ثبت <span dir="ltr">Histogram</span> را در <span dir="ltr">finally guard</span> می‌کنند.

فرق <span dir="ltr">exception isolation</span> با <span dir="ltr">latency isolation</span> را درک کن: <span dir="ltr">query</span> کند همچنان می‌تواند شروع <span dir="ltr">durable work</span> را به تأخیر بیندازد. <span dir="ltr">metric stale</span> ممکن است مشکل را پنهان کند. تست <span dir="ltr">helper</span> ثابت می‌کند ادامه فراخواننده ممکن است، اما <span dir="ltr">fault injection</span> واقعی <span dir="ltr">Worker</span> نیست.

برای بازیابی، <span dir="ltr">evidence</span> اصلی <span dir="ltr">state</span> پایدار، <span dir="ltr">fence</span>، <span dir="ltr">receipt</span> و <span dir="ltr">backlog</span> است؛ <span dir="ltr">log</span> موفقیت به‌تنهایی ضمانت اثر نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[TelemetryGuard.cs](TelemetryGuard.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 7–18 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
    public static void Record(Action measurement)
    {
        try { measurement(); }
        catch (Exception) { /* Observability must not change durable work outcomes. */ }
    }

    public static IEnumerable<Measurement<T>> Observe<T>(Func<IEnumerable<Measurement<T>>> callback) where T : struct
    {
        try { return callback().ToArray(); }
        catch (Exception) { return []; }
    }
}
```

</div>

### تکمیل نهایی پس از <span dir="ltr">ZIP</span> (بر اساس <span dir="ltr">Diff</span> ارسالی)

<div dir="ltr" align="left">

```csharp
public static async Task ReadBacklogAsync<T>(Func<CancellationToken, Task<T>> read,
    Action<T> publish, CancellationToken token)
{
    try { publish(await read(token)); }
    catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
    catch (Exception) { /* Backlog telemetry is optional; worker processing continues. */ }
}
```

</div>

این تغییر در فایل نهایی <span dir="ltr">guard</span> همراه با فراخوانی آن در دو <span dir="ltr">worker</span> و <span dir="ltr">guard</span> شدن <span dir="ltr">histogram</span> هر سه <span dir="ltr">consumer</span> آمده است. این بخش از <span dir="ltr">Diff</span> نهایی است، نه قطعه‌کد استخراج‌شده از <span dir="ltr">ZIP</span> مبنا.

## آزمایش و تمرین عملی

تست <span dir="ltr">TelemetryGuard</span> را اجرا کن؛ یک <span dir="ltr">delegate throwing</span> و یک <span dir="ltr">CancellationToken</span> لغوشده را مقایسه کن. در شاخه آزمایشی، اثر شکست اختیاری <span dir="ltr">metric</span> را در برابر شکست <span dir="ltr">claim</span> واقعی تحلیل کن. اجرای <span dir="ltr">integration</span> اضافه را فقط روی <span dir="ltr">fixture disposable</span> انجام بده.

**معیار مشاهده/پذیرش تمرین:** خطای <span dir="ltr">helper</span> قابل ادامه و <span dir="ltr">shutdown cancellation</span> قابل مشاهده باشد؛ تفاوت پوشش <span dir="ltr">unit</span> و <span dir="ltr">worker</span> واقعی ثبت شود.

### تست‌های مرجع

- <span dir="ltr">[TelemetryGuardTests.cs](../../../../tests/CinemaTicket.UnitTests/Payments/TelemetryGuardTests.cs)</span>
- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~TelemetryGuardTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">catch</span> همه <span dir="ltr">Exception</span>ها در منطق <span dir="ltr">business</span> مناسب نیست اما در <span dir="ltr">telemetry guard</span> توجیه دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">telemetry</span> اختیاری است و نتیجه نباید به آن وابسته باشد؛ خطای <span dir="ltr">business</span> باید ثبت و به <span dir="ltr">retry/rollback</span> مناسب منتهی شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

نمونه زیر از <span dir="ltr">ZIP</span> پیش از <span dir="ltr">patch</span> است؛ متد <span dir="ltr">ReadBacklogAsync</span> و <span dir="ltr">call site</span>های نهایی از <span dir="ltr">Diff</span> ارسالی تأیید شده‌اند. کندی <span dir="ltr">query</span> همچنان یک ریسک است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
