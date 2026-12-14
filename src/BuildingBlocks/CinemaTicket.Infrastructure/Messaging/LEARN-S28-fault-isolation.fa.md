<div dir="rtl" lang="fa">

# جداسازی خطای تله‌متری از عملیات اصلی · <span dir="ltr">S28</span>

> جلسهٔ ۲۸ از ۳۲ · هفتهٔ ۷، کارایی و مشاهده‌پذیری · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) · [جلسه بعد](../../../../docs/education/LEARN-S29-architecture-adr.fa.md)

## مسئلهٔ این جلسه

اگر ثبت یک شاخص در پایان پردازش پیام شکست بخورد، نباید نتیجهٔ کاری را که پیش‌تر درست ثبت شده عوض کند. با این حال جلوگیری از انتشار استثنا، خودبه‌خود زمان اجرای آن عملیات را کوتاه نمی‌کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../Hosts/CinemaTicket.Api/LEARN-S27-opentelemetry-correlation.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[TelemetryGuard.cs](TelemetryGuard.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public static void Record`</span>
2. <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span>
3. <span dir="ltr">[PaymentReconciliationWorker.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentReconciliationWorker.cs)</span>
4. <span dir="ltr">[ScreeningCreatedConsumer.cs](../../../Modules/Booking/Booking.Infrastructure/Messaging/ScreeningCreatedConsumer.cs)</span>
5. <span dir="ltr">[PaymentCapturedConsumer.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentCapturedConsumer.cs)</span>
6. <span dir="ltr">[FulfillmentConsumer.cs](../../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
7. <span dir="ltr">[KNOWN-LIMITATIONS.md](../../../../docs/KNOWN-LIMITATIONS.md)</span>

## سازوکار و دلیل انتخاب

<span dir="ltr">`TelemetryGuard`</span> در <span dir="ltr">`Record`</span> و <span dir="ltr">`Observe`</span> شکست اجرای تابع ثبت شاخص را از مسیر اصلی جدا می‌کند. <span dir="ltr">`ReadBacklogAsync`</span> همین مرز را برای خواندن و انتشار شاخص عقب‌ماندگی می‌سازد و لغو هنگام توقف برنامه را به فراخواننده برمی‌گرداند. مسیرهای منتشرکنندهٔ <span dir="ltr">Outbox</span> و پیگیری پرداخت از آن استفاده می‌کنند. در چند مصرف‌کننده هم ثبت هیستوگرام در بخش پایانی محافظت شده است.

میان «خطا به فراخواننده نمی‌رسد» و «فراخواننده منتظر نمی‌ماند» فرق بگذار. پرس‌وجوی کند ممکن است آغاز کار اصلی را عقب بیندازد. شاخص قدیمی نیز می‌تواند تصویر ناقصی از وضعیت صف بدهد. یک تست واحد روی کمک‌تابع بررسی می‌کند که قرارداد تابع رعایت شود؛ رفتار پردازش‌گر زیر بار به تست جدا نیاز دارد.

برای اثبات بازیابی به دادهٔ پایدار رجوع کن. وضعیت، شمارهٔ نسل مالک، رسید مقصد و روند عقب‌ماندگی کنار هم می‌گویند آیا کار انجام شده و چه کاری باقی مانده است.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[TelemetryGuard.cs](TelemetryGuard.cs)</span> در نسخهٔ پایه است (خط‌های ۷–۱۸). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

در تست، یک تابع ثبت شاخصِ خطادار و یک نمونهٔ لغو هنگام توقف را مقایسه کن. سپس روی کد علامت بزن اگر خطا به‌جای شاخص، در گرفتن خودِ کار رخ دهد، کدام وضعیت باید در پایگاه داده بماند.

**نتیجهٔ مورد انتظار**

در حالت نخست مسیر اصلی باید ادامه پیدا کند. در حالت لغو هنگام توقف، فراخواننده باید درخواست توقف را ببیند. دامنهٔ چیزی را که تست واحد نشان می‌دهد در یادداشت مشخص کن.

### تست‌های مرتبط

- <span dir="ltr">[TelemetryGuardTests.cs](../../../../tests/CinemaTicket.UnitTests/Payments/TelemetryGuardTests.cs)</span>
- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~TelemetryGuardTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا ثبت خطای شاخص و شکست منطق اصلی را یکسان مدیریت نمی‌کنیم؟

<details>
<summary>پاسخ پیشنهادی</summary>

خطای شاخص نباید نتیجهٔ کسب‌وکارِ ثبت‌شده را برگرداند یا باعث تحویل دوباره شود. در عملیات اصلی، پنهان کردن استثنا می‌تواند کار انجام‌نشده را موفق جلوه دهد. لغو برای توقف برنامه نیز باید به مسیر اصلی منتقل شود.

</details>

## حدود این مثال

نمونهٔ کد این درس از نسخهٔ پایه است. برای <span dir="ltr">`ReadBacklogAsync`</span> و محل‌های فراخوانی آن، نسخهٔ جاری سورس را باز کن. اثر کندی پرس‌وجو همچنان نیازمند اندازه‌گیری است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
