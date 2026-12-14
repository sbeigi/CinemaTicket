<div dir="rtl" lang="fa">

# <span dir="ltr">S23</span> | <span dir="ltr">Payment Capture</span>، تأیید <span dir="ltr">Booking</span> و <span dir="ltr">Saga State Machine</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 23 از ۳۲ | هفته 6 — <span dir="ltr">Payments</span> و <span dir="ltr">Saga</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) · [جلسه بعد](../Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Payment Capture</span>، تأیید <span dir="ltr">Booking</span> و <span dir="ltr">Saga State Machine</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S22](../../Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[FulfillmentProcess.cs](FulfillmentProcess.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public bool Observe`</span>
2. <span dir="ltr">[ResolveCapturedPayment.cs](../../Payments/Payments.Application/ResolveCapturedPayment.cs)</span>
3. <span dir="ltr">[PaymentBookingResolution.cs](../../Payments/Payments.Infrastructure/PaymentBookingResolution.cs)</span>
4. <span dir="ltr">[FulfillmentConsumer.cs](../Fulfillment.Infrastructure/FulfillmentConsumer.cs)</span>
5. <span dir="ltr">[FulfillmentStore.cs](../Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
6. <span dir="ltr">[PHASE-05-SAGA-TICKETING.fa.md](../../../../docs/education/PHASE-05-SAGA-TICKETING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Capture</span> در <span dir="ltr">Payments</span> ثبت و منتشر می‌شود. <span dir="ltr">`PaymentCapturedConsumer`</span> به <span dir="ltr">handler</span> تأیید <span dir="ltr">dispatch</span> می‌کند؛ <span dir="ltr">handler</span> ابتدا <span dir="ltr">recorded capture</span> را اعتبارسنجی می‌کند، <span dir="ltr">Booking</span> را با <span dir="ltr">payment identity</span> تأیید می‌کند و <span dir="ltr">disposition</span> را در <span dir="ltr">Payments</span> همراه <span dir="ltr">event</span> <span dir="ltr">`PaymentBookingResolvedV1`</span> ذخیره می‌کند. <span dir="ltr">Fulfillment</span> هم رخداد <span dir="ltr">capture</span> و هم <span dir="ltr">resolution</span> را مشاهده می‌کند؛ خودش تأیید <span dir="ltr">Booking</span> را آغاز نمی‌کند.

<span dir="ltr">State machine</span> پرداخت را <span dir="ltr">bind</span> می‌کند و با <span dir="ltr">BookingConfirmed</span> یک <span dir="ltr">TicketPending</span> یا با <span dir="ltr">BookingRejected</span> یک <span dir="ltr">RefundPending</span> می‌سازد. <span dir="ltr">resolution</span> ممکن است قبل از <span dir="ltr">capture</span> به مصرف‌کننده برسد. اثر و <span dir="ltr">OperationId</span> در اولین <span dir="ltr">resolution</span> تثبیت می‌شوند و واقعیت متناقض رد می‌شود. <span dir="ltr">ReservationExpired</span> فقط در <span dir="ltr">state</span> مناسب اثر می‌گذارد و نباید <span dir="ltr">process</span> موفق را <span dir="ltr">downgrade</span> کند.

<span dir="ltr">Inbox</span>، <span dir="ltr">process transition</span> و <span dir="ltr">job</span> اتمیک هستند؛ <span dir="ltr">downstream</span> در <span dir="ltr">transaction</span> جدا انجام می‌شود.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[FulfillmentProcess.cs](FulfillmentProcess.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 31–42 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست <span dir="ltr">concurrent first signals</span> را بخوان: چند پیام قبل از ایجاد <span dir="ltr">process</span> ارسال می‌شوند. توضیح بده چرا فقط یک <span dir="ltr">process/job</span> و یک <span dir="ltr">OperationId</span> داریم. سپس ترتیب <span dir="ltr">capture</span> و <span dir="ltr">resolution</span> را برعکس رسم کن.

**معیار مشاهده/پذیرش تمرین:** با ترتیب متفاوت پیام‌ها <span dir="ltr">process</span> و <span dir="ltr">job</span> یکتا و <span dir="ltr">effect</span> ثابت بماند؛ واقعیت ناسازگار رد شود.

### تست‌های مرجع

- <span dir="ltr">[FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)</span>
- <span dir="ltr">[PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~FulfillmentPostgresTests|FullyQualifiedName~PaymentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** <span dir="ltr">Saga orchestration</span> با <span dir="ltr">choreography</span> چه تفاوتی دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">orchestration state</span> و مرحله بعد را در <span dir="ltr">process manager</span> نگه می‌دارد؛ <span dir="ltr">choreography</span> تصمیم را در <span dir="ltr">consumer</span>های رخداد پخش می‌کند. اینجا هر دو قرارداد رخدادی و <span dir="ltr">coordinator</span> پایدار دارند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">ReviewRequired</span> برای خطای دائمی <span dir="ltr">terminal</span> خودکار است؛ عملیات انسانی <span dir="ltr">review</span> پیاده‌سازی نشده است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
