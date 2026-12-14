<div dir="rtl" lang="fa">

# ثبت اتمیک تغییر و پیام با <span dir="ltr">Outbox</span> · <span dir="ltr">S17</span>

> جلسهٔ ۱۷ از ۳۲ · هفتهٔ ۵، پیام‌رسانی قابل بازیابی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) · [جلسه بعد](LEARN-S18-rabbitmq-publisher-confirm.fa.md)

## مسئلهٔ این جلسه

اگر پایگاه داده رزرو را ثبت کند و درست پیش از ارسال پیام برنامه متوقف شود، ماژول بعدی از رزرو باخبر نمی‌شود. اگر ابتدا پیام بفرستیم، ممکن است گیرنده دربارهٔ رزروی خبر بگیرد که هنوز ثبت نشده است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[OutboxMessage.cs](OutboxMessage.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public static OutboxMessage Create`</span>
2. <span dir="ltr">[Registration.cs](../../../Modules/Scheduling/Scheduling.Infrastructure/Registration.cs)</span>
3. <span dir="ltr">[BookingStore.cs](../../../Modules/Booking/Booking.Infrastructure/BookingStore.cs)</span>
4. <span dir="ltr">[PaymentStore.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentStore.cs)</span>
5. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span>
6. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## سازوکار و دلیل انتخاب

الگوی <span dir="ltr">Outbox</span> این دو اثر را به دو مرحله تقسیم می‌کند. در مرحلهٔ اول، دادهٔ کسب‌وکار و متن پیام به همراه فراداده‌اش در یک تراکنش پایگاه داده ثبت می‌شوند. در مرحلهٔ دوم، منتشرکننده کار ثبت‌شده را پیدا می‌کند و با شناسهٔ ثابت به <span dir="ltr">RabbitMQ</span> می‌فرستد. بنابراین برای ادامهٔ کار پس از راه‌اندازی مجدد، سندی پایدار در پایگاه داده وجود دارد.

در <span dir="ltr">Scheduling</span>، ثبت سانس و پیام ساخت سانس را کنار هم پیدا کن. در <span dir="ltr">Booking</span> پیام‌های ایجاد و انقضای رزرو و در <span dir="ltr">Payments</span> پیام برداشت وجه نمونه‌های دیگری‌اند. شناسه، نوع و نسخهٔ پیام به گیرنده می‌گویند چه قراردادی را بخواند. شناسه‌های هم‌بستگی و علت نیز به دنبال کردن زنجیرهٔ پیام‌ها کمک می‌کنند.

به‌جای سر زدن دوره‌ای به جدول، می‌توان تغییرات ثبت‌شدهٔ پایگاه داده را از گزارش تراکنش‌ها استخراج کرد. روش این پروژه به خواننده اجازه می‌دهد گرفتن کار، مالکیت موقت و خطاهای انتشار را مستقیم در سورس دنبال کند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[OutboxMessage.cs](OutboxMessage.cs)</span> در نسخهٔ پایه است (خط‌های ۲۶–۳۷). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
public static OutboxMessage Create<T>(Guid messageId, string eventType, int contractVersion,
    DateTimeOffset occurredAtUtc, Guid correlationId, Guid? causationId, T payload) => new()
{
    MessageId = messageId,
    EventType = eventType,
    ContractVersion = contractVersion,
    OccurredAtUtc = occurredAtUtc,
    CorrelationId = correlationId,
    CausationId = causationId,
    Payload = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web)
};

```

</div>

## تمرین و روش سنجش

در تست <span dir="ltr">Outbox</span> رزرو، محل تزریق خطا پیش از ثبت نهایی تراکنش را پیدا کن. پیش‌بینی کن پس از شکست چه چیزی در جدول رزرو و جدول پیام باید دیده شود. در نمونهٔ موفق، شناسهٔ رزرو و هم‌بستگی پیام را روی دادهٔ آزمایشی تطبیق بده.

**نتیجهٔ مورد انتظار**

در شکست پیش از ثبت قطعی، هم رزرو و هم پیام باید از تراکنش برگردند. در نمونهٔ موفق، هر دو باید قابل مشاهده باشند.

### تست‌های مرتبط

- <span dir="ltr">[BookingOutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingOutboxPostgresTests.cs)</span>
- <span dir="ltr">[OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingOutboxPostgresTests|FullyQualifiedName~OutboxPostgresTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا پیام <span dir="ltr">Outbox</span> ممکن است دوبار برسد؟

<details>
<summary>پاسخ پیشنهادی</summary>

کارگزار ممکن است پیام را بپذیرد اما برنامه پیش از ثبت وضعیت منتشرشده از کار بیفتد. تلاش بعدی پیام را با همان شناسه می‌فرستد. مصرف‌کننده باید آن شناسه را برای جلوگیری از اثر محلی تکراری بشناسد.

</details>

## حدود این مثال

جدول <span dir="ltr">Outbox</span> صف انتشار و نگهداری محدود پیام است. برای بازسازی تمام تاریخچهٔ دامنه باید از منبعی استفاده شود که تاریخچه را با آن هدف نگه می‌دارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
