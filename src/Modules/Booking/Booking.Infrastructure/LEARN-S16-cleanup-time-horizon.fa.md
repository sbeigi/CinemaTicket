<div dir="rtl" lang="fa">

# <span dir="ltr">S16</span> | زمان معتبر، <span dir="ltr">Cleanup</span> و <span dir="ltr">Replay Horizon</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 16 از ۳۲ | هفته 4 — <span dir="ltr">Idempotency</span> و <span dir="ltr">Coordination</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «زمان معتبر، <span dir="ltr">Cleanup</span> و <span dir="ltr">Replay Horizon</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S15](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public Task<int> DeleteExpiredAsync`</span>
2. <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>
3. <span dir="ltr">[OutboxRetentionWorker.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxRetentionWorker.cs)</span>
4. <span dir="ltr">[PostgresOutbox.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs)</span>
5. <span dir="ltr">[KNOWN-LIMITATIONS.md](../../../../docs/KNOWN-LIMITATIONS.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Expiry</span> رزرو، <span dir="ltr">lease</span> و <span dir="ltr">retention</span> سه مفهوم متفاوت‌اند. <span dir="ltr">Expiry</span> تعیین مهلت <span dir="ltr">Hold</span> است؛ <span dir="ltr">lease</span> مالکیت موقت <span dir="ltr">worker</span> است؛ <span dir="ltr">retention</span> عمر شواهد <span dir="ltr">replay</span> است. استفاده از <span dir="ltr">PostgreSQL clock</span> برای تصمیم‌های مشترک اختلاف ساعت میزبان را کم می‌کند. <span dir="ltr">`now()`</span> در <span dir="ltr">PostgreSQL</span> زمان آغاز تراکنش است، در حالی که <span dir="ltr">`clock_timestamp()`</span> جاری است.

حذف <span dir="ltr">claim idempotency</span> بعد از <span dir="ltr">horizon</span> به معنی پایان تضمین پاسخ قبلی است. <span dir="ltr">Published Outbox</span> بعد از <span dir="ltr">horizon</span> قابل حذف است؛ <span dir="ltr">pending/processing/failed</span> باید بمانند. <span dir="ltr">Inbox</span> در این پروژه حذف نمی‌شود چون قرارداد <span dir="ltr">maximum redelivery age</span> وجود ندارد و حذف <span dir="ltr">fingerprint</span> می‌تواند <span dir="ltr">conflict detection</span> را از بین ببرد.

<span dir="ltr">Batch cleanup</span> با <span dir="ltr">SKIP LOCKED</span> مدت تراکنش و رقابت را محدود می‌کند؛ <span dir="ltr">batch size</span> و <span dir="ltr">interval</span> باید با حجم داده سنجیده شوند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 345–356 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
public Task<int> DeleteExpiredAsync(int batchSize, CancellationToken token)
{
    ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, BookingExpirationSettings.MaximumBatchSize);
    return db.Database.ExecuteSqlInterpolatedAsync($"""
        WITH victims AS (
            SELECT actor_id, operation, idempotency_key
            FROM booking.reservation_idempotency
            WHERE completed_at_utc < statement_timestamp() - interval '24 hours'
            ORDER BY completed_at_utc, actor_id, operation, idempotency_key
            LIMIT {batchSize}
            FOR UPDATE SKIP LOCKED
```

</div>

## آزمایش و تمرین عملی

تست <span dir="ltr">PublishedOutboxRetention</span> را بخوان. جدول حالت‌های <span dir="ltr">pending/processing/failed/published recent/published old</span> را بساز و پیش‌بینی کن کدام حذف می‌شوند. سپس اثر <span dir="ltr">replay</span> بعد از <span dir="ltr">TTL claim</span> را روی <span dir="ltr">fixture</span> بررسی کن.

**معیار مشاهده/پذیرش تمرین:** فقط <span dir="ltr">published</span> قدیمی طبق <span dir="ltr">batch</span> حذف شود؛ <span dir="ltr">pending</span>، <span dir="ltr">processing</span>، <span dir="ltr">failed</span> و <span dir="ltr">Inbox</span> باقی بمانند.

### تست‌های مرجع

- <span dir="ltr">[PublishedOutboxRetentionTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)</span>
- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PublishedOutboxRetentionTests|FullyQualifiedName~BookingIdempotencyPostgresTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">TTL</span> یکسان برای <span dir="ltr">Inbox</span> و <span dir="ltr">Outbox</span> مناسب نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">Outbox history</span> انتشار است؛ <span dir="ltr">Inbox</span> هویت مصرف را برای جلوگیری از <span dir="ltr">duplicate/conflicting replay</span> حفظ می‌کند و نیازمند قرارداد مستقل است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">Inbox</span> فعلاً رشد نامحدود دارد و نباید برای تمرین روی محیط واقعی پاک شود.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
