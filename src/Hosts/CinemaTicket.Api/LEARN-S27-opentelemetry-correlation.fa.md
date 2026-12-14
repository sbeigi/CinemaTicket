<div dir="rtl" lang="fa">

# <span dir="ltr">S27</span> | <span dir="ltr">OpenTelemetry</span>، <span dir="ltr">Correlation</span> و <span dir="ltr">Cardinality</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 27 از ۳۲ | هفته 7 — <span dir="ltr">Performance</span> و <span dir="ltr">Observability</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه قبل](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) · [جلسه بعد](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">OpenTelemetry</span>، <span dir="ltr">Correlation</span> و <span dir="ltr">Cardinality</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S26](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[ObservabilityRegistration.cs](ObservabilityRegistration.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`tracing.SetSampler`</span>
2. <span dir="ltr">[otel-collector.yaml](../../../perf/otel-collector.yaml)</span>
3. <span dir="ltr">[OutboxPublisher.cs](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxPublisher.cs)</span>
4. <span dir="ltr">[PaymentReconciliationWorker.cs](../../Modules/Payments/Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>
5. <span dir="ltr">[FulfillmentConsumer.cs](../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
6. <span dir="ltr">[TelemetryGuard.cs](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/TelemetryGuard.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Trace</span> مسیر درخواست و پیام را برای نمونه‌ها نشان می‌دهد؛ <span dir="ltr">Metric</span> روند جمعی <span dir="ltr">latency</span>، <span dir="ltr">count</span> و <span dir="ltr">backlog</span> را می‌سنجد؛ <span dir="ltr">structured log</span> جزئیات رخداد را ثبت می‌کند. <span dir="ltr">Host</span> به‌صورت اختیاری <span dir="ltr">OTLP exporter</span> را تنظیم می‌کند و نسبت نمونه‌برداری پیش‌فرض <span dir="ltr">trace</span> پنج درصد است. <span dir="ltr">ASP.NET</span>، <span dir="ltr">HttpClient</span>، <span dir="ltr">runtime</span>، <span dir="ltr">Npgsql</span> و <span dir="ltr">meter</span>های اختصاصی در پیکربندی دیده می‌شوند.

<span dir="ltr">Label</span> با <span dir="ltr">ReservationId</span> یا <span dir="ltr">MessageId</span> تعداد سری‌های زمانی را بی‌حد زیاد می‌کند؛ <span dir="ltr">route template</span>، <span dir="ltr">schema</span> و نوع <span dir="ltr">outcome</span> مناسب‌ترند. <span dir="ltr">correlation/causation</span> و <span dir="ltr">OperationId</span> برای ردیابی منطقی مهم‌اند، ولی یکسان نیستند. حذف <span dir="ltr">raw path/query</span> از <span dir="ltr">trace</span> بخشی از کاهش افشای اطلاعات است، نه تضمین <span dir="ltr">scrub</span> همه <span dir="ltr">log</span>ها.

<span dir="ltr">Backlog gauge</span> و <span dir="ltr">oldest age</span> به تشخیص عقب‌افتادگی کمک می‌کنند؛ <span dir="ltr">scrape</span> واحد نشان‌دهنده <span dir="ltr">peak</span> یا <span dir="ltr">recovery</span> کامل نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[ObservabilityRegistration.cs](ObservabilityRegistration.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 26–37 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
tracing.SetSampler(new ParentBasedSampler(new TraceIdRatioBasedSampler(sampleRatio)));
tracing.AddAspNetCoreInstrumentation(options =>
    options.EnrichWithHttpRequest = static (activity, _) =>
    {
        // Route templates are safe; raw paths and query strings can contain identifiers or secrets.
        activity.SetTag("url.path", null);
        activity.SetTag("url.query", null);
        activity.SetTag("url.full", null);
    });
tracing.AddHttpClientInstrumentation();
tracing.AddSource(MassTransit.Logging.DiagnosticHeaders.DefaultListenerName);
Npgsql.TracerProviderBuilderExtensions.AddNpgsql(tracing);
```

</div>

## آزمایش و تمرین عملی

<span dir="ltr">collector</span> اختیاری <span dir="ltr">perf</span> را مطابق <span dir="ltr">runbook</span> روشن کن. یک <span dir="ltr">reservation</span> بفرست و <span dir="ltr">route template</span> در <span dir="ltr">metrics</span> و <span dir="ltr">correlation</span> در <span dir="ltr">trace/log</span> را بررسی کن. بررسی کن <span dir="ltr">metric label</span> شناسه‌های <span dir="ltr">high-cardinality</span> ندارد.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">route template</span> و <span dir="ltr">schema</span> از شناسه‌های پرکاردینالیتی متمایز باشند؛ دریافت <span dir="ltr">telemetry</span> با شواهد واقعی ثبت شود.

### تست‌های مرجع

- <span dir="ltr">[TelemetryGuardTests.cs](../../../tests/CinemaTicket.UnitTests/Payments/TelemetryGuardTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~TelemetryGuardTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">metrics</span> بدون <span dir="ltr">trace</span> هم مفید است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">metrics</span> برای روند و <span dir="ltr">alert</span> مقیاس‌پذیر است؛ <span dir="ltr">trace</span> برای علت‌یابی مسیر نمونه‌ای استفاده می‌شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">OpenTelemetry</span> هزینه <span dir="ltr">CPU</span>/حافظه و <span dir="ltr">polling</span> دارد؛ آن را رایگان یا تضمین پوشش کامل فرض نکن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
