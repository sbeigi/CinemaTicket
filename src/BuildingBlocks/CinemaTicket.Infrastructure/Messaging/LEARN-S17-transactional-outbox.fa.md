<div dir="rtl" lang="fa">

# <span dir="ltr">S17</span> | <span dir="ltr">Transactional Outbox</span> و <span dir="ltr">Dual-write Problem</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 17 از ۳۲ | هفته 5 — <span dir="ltr">Reliable Messaging</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) · [جلسه بعد](LEARN-S18-rabbitmq-publisher-confirm.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Transactional Outbox</span> و <span dir="ltr">Dual-write Problem</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S16](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[OutboxMessage.cs](OutboxMessage.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public static OutboxMessage Create`</span>
2. <span dir="ltr">[Registration.cs](../../../Modules/Scheduling/Scheduling.Infrastructure/Registration.cs)</span>
3. <span dir="ltr">[BookingStore.cs](../../../Modules/Booking/Booking.Infrastructure/BookingStore.cs)</span>
4. <span dir="ltr">[PaymentStore.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentStore.cs)</span>
5. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span>
6. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

اگر <span dir="ltr">business write</span> در <span dir="ltr">PostgreSQL</span> و ارسال پیام به <span dir="ltr">RabbitMQ</span> دو عمل مستقل باشند، <span dir="ltr">crash</span> میان آن‌ها می‌تواند پیام از دست‌رفته یا پیام بدون داده معتبر ایجاد کند. <span dir="ltr">Outbox</span>، <span dir="ltr">envelope</span> و <span dir="ltr">payload</span> را در همان <span dir="ltr">transaction</span> تغییر کسب‌وکار می‌نویسد. <span dir="ltr">Publisher</span> بعدها آن را <span dir="ltr">claim</span> می‌کند و پیام را با <span dir="ltr">identity</span> پایدار می‌فرستد.

در <span dir="ltr">Scheduling</span> ثبت <span dir="ltr">Screening</span> و <span dir="ltr">event</span> ساخت سانس، در <span dir="ltr">Booking</span> ثبت <span dir="ltr">ReservationCreated/Expired</span> و در <span dir="ltr">Payments</span> ثبت <span dir="ltr">PaymentCaptured</span> نمونه‌های واقعی این الگو هستند. <span dir="ltr">MessageId</span>، <span dir="ltr">logical event type</span>، <span dir="ltr">version</span>، <span dir="ltr">correlation/causation</span> و <span dir="ltr">timestamp</span> برای دنبال‌کردن جریان و قرارداد مهم‌اند.

<span dir="ltr">CDC</span> جایگزین دیگر برای استخراج تغییرات از <span dir="ltr">log</span> دیتابیس است؛ این پروژه <span dir="ltr">polling</span> صریح را برای مشاهده <span dir="ltr">claim/lease</span> و <span dir="ltr">failure</span> انتخاب کرده است.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[OutboxMessage.cs](OutboxMessage.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 26–37 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

در تست <span dir="ltr">BookingOutbox</span>، پیش از <span dir="ltr">Commit failure</span> تزریق‌شده را مطالعه کن؛ پیش‌بینی کن کدام رکوردها باید <span dir="ltr">rollback</span> شوند. سپس <span dir="ltr">query read-only</span> روی <span dir="ltr">outbox_messages</span> اجرا و <span dir="ltr">payload</span> و <span dir="ltr">correlation</span> را با <span dir="ltr">reservation</span> تطبیق بده.

**معیار مشاهده/پذیرش تمرین:** در <span dir="ltr">failure</span> قبل از <span dir="ltr">commit</span> هم <span dir="ltr">business write</span> و هم <span dir="ltr">Outbox rollback</span> شوند.

### تست‌های مرجع

- <span dir="ltr">[BookingOutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingOutboxPostgresTests.cs)</span>
- <span dir="ltr">[OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingOutboxPostgresTests|FullyQualifiedName~OutboxPostgresTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">Outbox</span> ارسال <span dir="ltr">exactly-once</span> می‌دهد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ <span dir="ltr">commit</span> محلی ثبت پیام را تضمین می‌کند ولی شکست بین <span dir="ltr">publish</span> و <span dir="ltr">mark</span> ممکن است باعث ارسال دوباره شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">Outbox history</span> جای <span dir="ltr">event store</span> کامل نیست و <span dir="ltr">published retention</span> می‌تواند <span dir="ltr">replay</span> از همان جدول را محدود کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
