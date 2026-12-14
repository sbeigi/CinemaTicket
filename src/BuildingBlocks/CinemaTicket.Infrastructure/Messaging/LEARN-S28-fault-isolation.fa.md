# S28 | Fault Isolation، Telemetry Guard و تحلیل بازیابی

> دوره CinemaTicket — جلسه 28 از ۳۲ | هفته 7 — Performance و Observability | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) · [جلسه بعد](../../../../docs/education/LEARN-S29-architecture-adr.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Fault Isolation، Telemetry Guard و تحلیل بازیابی» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S27](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [TelemetryGuard.cs](TelemetryGuard.cs) — عبارت جست‌وجو: `public static void Record`
2. [OutboxPublisher.cs](OutboxPublisher.cs)
3. [PaymentReconciliationWorker.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentReconciliationWorker.cs)
4. [ScreeningCreatedConsumer.cs](../../../Modules/Booking/Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)
5. [PaymentCapturedConsumer.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentCapturedConsumer.cs)
6. [FulfillmentConsumer.cs](../../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)
7. [KNOWN-LIMITATIONS.md](../../../../docs/KNOWN-LIMITATIONS.md)

## تحلیل پیاده‌سازی و Trade-off

Telemetry نباید outcome کسب‌وکار را تغییر دهد. `Record` و `Observe` خطاهای callback را ایزوله می‌کنند. در Diff نهایی، `ReadBacklogAsync` هم به guard افزوده شده است: خطای query/publish بلعیده و shutdown cancellation دوباره پرتاب می‌شود. OutboxPublisher و PaymentReconciliationWorker هر دو query backlog را از این مسیر فراخوانی می‌کنند؛ سه Consumer ثبت Histogram را در finally guard می‌کنند.

فرق exception isolation با latency isolation را درک کن: query کند همچنان می‌تواند شروع durable work را به تأخیر بیندازد. metric stale ممکن است مشکل را پنهان کند. تست helper ثابت می‌کند ادامه فراخواننده ممکن است، اما fault injection واقعی Worker نیست.

برای بازیابی، evidence اصلی state پایدار، fence، receipt و backlog است؛ log موفقیت به‌تنهایی ضمانت اثر نیست.

## قطعه‌ای از سورس

گزیده واقعی از [TelemetryGuard.cs](TelemetryGuard.cs) در ZIP مبنا؛ شماره خطوط 7–18 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

### تکمیل نهایی پس از ZIP (بر اساس Diff ارسالی)

```csharp
public static async Task ReadBacklogAsync<T>(Func<CancellationToken, Task<T>> read,
    Action<T> publish, CancellationToken token)
{
    try { publish(await read(token)); }
    catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
    catch (Exception) { /* Backlog telemetry is optional; worker processing continues. */ }
}
```

این تغییر در فایل نهایی guard همراه با فراخوانی آن در دو worker و guard شدن histogram هر سه consumer آمده است. این بخش از Diff نهایی است، نه قطعه‌کد استخراج‌شده از ZIP مبنا.

## آزمایش و تمرین عملی

تست TelemetryGuard را اجرا کن؛ یک delegate throwing و یک CancellationToken لغوشده را مقایسه کن. در شاخه آزمایشی، اثر شکست اختیاری metric را در برابر شکست claim واقعی تحلیل کن. اجرای integration اضافه را فقط روی fixture disposable انجام بده.

**معیار مشاهده/پذیرش تمرین:** خطای helper قابل ادامه و shutdown cancellation قابل مشاهده باشد؛ تفاوت پوشش unit و worker واقعی ثبت شود.

### تست‌های مرجع

- [TelemetryGuardTests.cs](../../../../tests/CinemaTicket.UnitTests/Payments/TelemetryGuardTests.cs)
- [OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)
- [FulfillmentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~TelemetryGuardTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~FulfillmentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا catch همه Exceptionها در منطق business مناسب نیست اما در telemetry guard توجیه دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

telemetry اختیاری است و نتیجه نباید به آن وابسته باشد؛ خطای business باید ثبت و به retry/rollback مناسب منتهی شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

نمونه زیر از ZIP پیش از patch است؛ متد ReadBacklogAsync و call siteهای نهایی از Diff ارسالی تأیید شده‌اند. کندی query همچنان یک ریسک است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
