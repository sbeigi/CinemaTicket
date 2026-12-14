# S23 | Payment Capture، تأیید Booking و Saga State Machine

> دوره CinemaTicket — جلسه 23 از ۳۲ | هفته 6 — Payments و Saga | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md) · [جلسه بعد](../Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Payment Capture، تأیید Booking و Saga State Machine» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S22](../../Payments/Payments.Infrastructure/LEARN-S22-reconciliation-circuit-breaker.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [FulfillmentProcess.cs](FulfillmentProcess.cs) — عبارت جست‌وجو: `public bool Observe`
2. [ResolveCapturedPayment.cs](../../Payments/Payments.Application/ResolveCapturedPayment.cs)
3. [PaymentBookingResolution.cs](../../Payments/Payments.Infrastructure/PaymentBookingResolution.cs)
4. [FulfillmentConsumer.cs](../Fulfillment.Infrastructure/FulfillmentConsumer.cs)
5. [FulfillmentStore.cs](../Fulfillment.Infrastructure/FulfillmentStore.cs)
6. [PHASE-05-SAGA-TICKETING.fa.md](../../../../docs/education/PHASE-05-SAGA-TICKETING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

Capture در Payments ثبت و منتشر می‌شود. `PaymentCapturedConsumer` به handler تأیید dispatch می‌کند؛ handler ابتدا recorded capture را اعتبارسنجی می‌کند، Booking را با payment identity تأیید می‌کند و disposition را در Payments همراه event `PaymentBookingResolvedV1` ذخیره می‌کند. Fulfillment هم رخداد capture و هم resolution را مشاهده می‌کند؛ خودش تأیید Booking را آغاز نمی‌کند.

State machine پرداخت را bind می‌کند و با BookingConfirmed یک TicketPending یا با BookingRejected یک RefundPending می‌سازد. resolution ممکن است قبل از capture به مصرف‌کننده برسد. اثر و OperationId در اولین resolution تثبیت می‌شوند و واقعیت متناقض رد می‌شود. ReservationExpired فقط در state مناسب اثر می‌گذارد و نباید process موفق را downgrade کند.

Inbox، process transition و job اتمیک هستند؛ downstream در transaction جدا انجام می‌شود.

## قطعه‌ای از سورس

گزیده واقعی از [FulfillmentProcess.cs](FulfillmentProcess.cs) در ZIP مبنا؛ شماره خطوط 31–42 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست concurrent first signals را بخوان: چند پیام قبل از ایجاد process ارسال می‌شوند. توضیح بده چرا فقط یک process/job و یک OperationId داریم. سپس ترتیب capture و resolution را برعکس رسم کن.

**معیار مشاهده/پذیرش تمرین:** با ترتیب متفاوت پیام‌ها process و job یکتا و effect ثابت بماند؛ واقعیت ناسازگار رد شود.

### تست‌های مرجع

- [FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)
- [PaymentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~FulfillmentPostgresTests|FullyQualifiedName~PaymentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** Saga orchestration با choreography چه تفاوتی دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

orchestration state و مرحله بعد را در process manager نگه می‌دارد؛ choreography تصمیم را در consumerهای رخداد پخش می‌کند. اینجا هر دو قرارداد رخدادی و coordinator پایدار دارند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

ReviewRequired برای خطای دائمی terminal خودکار است؛ عملیات انسانی review پیاده‌سازی نشده است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
