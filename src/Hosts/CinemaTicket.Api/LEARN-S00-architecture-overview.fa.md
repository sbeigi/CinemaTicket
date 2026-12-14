# S00 | نقشه کلی سیستم و مسیر خرید بلیت

> دوره CinemaTicket — جلسه 00 از ۳۲ (جلسه صفر / پیش‌نیاز) | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه بعد](../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «نقشه کلی سیستم و مسیر خرید بلیت» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. ابتدا فقط ساختار Solution و README را نگاه کن.

## مسیر مطالعه سورس

1. **نقطه شروع:** [Program.cs](Program.cs) — عبارت جست‌وجو: `builder.Services.AddCatalogPersistence`
2. [ARCHITECTURE.md](../../../docs/ARCHITECTURE.md)
3. [Screenings.cs](../../Modules/Scheduling/Scheduling.Application/Screenings.cs)
4. [BookingStore.cs](../../Modules/Booking/Booking.Infrastructure/BookingStore.cs)
5. [ResolveCapturedPayment.cs](../../Modules/Payments/Payments.Application/ResolveCapturedPayment.cs)
6. [FulfillmentCommands.cs](../../Modules/Fulfillment/Fulfillment.Application/FulfillmentCommands.cs)
7. [TicketIssuer.cs](../../Modules/Ticketing/Ticketing.Application/TicketIssuer.cs)

## تحلیل پیاده‌سازی و Trade-off

CinemaTicket یک Modular Monolith با یک Host اجرایی و شش مالک مستقل داده است. Catalog اطلاعات سالن و فیلم را فراهم می‌کند؛ Scheduling با Snapshot صندلی‌ها سانس می‌سازد؛ Booking موجودی سانس و Hold را مدیریت می‌کند. Payments پرداخت را ثبت و با شبیه‌ساز reconciliate می‌کند. Consumer پرداختِ Capture شده از طریق `ResolveCapturedPaymentHandler` تأیید Booking را فراخوانی می‌کند و نتیجه را در Payments ثبت می‌کند. Fulfillment با مشاهده `PaymentBookingResolvedV1` عملیات صدور بلیت یا بازپرداخت را زمان‌بندی می‌کند.

در `Program.cs` ترتیب ثبت سرویس‌ها، endpointها و pipeline را ببین. Host نقطه ترکیب است، نه مالک قوانین همه ماژول‌ها. پیام‌های بین ماژولی از RabbitMQ عبور می‌کنند و هر تغییر محلی با تراکنش ماژول خود پایدار می‌شود؛ هیچ Commit سراسری برای خرید کامل وجود ندارد.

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

## قطعه‌ای از سورس

گزیده واقعی از [Program.cs](Program.cs) در ZIP مبنا؛ شماره خطوط 26–37 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

مسیر یک خرید موفق و یک پرداخت دیرهنگام را روی کاغذ رسم کن. کنار هر پیکان نوع ارتباط (فراخوانی قرارداد یا پیام) و کنار هر تغییر محل Commit را بنویس. سپس `FulfillmentBrokerTests` را بخوان و مسیرهای نمودار را با assertionهای آن تطبیق بده.

**معیار مشاهده/پذیرش تمرین:** نمودار باید مسیر Capture → Resolve → Booking → Resolution → Fulfillment و مرزهای Commit را تفکیک کند.

### تست‌های مرجع

- [FulfillmentBrokerTests.cs](../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~FulfillmentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا Fulfillment خودش Booking را تأیید نمی‌کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

تأیید توسط handler پرداخت انجام می‌شود؛ Fulfillment نتیجه durable تأیید را مصرف می‌کند و مالک صدور اثر بعدی است. این تفکیک، مسئولیت‌ها و مرز Commitها را روشن می‌کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

شناسه X-Actor-Id احراز هویت واقعی نیست؛ هیچ ادعای آمادگی عملیاتی یا پرداخت واقعی نداریم.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
