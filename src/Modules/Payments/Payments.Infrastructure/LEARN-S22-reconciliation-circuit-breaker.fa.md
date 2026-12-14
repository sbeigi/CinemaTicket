<div dir="rtl" lang="fa">

# <span dir="ltr">S22</span> | <span dir="ltr">Reconciliation</span>، <span dir="ltr">Gateway Simulator</span> و <span dir="ltr">Circuit Breaker</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 22 از ۳۲ | هفته 6 — <span dir="ltr">Payments</span> و <span dir="ltr">Saga</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) · [جلسه بعد](../../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Reconciliation</span>، <span dir="ltr">Gateway Simulator</span> و <span dir="ltr">Circuit Breaker</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S21](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public bool TryEnter`</span>
2. <span dir="ltr">[PaymentStore.cs](PaymentStore.cs)</span>
3. <span dir="ltr">[SimulatedGateways.cs](SimulatedGateways.cs)</span>
4. <span dir="ltr">[GatewayWebhook.cs](GatewayWebhook.cs)</span>
5. <span dir="ltr">[PaymentIntent.cs](../Payments.Domain/PaymentIntent.cs)</span>
6. <span dir="ltr">[PHASE-04-PAYMENTS.fa.md](../../../../docs/education/PHASE-04-PAYMENTS.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">`PaymentStore`</span> کار <span dir="ltr">due</span> را با <span dir="ltr">lease/fence claim</span> و <span dir="ltr">attempt</span> پایدار را پیش از <span dir="ltr">external call</span> ذخیره می‌کند. <span dir="ltr">Reconciliation Worker</span> با <span dir="ltr">timeout</span> محدود همان <span dir="ltr">operation</span> را به شبیه‌ساز می‌فرستد. پاسخ <span dir="ltr">Unknown job</span> را با <span dir="ltr">backoff</span> به آینده منتقل می‌کند؛ <span dir="ltr">Capture</span> با <span dir="ltr">Outbox</span> در <span dir="ltr">commit</span> محلی ثبت می‌شود. <span dir="ltr">Webhook</span> نیز باید <span dir="ltr">identity</span> معتبر و مسیر <span dir="ltr">durable</span> داشته باشد.

<span dir="ltr">Circuit registry</span> در <span dir="ltr">process</span> با <span dir="ltr">lock</span> کوتاه کار می‌کند. <span dir="ltr">Closed</span> عبور می‌دهد، <span dir="ltr">Open</span> تا <span dir="ltr">cooldown</span> مانع تماس می‌شود و <span dir="ltr">Half-open</span> یک <span dir="ltr">probe</span> می‌پذیرد. <span dir="ltr">`AbandonProbe`</span> در <span dir="ltr">shutdown</span> از گیرکردن <span dir="ltr">probe</span> جلوگیری می‌کند. <span dir="ltr">Breaker</span> حفاظت بار است، نه تضمین عدم <span dir="ltr">charge</span> تکراری؛ <span dir="ltr">operation identity</span> و <span dir="ltr">reconciliation</span> مرز <span dir="ltr">safety</span> هستند.

جایگزین <span dir="ltr">Polly</span> ممکن است رفتار <span dir="ltr">policy</span> را ساده کند، اما در این آزمایشگاه <span dir="ltr">state</span> صریح برای مطالعه و تست قابل مشاهده است.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 19–30 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست‌های <span dir="ltr">GatewayCircuitRegistry</span> را اجرا کن و با زمان مصنوعی <span dir="ltr">Closed/Open/Half-open</span> را ترسیم کن. تست <span dir="ltr">webhook</span> مربوط به <span dir="ltr">Unknown</span> را بخوان و بررسی کن <span dir="ltr">retry</span> با همان <span dir="ltr">attempt</span> و <span dir="ltr">operation</span> انجام می‌شود.

**معیار مشاهده/پذیرش تمرین:** فقط یک <span dir="ltr">half-open probe</span> در <span dir="ltr">registry</span> محلی مجاز باشد و <span dir="ltr">shutdown probe</span> را آزاد کند.

### تست‌های مرجع

- <span dir="ltr">[GatewayCircuitRegistryTests.cs](../../../../tests/CinemaTicket.UnitTests/Payments/GatewayCircuitRegistryTests.cs)</span>
- <span dir="ltr">[PaymentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentPostgresTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~GatewayCircuitRegistryTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PaymentPostgresTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">Circuit Breaker</span> باید نتیجه <span dir="ltr">Unknown</span> را به <span dir="ltr">Declined</span> تبدیل کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ صرفاً تماس جدید را محدود می‌کند و وضعیت نامعلوم همچنان باید <span dir="ltr">reconcile</span> شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">Breaker process-local</span> است و هماهنگی سراسری چند <span dir="ltr">replica</span> را تضمین نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
