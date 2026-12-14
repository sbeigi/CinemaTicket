# S17 | Transactional Outbox و Dual-write Problem

> دوره CinemaTicket — جلسه 17 از ۳۲ | هفته 5 — Reliable Messaging | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md) · [جلسه بعد](LEARN-S18-rabbitmq-publisher-confirm.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Transactional Outbox و Dual-write Problem» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S16](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [OutboxMessage.cs](OutboxMessage.cs) — عبارت جست‌وجو: `public static OutboxMessage Create`
2. [Registration.cs](../../../Modules/Scheduling/Scheduling.Infrastructure/Registration.cs)
3. [BookingStore.cs](../../../Modules/Booking/Booking.Infrastructure/BookingStore.cs)
4. [PaymentStore.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentStore.cs)
5. [PostgresOutbox.cs](PostgresOutbox.cs)
6. [PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

اگر business write در PostgreSQL و ارسال پیام به RabbitMQ دو عمل مستقل باشند، crash میان آن‌ها می‌تواند پیام از دست‌رفته یا پیام بدون داده معتبر ایجاد کند. Outbox، envelope و payload را در همان transaction تغییر کسب‌وکار می‌نویسد. Publisher بعدها آن را claim می‌کند و پیام را با identity پایدار می‌فرستد.

در Scheduling ثبت Screening و event ساخت سانس، در Booking ثبت ReservationCreated/Expired و در Payments ثبت PaymentCaptured نمونه‌های واقعی این الگو هستند. MessageId، logical event type، version، correlation/causation و timestamp برای دنبال‌کردن جریان و قرارداد مهم‌اند.

CDC جایگزین دیگر برای استخراج تغییرات از log دیتابیس است؛ این پروژه polling صریح را برای مشاهده claim/lease و failure انتخاب کرده است.

## قطعه‌ای از سورس

گزیده واقعی از [OutboxMessage.cs](OutboxMessage.cs) در ZIP مبنا؛ شماره خطوط 26–37 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

در تست BookingOutbox، پیش از Commit failure تزریق‌شده را مطالعه کن؛ پیش‌بینی کن کدام رکوردها باید rollback شوند. سپس query read-only روی outbox_messages اجرا و payload و correlation را با reservation تطبیق بده.

**معیار مشاهده/پذیرش تمرین:** در failure قبل از commit هم business write و هم Outbox rollback شوند.

### تست‌های مرجع

- [BookingOutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingOutboxPostgresTests.cs)
- [OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingOutboxPostgresTests|FullyQualifiedName~OutboxPostgresTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا Outbox ارسال exactly-once می‌دهد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ commit محلی ثبت پیام را تضمین می‌کند ولی شکست بین publish و mark ممکن است باعث ارسال دوباره شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

Outbox history جای event store کامل نیست و published retention می‌تواند replay از همان جدول را محدود کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
