# S16 | زمان معتبر، Cleanup و Replay Horizon

> دوره CinemaTicket — جلسه 16 از ۳۲ | هفته 4 — Idempotency و Coordination | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «زمان معتبر، Cleanup و Replay Horizon» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S15](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `public Task<int> DeleteExpiredAsync`
2. [BookingExpirationWorker.cs](BookingExpirationWorker.cs)
3. [OutboxRetentionWorker.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxRetentionWorker.cs)
4. [PostgresOutbox.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs)
5. [KNOWN-LIMITATIONS.md](../../../../docs/KNOWN-LIMITATIONS.md)

## تحلیل پیاده‌سازی و Trade-off

Expiry رزرو، lease و retention سه مفهوم متفاوت‌اند. Expiry تعیین مهلت Hold است؛ lease مالکیت موقت worker است؛ retention عمر شواهد replay است. استفاده از PostgreSQL clock برای تصمیم‌های مشترک اختلاف ساعت میزبان را کم می‌کند. `now()` در PostgreSQL زمان آغاز تراکنش است، در حالی که `clock_timestamp()` جاری است.

حذف claim idempotency بعد از horizon به معنی پایان تضمین پاسخ قبلی است. Published Outbox بعد از horizon قابل حذف است؛ pending/processing/failed باید بمانند. Inbox در این پروژه حذف نمی‌شود چون قرارداد maximum redelivery age وجود ندارد و حذف fingerprint می‌تواند conflict detection را از بین ببرد.

Batch cleanup با SKIP LOCKED مدت تراکنش و رقابت را محدود می‌کند؛ batch size و interval باید با حجم داده سنجیده شوند.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 345–356 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست PublishedOutboxRetention را بخوان. جدول حالت‌های pending/processing/failed/published recent/published old را بساز و پیش‌بینی کن کدام حذف می‌شوند. سپس اثر replay بعد از TTL claim را روی fixture بررسی کن.

**معیار مشاهده/پذیرش تمرین:** فقط published قدیمی طبق batch حذف شود؛ pending، processing، failed و Inbox باقی بمانند.

### تست‌های مرجع

- [PublishedOutboxRetentionTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)
- [BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PublishedOutboxRetentionTests|FullyQualifiedName~BookingIdempotencyPostgresTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا TTL یکسان برای Inbox و Outbox مناسب نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

Outbox history انتشار است؛ Inbox هویت مصرف را برای جلوگیری از duplicate/conflicting replay حفظ می‌کند و نیازمند قرارداد مستقل است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

Inbox فعلاً رشد نامحدود دارد و نباید برای تمرین روی محیط واقعی پاک شود.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
