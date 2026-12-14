<div dir="rtl" lang="fa">

# نقشهٔ معماری و مسیر خرید بلیت · <span dir="ltr">S00</span>

> جلسهٔ آغازین دورهٔ <span dir="ltr">CinemaTicket</span> · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه بعد](../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)

## مسئلهٔ این جلسه

وقتی مشتری صندلی‌اش را انتخاب می‌کند، هنوز خرید کامل نشده است. صندلی باید برای مدتی به او اختصاص پیدا کند، نتیجهٔ پرداخت روشن شود و در پایان بلیت صادر شود. در این جلسه مسیر یک خرید را از تعریف سانس تا صدور بلیت یا بازپرداخت دنبال کن تا بدانی هر تصمیم در کدام ماژول گرفته و ثبت می‌شود.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[Program.cs](Program.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`builder.Services.AddCatalogPersistence`</span>
2. <span dir="ltr">[ARCHITECTURE.md](../../../docs/ARCHITECTURE.md)</span>
3. <span dir="ltr">[Screenings.cs](../../Modules/Scheduling/Scheduling.Application/Screenings.cs)</span>
4. <span dir="ltr">[BookingStore.cs](../../Modules/Booking/Booking.Infrastructure/BookingStore.cs)</span>
5. <span dir="ltr">[ResolveCapturedPayment.cs](../../Modules/Payments/Payments.Application/ResolveCapturedPayment.cs)</span>
6. <span dir="ltr">[FulfillmentCommands.cs](../../Modules/Fulfillment/Fulfillment.Application/FulfillmentCommands.cs)</span>
7. <span dir="ltr">[TicketIssuer.cs](../../Modules/Ticketing/Ticketing.Application/TicketIssuer.cs)</span>

## سازوکار و دلیل انتخاب

از تعریف سانس شروع کن. <span dir="ltr">Catalog</span> مشخصات سالن و فیلم را نگه می‌دارد. <span dir="ltr">Scheduling</span> هنگام ساخت سانس، نسخه‌ای از چیدمان سالن را برای همان سانس ثبت می‌کند. <span dir="ltr">Booking</span> از روی آن چیدمان، موجودی صندلی‌های قابل رزرو را می‌سازد و مهلت نگه‌داشتن صندلی را مدیریت می‌کند. بنابراین ممکن است چیدمان فعلی سالن تغییر کند و سانس قبلی همچنان با چیدمان زمان ایجادش به کار ادامه دهد.

پس از ثبت برداشت وجه، <span dir="ltr">`ResolveCapturedPaymentHandler`</span> برای تأیید رزرو، قرارداد <span dir="ltr">Booking</span> را فراخوانی می‌کند. این ماژول بر اساس وضعیت و مهلت رزرو تصمیم می‌گیرد. نتیجه در <span dir="ltr">Payments</span> ثبت می‌شود و پیام <span dir="ltr">`PaymentBookingResolvedV1`</span> به <span dir="ltr">Fulfillment</span> می‌رسد. <span dir="ltr">Fulfillment</span> بر پایهٔ همین نتیجه برای صدور بلیت یا بازپرداخت کار زمان‌بندی می‌کند. همین نقطه توضیح می‌دهد چرا برداشت موفق وجه به‌تنهایی به معنای صدور بلیت نیست.

در <span dir="ltr">`Program.cs`</span> ببین میزبان چگونه ماژول‌ها، مسیرهای <span dir="ltr">HTTP</span> و پیام‌رسان را به هم متصل می‌کند. این معماری یکپارچهٔ ماژولار، یک واحد استقرار دارد و هر ماژول داده‌های خودش را در تراکنشی محلی ثبت می‌کند. برای فهم بازیابی پس از خطا، کنار هر مرحله بنویس کدام داده پایدار شده و مرحلهٔ بعدی از کجا باخبر می‌شود.

<div dir="ltr" align="left">

```mermaid
flowchart TD
  C[Catalog] -->|Layout contract| S[Scheduling]
  S -->|ScreeningCreated| B[Booking]
  B -->|Hold payment window| P[Payments]
  P -->|PaymentCaptured| R[Payment resolution handler]
  R -->|Confirm contract| B
  R -->|PaymentBookingResolved| F[Fulfillment]
  F -->|Confirmed| T[Ticketing]
  F -->|Rejected or late| U[Payments refund]
```

</div>

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[Program.cs](Program.cs)</span> در نسخهٔ پایه است (خط‌های ۲۶–۳۷). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
builder.Services.AddCatalogPersistence(builder.Configuration);
builder.Services.AddScheduling(builder.Configuration);
builder.Services.AddBookingApplication();
builder.Services.AddBookingPersistence(builder.Configuration);
builder.Services.AddPaymentsApplication();
builder.Services.AddPaymentsPersistence(builder.Configuration);
builder.Services.AddPaymentGatewaySimulation(builder.Configuration);
builder.Services.AddTicketing(builder.Configuration);
builder.Services.AddFulfillmentApplication();
builder.Services.AddFulfillmentPersistence(builder.Configuration);
builder.Services.AddCinemaTicketMessaging(builder.Configuration);
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
```

</div>

## تمرین و روش سنجش

یک خرید موفق و یک پرداخت دیرهنگام را روی کاغذ رسم کن. روی هر پیکان مشخص کن ارتباط از طریق فراخوانی قرارداد است یا پیام. سپس در <span dir="ltr">`FulfillmentBrokerTests`</span> بررسی کن کدام گزارهٔ تست از صدور بلیت و کدام از بازپرداخت خبر می‌دهد.

**نتیجهٔ مورد انتظار**

نمودار باید برداشت وجه، بررسی امکان تأیید رزرو و واکنش <span dir="ltr">Fulfillment</span> را از هم جدا کند. محل ثبت قطعی داده و پیام خروجی هر ماژول را هم مشخص کن.

### تست‌های مرتبط

- <span dir="ltr">[FulfillmentBrokerTests.cs](../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا <span dir="ltr">Fulfillment</span> قبل از نتیجهٔ تأیید رزرو تصمیم به صدور بلیت نمی‌گیرد؟

<details>
<summary>پاسخ پیشنهادی</summary>

نتیجهٔ برداشت وجه فقط وضعیت پرداخت را روشن می‌کند. <span dir="ltr">Booking</span> باید معتبر بودن رزرو و تعلق آن به همان پرداخت را بررسی کند. <span dir="ltr">Fulfillment</span> بر پایهٔ نتیجهٔ ثبت‌شدهٔ این بررسی به یکی از دو مسیر صدور بلیت یا بازپرداخت می‌رود.

</details>

## حدود این مثال

در این آزمایشگاه، <span dir="ltr">`X-Actor-Id`</span> شناسهٔ آزمایشی درخواست‌کننده است. پرداخت و بازپرداخت با شبیه‌ساز انجام می‌شوند و طرح برای مطالعهٔ رفتار سیستم در اختیار توست.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
