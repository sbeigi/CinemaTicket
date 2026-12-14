# S22 | Reconciliation، Gateway Simulator و Circuit Breaker

> دوره CinemaTicket — جلسه 22 از ۳۲ | هفته 6 — Payments و Saga | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md) · [جلسه بعد](../../Fulfillment/Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Reconciliation، Gateway Simulator و Circuit Breaker» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S21](../Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs) — عبارت جست‌وجو: `public bool TryEnter`
2. [PaymentStore.cs](PaymentStore.cs)
3. [SimulatedGateways.cs](SimulatedGateways.cs)
4. [GatewayWebhook.cs](GatewayWebhook.cs)
5. [PaymentIntent.cs](../Payments.Domain/PaymentIntent.cs)
6. [PHASE-04-PAYMENTS.fa.md](../../../../docs/education/PHASE-04-PAYMENTS.fa.md)

## تحلیل پیاده‌سازی و Trade-off

`PaymentStore` کار due را با lease/fence claim و attempt پایدار را پیش از external call ذخیره می‌کند. Reconciliation Worker با timeout محدود همان operation را به شبیه‌ساز می‌فرستد. پاسخ Unknown job را با backoff به آینده منتقل می‌کند؛ Capture با Outbox در commit محلی ثبت می‌شود. Webhook نیز باید identity معتبر و مسیر durable داشته باشد.

Circuit registry در process با lock کوتاه کار می‌کند. Closed عبور می‌دهد، Open تا cooldown مانع تماس می‌شود و Half-open یک probe می‌پذیرد. `AbandonProbe` در shutdown از گیرکردن probe جلوگیری می‌کند. Breaker حفاظت بار است، نه تضمین عدم charge تکراری؛ operation identity و reconciliation مرز safety هستند.

جایگزین Polly ممکن است رفتار policy را ساده کند، اما در این آزمایشگاه state صریح برای مطالعه و تست قابل مشاهده است.

## قطعه‌ای از سورس

گزیده واقعی از [PaymentReconciliationWorker.cs](PaymentReconciliationWorker.cs) در ZIP مبنا؛ شماره خطوط 19–30 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست‌های GatewayCircuitRegistry را اجرا کن و با زمان مصنوعی Closed/Open/Half-open را ترسیم کن. تست webhook مربوط به Unknown را بخوان و بررسی کن retry با همان attempt و operation انجام می‌شود.

**معیار مشاهده/پذیرش تمرین:** فقط یک half-open probe در registry محلی مجاز باشد و shutdown probe را آزاد کند.

### تست‌های مرجع

- [GatewayCircuitRegistryTests.cs](../../../../tests/CinemaTicket.UnitTests/Payments/GatewayCircuitRegistryTests.cs)
- [PaymentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentPostgresTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~GatewayCircuitRegistryTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PaymentPostgresTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا Circuit Breaker باید نتیجه Unknown را به Declined تبدیل کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ صرفاً تماس جدید را محدود می‌کند و وضعیت نامعلوم همچنان باید reconcile شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

Breaker process-local است و هماهنگی سراسری چند replica را تضمین نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
