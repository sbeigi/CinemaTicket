<div dir="rtl" lang="fa">

# <span dir="ltr">S00</span> | نقشه کلی سیستم و مسیر خرید بلیت

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 00 از ۳۲ (جلسه صفر / پیش‌نیاز) | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه بعد](../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «نقشه کلی سیستم و مسیر خرید بلیت» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. ابتدا فقط ساختار <span dir="ltr">Solution</span> و <span dir="ltr">README</span> را نگاه کن.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[Program.cs](Program.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`builder.Services.AddCatalogPersistence`</span>
2. <span dir="ltr">[ARCHITECTURE.md](../../../docs/ARCHITECTURE.md)</span>
3. <span dir="ltr">[Screenings.cs](../../Modules/Scheduling/Scheduling.Application/Screenings.cs)</span>
4. <span dir="ltr">[BookingStore.cs](../../Modules/Booking/Booking.Infrastructure/BookingStore.cs)</span>
5. <span dir="ltr">[ResolveCapturedPayment.cs](../../Modules/Payments/Payments.Application/ResolveCapturedPayment.cs)</span>
6. <span dir="ltr">[FulfillmentCommands.cs](../../Modules/Fulfillment/Fulfillment.Application/FulfillmentCommands.cs)</span>
7. <span dir="ltr">[TicketIssuer.cs](../../Modules/Ticketing/Ticketing.Application/TicketIssuer.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">CinemaTicket</span> یک <span dir="ltr">Modular Monolith</span> با یک <span dir="ltr">Host</span> اجرایی و شش مالک مستقل داده است. <span dir="ltr">Catalog</span> اطلاعات سالن و فیلم را فراهم می‌کند؛ <span dir="ltr">Scheduling</span> با <span dir="ltr">Snapshot</span> صندلی‌ها سانس می‌سازد؛ <span dir="ltr">Booking</span> موجودی سانس و <span dir="ltr">Hold</span> را مدیریت می‌کند. <span dir="ltr">Payments</span> پرداخت را ثبت و با شبیه‌ساز <span dir="ltr">reconciliate</span> می‌کند. <span dir="ltr">Consumer</span> پرداختِ <span dir="ltr">Capture</span> شده از طریق <span dir="ltr">`ResolveCapturedPaymentHandler`</span> تأیید <span dir="ltr">Booking</span> را فراخوانی می‌کند و نتیجه را در <span dir="ltr">Payments</span> ثبت می‌کند. <span dir="ltr">Fulfillment</span> با مشاهده <span dir="ltr">`PaymentBookingResolvedV1`</span> عملیات صدور بلیت یا بازپرداخت را زمان‌بندی می‌کند.

در <span dir="ltr">`Program.cs`</span> ترتیب ثبت سرویس‌ها، <span dir="ltr">endpoint</span>ها و <span dir="ltr">pipeline</span> را ببین. <span dir="ltr">Host</span> نقطه ترکیب است، نه مالک قوانین همه ماژول‌ها. پیام‌های بین ماژولی از <span dir="ltr">RabbitMQ</span> عبور می‌کنند و هر تغییر محلی با تراکنش ماژول خود پایدار می‌شود؛ هیچ <span dir="ltr">Commit</span> سراسری برای خرید کامل وجود ندارد.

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

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[Program.cs](Program.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 26–37 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

مسیر یک خرید موفق و یک پرداخت دیرهنگام را روی کاغذ رسم کن. کنار هر پیکان نوع ارتباط (فراخوانی قرارداد یا پیام) و کنار هر تغییر محل <span dir="ltr">Commit</span> را بنویس. سپس <span dir="ltr">`FulfillmentBrokerTests`</span> را بخوان و مسیرهای نمودار را با <span dir="ltr">assertion</span>های آن تطبیق بده.

**معیار مشاهده/پذیرش تمرین:** نمودار باید مسیر <span dir="ltr">Capture → Resolve → Booking → Resolution → Fulfillment</span> و مرزهای <span dir="ltr">Commit</span> را تفکیک کند.

### تست‌های مرجع

- <span dir="ltr">[FulfillmentBrokerTests.cs](../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">Fulfillment</span> خودش <span dir="ltr">Booking</span> را تأیید نمی‌کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

تأیید توسط <span dir="ltr">handler</span> پرداخت انجام می‌شود؛ <span dir="ltr">Fulfillment</span> نتیجه <span dir="ltr">durable</span> تأیید را مصرف می‌کند و مالک صدور اثر بعدی است. این تفکیک، مسئولیت‌ها و مرز <span dir="ltr">Commit</span>ها را روشن می‌کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

شناسه <span dir="ltr">X-Actor-Id</span> احراز هویت واقعی نیست؛ هیچ ادعای آمادگی عملیاتی یا پرداخت واقعی نداریم.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
