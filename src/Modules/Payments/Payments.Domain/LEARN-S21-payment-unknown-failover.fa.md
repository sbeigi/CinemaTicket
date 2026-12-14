# S21 | Payment Intent، Unknown Outcome و Failover

> دوره CinemaTicket — جلسه 21 از ۳۲ | هفته 6 — Payments و Saga | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md) · [جلسه بعد](../Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Payment Intent، Unknown Outcome و Failover» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S20](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [PaymentIntent.cs](PaymentIntent.cs) — عبارت جست‌وجو: `case GatewayDecision.Unknown:`
2. [PaymentRequests.cs](../Payments.Application/PaymentRequests.cs)
3. [PaymentStore.cs](../Payments.Infrastructure/PaymentStore.cs)
4. [SimulatedGateways.cs](../Payments.Infrastructure/SimulatedGateways.cs)
5. [ReservationPaymentWindowReader.cs](../../Booking/Booking.Infrastructure/ReservationPaymentWindowReader.cs)

## تحلیل پیاده‌سازی و Trade-off

Payment admission ابتدا پنجره معتبر رزرو را از Booking می‌خواند و با شرط deadline دیتابیس intent را ایجاد می‌کند؛ یک reservation یک intent دارد. Intent با Pending شروع می‌شود و نتیجه gateway را با `Apply` به state تبدیل می‌کند.

Unknown یعنی نتیجه قطعی معلوم نیست، نه Declined. اگر gateway charge را انجام داده ولی پاسخ گم شود، failover فوری ممکن است charge دوم بسازد. فقط PermanentlyUnavailable قطعی و زمان معتبر اجازه حرکت به gateway بعدی می‌دهد؛ Declined terminal است. ProviderOperationId برای هر attempt/gateway پیش از تماس durable می‌شود.

شبیه‌ساز ledger مستقل دارد تا timeout قبل و بعد effect را بتوان آزمایش کرد. این مدل جای قرارداد واقعی PSP نیست.

## قطعه‌ای از سورس

گزیده واقعی از [PaymentIntent.cs](PaymentIntent.cs) در ZIP مبنا؛ شماره خطوط 44–55 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
case GatewayDecision.Unknown:
    Status = PaymentStatus.Unknown;
    break;
case GatewayDecision.Captured:
    Status = PaymentStatus.Captured;
    break;
case GatewayDecision.Declined:
    Status = PaymentStatus.Declined;
    break;
case GatewayDecision.PermanentlyUnavailable when GatewayIndex + 1 < gatewayCount && now < ExpiresAtUtc:
    GatewayIndex++;
    Status = PaymentStatus.Pending;
```

## آزمایش و تمرین عملی

جدول transition برای چهار GatewayDecision و deadline معتبر/منقضی بنویس. تست Unknown را دنبال کن و بررسی کن gateway index ثابت می‌ماند. در آزمایش PermanentlyUnavailable، تغییر index و تعداد operationها را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** Unknown به gateway بعدی نرود؛ failover تنها در نتیجه قطعی مجاز و deadline معتبر رخ دهد.

### تست‌های مرجع

- [PaymentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentPostgresTests.cs)
- [PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PaymentPostgresTests|FullyQualifiedName~PaymentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا timeout را Declined فرض نمی‌کنیم؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

چون احتمال effect موفق خارج از سیستم وجود دارد؛ باید همان identity را reconcile کنیم تا از charge دوم جلوگیری شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هیچ PSP واقعی، settlement یا منطق قیمت‌گذاری تجاری در این آزمایشگاه وجود ندارد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
