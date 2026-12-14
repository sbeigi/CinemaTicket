<div dir="rtl" lang="fa">

# هماهنگی صدور بلیت و بازپرداخت با <span dir="ltr">Saga</span> · <span dir="ltr">S23</span>

> جلسهٔ ۲۳ از ۳۲ · هفتهٔ ۶، پرداخت و هماهنگی خرید · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) · [جلسه بعد](../Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)

## مسئلهٔ این جلسه

پیام برداشت وجه و پیام نتیجهٔ تأیید رزرو الزاماً به همان ترتیبی که انتظار داریم به <span dir="ltr">Fulfillment</span> نمی‌رسند. با وجود این، سامانه باید یک تصمیم پایدار بگیرد و فقط کار متناسب با آن تصمیم را زمان‌بندی کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[FulfillmentProcess.cs](FulfillmentProcess.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public bool Observe`</span>
2. <span dir="ltr">[ResolveCapturedPayment.cs](../../Payments/Payments.Application/ResolveCapturedPayment.cs)</span>
3. <span dir="ltr">[PaymentBookingResolution.cs](../../Payments/Payments.Infrastructure/PaymentBookingResolution.cs)</span>
4. <span dir="ltr">[FulfillmentConsumer.cs](../Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
5. <span dir="ltr">[FulfillmentStore.cs](../Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
6. <span dir="ltr">[PHASE-05-SAGA-TICKETING.fa.md](../../../../docs/education/PHASE-05-SAGA-TICKETING.fa.md)</span>

## سازوکار و دلیل انتخاب

پس از برداشت وجه، رسیدگی‌کنندهٔ مربوط از <span dir="ltr">Booking</span> نتیجهٔ تأیید را می‌گیرد و در <span dir="ltr">Payments</span> همراه <span dir="ltr">`PaymentBookingResolvedV1`</span> ثبت می‌کند. <span dir="ltr">Fulfillment</span> هر دو پیام برداشت و نتیجه را دریافت می‌کند. مسئولیتش واکنش به نتیجهٔ ثبت‌شده است. مسیر تأیید <span dir="ltr">Booking</span> قبل از این مرحله و از طریق قرارداد خودش انجام می‌شود.

ماشین حالت خرید، هویت پرداخت را به فرایند پیوند می‌دهد. تأیید به انتظار صدور بلیت و رد رزرو به انتظار بازپرداخت می‌انجامد. اولین نتیجهٔ معتبر، عمل و <span dir="ltr">`OperationId`</span> را تثبیت می‌کند. پیام ناسازگار نباید آن تصمیم را عوض کند و پیام انقضای دیررس هم نباید فرایند موفق را به عقب برگرداند.

در یک تراکنش محلی، رسید پیام، تغییر فرایند و کار بعدی ثبت می‌شوند. اجرای آن کار در ماژول مقصد تراکنش جدا دارد. هنگام تحلیل <span dir="ltr">Saga</span>، لحظهٔ ثبت تصمیم را از لحظهٔ انجام عمل در ماژول مقصد جدا کن.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[FulfillmentProcess.cs](FulfillmentProcess.cs)</span> در نسخهٔ پایه است (خط‌های ۳۱–۴۲). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
public bool Observe(FulfillmentSignalKind kind, Guid? paymentId, Guid operationId)
{
    switch (kind)
    {
        case FulfillmentSignalKind.ReservationHeld:
            return true;
        case FulfillmentSignalKind.ReservationExpired:
            if (State == FulfillmentState.AwaitingPayment)
                State = FulfillmentState.Expired;
            return true;
        case FulfillmentSignalKind.PaymentCaptured:
            if (!BindPayment(paymentId))
```

</div>

## تمرین و روش سنجش

تست دریافت هم‌زمان نخستین پیام‌ها را بخوان. سپس دو ترتیب رسم کن، یکی با رسیدن پیام برداشت وجه در ابتدا و دیگری با رسیدن پیام نتیجه در ابتدا. تعداد فرایندها، کارها و شناسه‌های عملیات را مقایسه کن.

**نتیجهٔ مورد انتظار**

در هر دو ترتیب باید یک فرایند و کار سازگار با نتیجه ساخته شود. پیام ناسازگار نباید عمل یا شناسهٔ تثبیت‌شده را تغییر دهد.

### تست‌های مرتبط

- <span dir="ltr">[FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)</span>
- <span dir="ltr">[PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~FulfillmentPostgresTests|FullyQualifiedName~PaymentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

هماهنگی متمرکز و واکنش زنجیره‌ای به پیام‌ها در <span dir="ltr">Saga</span> چه فرقی دارند؟

<details>
<summary>پاسخ پیشنهادی</summary>

در هماهنگی متمرکز، یک فرایند حالت و گام بعدی را نگه می‌دارد. در واکنش زنجیره‌ای، هر ماژول به رخدادهای مربوط به خودش پاسخ می‌دهد. در این پروژه <span dir="ltr">Fulfillment</span> تصمیم جبرانی و کار بعدی خودش را ثبت می‌کند و نتیجهٔ <span dir="ltr">Booking</span> را از مسیر پیام دریافت می‌کند.

</details>

## حدود این مثال

<span dir="ltr">`ReviewRequired`</span> وضعیت پایدار خطای دائمی است. روند عملیاتی بررسی انسانی در این نسخه پیاده‌سازی نشده است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
