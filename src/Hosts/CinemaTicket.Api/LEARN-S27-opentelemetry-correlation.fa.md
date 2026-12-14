# S27 | OpenTelemetry، Correlation و Cardinality

> دوره CinemaTicket — جلسه 27 از ۳۲ | هفته 7 — Performance و Observability | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه قبل](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) · [جلسه بعد](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «OpenTelemetry، Correlation و Cardinality» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S26](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [ObservabilityRegistration.cs](ObservabilityRegistration.cs) — عبارت جست‌وجو: `tracing.SetSampler`
2. [otel-collector.yaml](../../../perf/otel-collector.yaml)
3. [OutboxPublisher.cs](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxPublisher.cs)
4. [PaymentReconciliationWorker.cs](../../Modules/Payments/Payments.Infrastructure/PaymentReconciliationWorker.cs)
5. [FulfillmentConsumer.cs](../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)
6. [TelemetryGuard.cs](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/TelemetryGuard.cs)

## تحلیل پیاده‌سازی و Trade-off

Trace مسیر درخواست و پیام را برای نمونه‌ها نشان می‌دهد؛ Metric روند جمعی latency، count و backlog را می‌سنجد؛ structured log جزئیات رخداد را ثبت می‌کند. Host به‌صورت اختیاری OTLP exporter را تنظیم می‌کند و نسبت نمونه‌برداری پیش‌فرض trace پنج درصد است. ASP.NET، HttpClient، runtime، Npgsql و meterهای اختصاصی در پیکربندی دیده می‌شوند.

Label با ReservationId یا MessageId تعداد سری‌های زمانی را بی‌حد زیاد می‌کند؛ route template، schema و نوع outcome مناسب‌ترند. correlation/causation و OperationId برای ردیابی منطقی مهم‌اند، ولی یکسان نیستند. حذف raw path/query از trace بخشی از کاهش افشای اطلاعات است، نه تضمین scrub همه logها.

Backlog gauge و oldest age به تشخیص عقب‌افتادگی کمک می‌کنند؛ scrape واحد نشان‌دهنده peak یا recovery کامل نیست.

## قطعه‌ای از سورس

گزیده واقعی از [ObservabilityRegistration.cs](ObservabilityRegistration.cs) در ZIP مبنا؛ شماره خطوط 26–37 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

collector اختیاری perf را مطابق runbook روشن کن. یک reservation بفرست و route template در metrics و correlation در trace/log را بررسی کن. بررسی کن metric label شناسه‌های high-cardinality ندارد.

**معیار مشاهده/پذیرش تمرین:** route template و schema از شناسه‌های پرکاردینالیتی متمایز باشند؛ دریافت telemetry با شواهد واقعی ثبت شود.

### تست‌های مرجع

- [TelemetryGuardTests.cs](../../../tests/CinemaTicket.UnitTests/Payments/TelemetryGuardTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~TelemetryGuardTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا metrics بدون trace هم مفید است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

metrics برای روند و alert مقیاس‌پذیر است؛ trace برای علت‌یابی مسیر نمونه‌ای استفاده می‌شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

OpenTelemetry هزینه CPU/حافظه و polling دارد؛ آن را رایگان یا تضمین پوشش کامل فرض نکن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
