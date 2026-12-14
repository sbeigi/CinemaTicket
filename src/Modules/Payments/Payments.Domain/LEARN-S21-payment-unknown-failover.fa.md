<div dir="rtl" lang="fa">

# ثبت قصد پرداخت، نتیجهٔ نامعلوم و تغییر درگاه · <span dir="ltr">S21</span>

> جلسهٔ ۲۱ از ۳۲ · هفتهٔ ۶، پرداخت و هماهنگی خرید · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md) · [جلسه بعد](../Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)

## مسئلهٔ این جلسه

مشتری منتظر نتیجهٔ پرداخت است و ارتباط با درگاه قطع می‌شود. شاید مبلغ برداشت شده باشد و شاید هنوز هیچ اتفاقی نیفتاده باشد. انتخاب رفتار بعدی به این بستگی دارد که نتیجه واقعاً چه اندازه معلوم است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S20-worker-retry-recovery.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[PaymentIntent.cs](PaymentIntent.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`case GatewayDecision.Unknown:`</span>
2. <span dir="ltr">[PaymentRequests.cs](../Payments.Application/PaymentRequests.cs)</span>
3. <span dir="ltr">[PaymentStore.cs](../Payments.Infrastructure/PaymentStore.cs)</span>
4. <span dir="ltr">[SimulatedGateways.cs](../Payments.Infrastructure/SimulatedGateways.cs)</span>
5. <span dir="ltr">[ReservationPaymentWindowReader.cs](../../Booking/Booking.Infrastructure/ReservationPaymentWindowReader.cs)</span>

## سازوکار و دلیل انتخاب

ابتدا <span dir="ltr">Payments</span> مهلت معتبر رزرو را از <span dir="ltr">Booking</span> می‌خواند و ثبت قصد پرداخت را به همان مهلت وابسته می‌کند. برای هر رزرو یک قصد پرداخت ثبت می‌شود. <span dir="ltr">`PaymentIntent`</span> از وضعیت در انتظار آغاز می‌کند و در <span dir="ltr">`Apply`</span> پاسخ درگاه را به تغییر حالت تبدیل می‌کند.

نتیجهٔ <span dir="ltr">Unknown</span> یعنی قطعیت نداریم. اگر بی‌درنگ به درگاه دوم برویم و اولی قبلاً وجه را برداشته باشد، مشتری ممکن است دوبار پرداخت کند. رد قطعی پایان عملیات است. جابه‌جایی درگاه فقط در صورت عدم دسترسی قطعی مجاز و با مهلت معتبر انجام می‌شود. پیش از تماس، هویت پایدار تلاش در هر درگاه ثبت می‌شود تا بازبینی نتیجه به همان عملیات برگردد.

شبیه‌ساز ثبت مستقلی از اثرهای پرداخت دارد. به کمک آن می‌توان قطع پاسخ پیش از برداشت را با قطع پاسخ پس از برداشت مقایسه کرد و دید چرا پاسخ دیررس و رد قطعی تصمیم یکسانی ندارند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[PaymentIntent.cs](PaymentIntent.cs)</span> در نسخهٔ پایه است (خط‌های ۴۴–۵۵). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

چهار نوع نتیجهٔ درگاه را در جدولی بنویس و کنار هر کدام مشخص کن آیا وضعیت نهایی است، چه کاری باید بعد از آن انجام شود و مهلت چه اثری دارد. در تست <span dir="ltr">Unknown</span> بررسی کن آیا شمارهٔ درگاه عوض شده است.

**نتیجهٔ مورد انتظار**

در نتیجهٔ نامعلوم درگاه باید ثابت بماند. در سناریوی عدم دسترسی قطعی، تغییر درگاه فقط با مهلت معتبر باید رخ دهد.

### تست‌های مرتبط

- <span dir="ltr">[PaymentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentPostgresTests.cs)</span>
- <span dir="ltr">[PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PaymentPostgresTests|FullyQualifiedName~PaymentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا تمام‌شدن مهلت پاسخ درگاه به معنای رد قطعی نیست؟

<details>
<summary>پاسخ پیشنهادی</summary>

انقضای مهلت فقط می‌گوید برنامه پاسخ را به‌موقع دریافت نکرده است. درگاه ممکن است پیش از قطع ارتباط وجه را برداشت کرده باشد. با همان شناسه باید نتیجه را پیگیری کرد.

</details>

## حدود این مثال

در این درس از شبیه‌ساز استفاده می‌شود. رفتار تسویه و قراردادهای درگاه واقعی خارج از پوشش این مدل است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
