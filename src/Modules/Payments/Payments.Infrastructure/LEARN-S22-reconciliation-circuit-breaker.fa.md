<div dir="rtl" lang="fa">

# پیگیری نتیجهٔ پرداخت و محدودکردن تماس با درگاه · <span dir="ltr">S22</span>

> جلسهٔ ۲۲ از ۳۲ · هفتهٔ ۶، پرداخت و هماهنگی خرید · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) · [جلسه بعد](../../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)

## مسئلهٔ این جلسه

وقتی نتیجهٔ پرداخت معلوم نیست، پردازش‌گر باید همان عملیات را دوباره پیگیری کند. اگر خود درگاه هم پی‌درپی پاسخ ندهد، لازم است بخشی از تماس‌ها موقتاً متوقف شوند. این دو مسئله راه‌حل‌های جدا دارند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public bool TryEnter`</span>
2. <span dir="ltr">[PaymentStore.cs](PaymentStore.cs)</span>
3. <span dir="ltr">[SimulatedGateways.cs](SimulatedGateways.cs)</span>
4. <span dir="ltr">[GatewayWebhook.cs](GatewayWebhook.cs)</span>
5. <span dir="ltr">[PaymentIntent.cs](../Payments.Domain/PaymentIntent.cs)</span>
6. <span dir="ltr">[PHASE-04-PAYMENTS.fa.md](../../../../docs/education/PHASE-04-PAYMENTS.fa.md)</span>

## سازوکار و دلیل انتخاب

<span dir="ltr">`PaymentStore`</span> کار موعدرسیده را با اجاره و شمارهٔ نسل می‌گیرد و هویت تلاش را پیش از تماس بیرونی ثبت می‌کند. پردازش‌گر با مهلت تماس محدود همان شناسه را به شبیه‌ساز می‌فرستد. <span dir="ltr">Unknown</span> باعث زمان‌بندی تلاش بعدی می‌شود. نتیجهٔ برداشت موفق و پیام آن در یک تراکنش محلی ثبت می‌شوند. ورودی <span dir="ltr">Webhook</span> هم باید بتواند به همان هویت پایدار برسد.

مدارشکن <span dir="ltr">(Circuit Breaker)</span> فشار تماس را کنترل می‌کند. در حالت بسته تماس مجاز است. در حالت باز تا پایان مهلت خنک‌شدن تماسی آغاز نمی‌شود. در حالت نیمه‌باز یک تماس آزمایشی مجاز است تا معلوم شود درگاه دوباره پاسخ می‌دهد. در هنگام توقف برنامه، <span dir="ltr">`AbandonProbe`</span> اجازه می‌دهد آن مجوز آزمایشی آزاد شود.

مدارشکن شمار تماس‌ها با درگاه را محدود می‌کند. تشخیص اثر تکراری به شناسه و رسید همان عملیات بستگی دارد. در این مخزن حالت‌های مدارشکن صریح پیاده شده‌اند تا بتوان گذر از هر حالت را در تست دید.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs)</span> در نسخهٔ پایه است (خط‌های ۱۹–۳۰). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
public bool TryEnter(int gatewayIndex, DateTimeOffset now)
{
    lock (_sync)
    {
        var state = _states[gatewayIndex];
        if (state.HalfOpenInFlight) return false;
        if (state.OpenUntil is null) return true;
        if (now < state.OpenUntil) return false;
        // Admit only one probe after cooldown; another host or worker can still share this singleton.
        state.HalfOpenInFlight = true;
        return true;
    }
```

</div>

## تمرین و روش سنجش

تست رجیستری مدارشکن را با ساعت مصنوعی دنبال کن و برای هر حالت بنویس چند تماس مجاز است. بعد تست پرداخت نامعلوم یا <span dir="ltr">Webhook</span> را بررسی کن و هویت تلاش را قبل و بعد از پیگیری مقایسه کن.

**نتیجهٔ مورد انتظار**

در حالت نیمه‌باز فقط یک تماس آزمایشی باید در همان رجیستری مجاز باشد. توقف برنامه باید مجوز را آزاد کند و پیگیری پرداخت باید همچنان به عملیات اولیه مربوط باشد.

### تست‌های مرتبط

- <span dir="ltr">[GatewayCircuitRegistryTests.cs](../../../../tests/CinemaTicket.UnitTests/Payments/GatewayCircuitRegistryTests.cs)</span>
- <span dir="ltr">[PaymentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentPostgresTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~GatewayCircuitRegistryTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PaymentPostgresTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

آیا باز شدن مدارشکن نتیجهٔ عملیات قبلی را تعیین می‌کند؟

<details>
<summary>پاسخ پیشنهادی</summary>

مدارشکن تصمیم می‌گیرد تماس تازه اجازه دارد یا باید منتظر بماند. برای تعیین نتیجهٔ تلاش قبلی، رسید درگاه یا پیگیری همان عملیات با شناسهٔ ثبت‌شده لازم است.

</details>

## حدود این مثال

رجیستری درون همان فرایند است. در اجرای چند نمونه‌ای، هر نمونه وضعیت مدارشکن خودش را دارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
