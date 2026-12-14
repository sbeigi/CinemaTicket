<div dir="rtl" lang="fa">

# ردیابی، شاخص‌ها و شمار برچسب‌های <span dir="ltr">OpenTelemetry</span> · <span dir="ltr">S27</span>

> جلسهٔ ۲۷ از ۳۲ · هفتهٔ ۷، کارایی و مشاهده‌پذیری · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه قبل](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) · [جلسه بعد](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)

## مسئلهٔ این جلسه

اگر زمان رزرو بالا برود، یک نمودار می‌گوید چه زمانی وضع عوض شده، یک ردگیری نمونه نشان می‌دهد کدام مرحله کند بوده و گزارش ساخت‌یافته جزئیات رخداد را در اختیار می‌گذارد. با سه ابزار به سه پرسش متفاوت پاسخ می‌دهیم.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[ObservabilityRegistration.cs](ObservabilityRegistration.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`tracing.SetSampler`</span>
2. <span dir="ltr">[otel-collector.yaml](../../../perf/otel-collector.yaml)</span>
3. <span dir="ltr">[OutboxPublisher.cs](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxPublisher.cs)</span>
4. <span dir="ltr">[PaymentReconciliationWorker.cs](../../Modules/Payments/Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>
5. <span dir="ltr">[FulfillmentConsumer.cs](../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
6. <span dir="ltr">[TelemetryGuard.cs](../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/TelemetryGuard.cs)</span>

## سازوکار و دلیل انتخاب

ردگیری <span dir="ltr">(Trace)</span> مسیر نمونه‌ای از درخواست‌ها و پیام‌ها را دنبال می‌کند. شاخص <span dir="ltr">(Metric)</span> برای روند جمعی زمان پاسخ، شمار درخواست و عقب‌ماندگی مفید است. در <span dir="ltr">`ObservabilityRegistration.cs`</span> منابع داده و تنظیم نمونه‌برداری را پیدا کن. نرخ پیش‌فرض ردیابی پنج درصد است و امکان فرستادن داده از طریق <span dir="ltr">OTLP</span> وجود دارد.

اگر شمارهٔ رزرو یا شناسهٔ هر پیام را برچسب شاخص کنی، به ازای هر مقدار تازه ممکن است یک سری زمانی تازه بسازی. الگوی مسیر <span dir="ltr">HTTP</span>، طرح‌واره و نوع نتیجه دامنهٔ کوچک‌تری دارند. برای پیوند رخدادهای مربوط به یک خرید، شناسهٔ هم‌بستگی، علت پیام و شناسهٔ عملیات را در گزارش یا ردگیری بررسی کن؛ هر کدام رابطهٔ متفاوتی را نشان می‌دهد.

شمار کار عقب‌مانده و سن قدیمی‌ترین کار را کنار هم بخوان. تعداد ثابت همراه با افزایش سن می‌تواند از گیر کردن یک کار خبر بدهد. برای قضاوت دربارهٔ بهبود پس از اختلال، روند چند نمونه را بررسی کن.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[ObservabilityRegistration.cs](ObservabilityRegistration.cs)</span> در نسخهٔ پایه است (خط‌های ۲۶–۳۷). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

طبق <span dir="ltr">Runbook</span> گردآورنده را روی محیط آزمایشی فعال کن. یک درخواست رزرو را از الگوی مسیر در شاخص‌ها تا شناسهٔ هم‌بستگی در ردگیری یا گزارش دنبال کن و برچسب‌های شاخص را یادداشت کن.

**نتیجهٔ مورد انتظار**

بتوانی نشان بدهی کدام برچسب برای جمع‌بندی شاخص است و کدام شناسه برای پیگیری یک رخداد. اگر ردگیری نمونه‌برداری نشده، آن را با نبود مطلق تله‌متری اشتباه نگیر.

### تست‌های مرتبط

- <span dir="ltr">[TelemetryGuardTests.cs](../../../tests/CinemaTicket.UnitTests/Payments/TelemetryGuardTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~TelemetryGuardTests"
```

</div>

## پرسش برای سنجش فهم

اگر یک درخواست ردگیری نشده باشد، شاخص‌ها هنوز چه کمکی می‌کنند؟

<details>
<summary>پاسخ پیشنهادی</summary>

شاخص‌ها روند جمعی خطا، زمان پاسخ و عقب‌ماندگی را نشان می‌دهند. می‌توان از تغییر روند برای پیدا کردن بازهٔ اختلال استفاده کرد و بعد جزئیات نمونه‌های موجود را در ردگیری یا گزارش خواند.

</details>

## حدود این مثال

گردآوری داده برای پردازنده، حافظه و پایگاه داده هزینه دارد. حذف مسیر خام و رشتهٔ پرس‌وجو از یک ردگیری فقط بخشی از کنترل اطلاعات ثبت‌شده است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
