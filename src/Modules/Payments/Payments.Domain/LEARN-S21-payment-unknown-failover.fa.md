<div dir="rtl" lang="fa">

# <span dir="ltr">S21</span> | <span dir="ltr">Payment Intent</span>، <span dir="ltr">Unknown Outcome</span> و <span dir="ltr">Failover</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 21 از ۳۲ | هفته 6 — <span dir="ltr">Payments</span> و <span dir="ltr">Saga</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md) · [جلسه بعد](../Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Payment Intent</span>، <span dir="ltr">Unknown Outcome</span> و <span dir="ltr">Failover</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S20](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[PaymentIntent.cs](PaymentIntent.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`case GatewayDecision.Unknown:`</span>
2. <span dir="ltr">[PaymentRequests.cs](../Payments.Application/PaymentRequests.cs)</span>
3. <span dir="ltr">[PaymentStore.cs](../Payments.Infrastructure/PaymentStore.cs)</span>
4. <span dir="ltr">[SimulatedGateways.cs](../Payments.Infrastructure/SimulatedGateways.cs)</span>
5. <span dir="ltr">[ReservationPaymentWindowReader.cs](../../Booking/Booking.Infrastructure/ReservationPaymentWindowReader.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Payment admission</span> ابتدا پنجره معتبر رزرو را از <span dir="ltr">Booking</span> می‌خواند و با شرط <span dir="ltr">deadline</span> دیتابیس <span dir="ltr">intent</span> را ایجاد می‌کند؛ یک <span dir="ltr">reservation</span> یک <span dir="ltr">intent</span> دارد. <span dir="ltr">Intent</span> با <span dir="ltr">Pending</span> شروع می‌شود و نتیجه <span dir="ltr">gateway</span> را با <span dir="ltr">`Apply`</span> به <span dir="ltr">state</span> تبدیل می‌کند.

<span dir="ltr">Unknown</span> یعنی نتیجه قطعی معلوم نیست، نه <span dir="ltr">Declined</span>. اگر <span dir="ltr">gateway charge</span> را انجام داده ولی پاسخ گم شود، <span dir="ltr">failover</span> فوری ممکن است <span dir="ltr">charge</span> دوم بسازد. فقط <span dir="ltr">PermanentlyUnavailable</span> قطعی و زمان معتبر اجازه حرکت به <span dir="ltr">gateway</span> بعدی می‌دهد؛ <span dir="ltr">Declined terminal</span> است. <span dir="ltr">ProviderOperationId</span> برای هر <span dir="ltr">attempt/gateway</span> پیش از تماس <span dir="ltr">durable</span> می‌شود.

شبیه‌ساز <span dir="ltr">ledger</span> مستقل دارد تا <span dir="ltr">timeout</span> قبل و بعد <span dir="ltr">effect</span> را بتوان آزمایش کرد. این مدل جای قرارداد واقعی <span dir="ltr">PSP</span> نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[PaymentIntent.cs](PaymentIntent.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 44–55 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

جدول <span dir="ltr">transition</span> برای چهار <span dir="ltr">GatewayDecision</span> و <span dir="ltr">deadline</span> معتبر/منقضی بنویس. تست <span dir="ltr">Unknown</span> را دنبال کن و بررسی کن <span dir="ltr">gateway index</span> ثابت می‌ماند. در آزمایش <span dir="ltr">PermanentlyUnavailable</span>، تغییر <span dir="ltr">index</span> و تعداد <span dir="ltr">operation</span>ها را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">Unknown</span> به <span dir="ltr">gateway</span> بعدی نرود؛ <span dir="ltr">failover</span> تنها در نتیجه قطعی مجاز و <span dir="ltr">deadline</span> معتبر رخ دهد.

### تست‌های مرجع

- <span dir="ltr">[PaymentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentPostgresTests.cs)</span>
- <span dir="ltr">[PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PaymentPostgresTests|FullyQualifiedName~PaymentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">timeout</span> را <span dir="ltr">Declined</span> فرض نمی‌کنیم؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

چون احتمال <span dir="ltr">effect</span> موفق خارج از سیستم وجود دارد؛ باید همان <span dir="ltr">identity</span> را <span dir="ltr">reconcile</span> کنیم تا از <span dir="ltr">charge</span> دوم جلوگیری شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هیچ <span dir="ltr">PSP</span> واقعی، <span dir="ltr">settlement</span> یا منطق قیمت‌گذاری تجاری در این آزمایشگاه وجود ندارد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
