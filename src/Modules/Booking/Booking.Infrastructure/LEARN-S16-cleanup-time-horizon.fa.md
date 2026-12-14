<div dir="rtl" lang="fa">

# ساعت پایگاه داده و زمان نگهداری سوابق · <span dir="ltr">S16</span>

> جلسهٔ ۱۶ از ۳۲ · هفتهٔ ۴، تکرار امن عملیات و هماهنگی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) · [جلسه بعد](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S17-transactional-outbox.fa.md)

## مسئلهٔ این جلسه

«زمان پایان» در مسیر رزرو، صف کار و نگهداری سوابق سه معنای متفاوت دارد. پیش از حذف هر داده باید روشن کنی که مهلت کدام حق یا تضمین پایان یافته است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S15-lease-fencing.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public Task<int> DeleteExpiredAsync`</span>
2. <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>
3. <span dir="ltr">[OutboxRetentionWorker.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/OutboxRetentionWorker.cs)</span>
4. <span dir="ltr">[PostgresOutbox.cs](../../../BuildingBlocks/CinemaTicket.Infrastructure/Messaging/PostgresOutbox.cs)</span>
5. <span dir="ltr">[KNOWN-LIMITATIONS.md](../../../../docs/KNOWN-LIMITATIONS.md)</span>

## سازوکار و دلیل انتخاب

مهلت رزرو تعیین می‌کند صندلی تا چه زمانی برای مشتری نگه داشته شود. اجارهٔ کار تعیین می‌کند کدام پردازش‌گر تا چه زمانی حق تکمیل یک کار را دارد. بازهٔ نگهداری تعیین می‌کند سیستم تا چه زمانی شواهد یک درخواست یا پیام را برای تشخیص تکرار حفظ کند. ساعت <span dir="ltr">PostgreSQL</span> مبنای مشترک تصمیم است. <span dir="ltr">`now()`</span> زمان شروع تراکنش و <span dir="ltr">`clock_timestamp()`</span> ساعت جاری را نشان می‌دهد.

رکورد اولیهٔ درخواست پس از پایان بازهٔ نگهداری ممکن است پاک شود و بازیابی پاسخ قبلی دیگر تضمین‌شده نیست. <span dir="ltr">Outbox</span> فقط پیام‌های منتشرشدهٔ قدیمی را حذف می‌کند. پیام در انتظار، در حال پردازش یا ناموفق هنوز می‌تواند برای رسیدگی لازم باشد. در <span dir="ltr">Inbox</span>، برداشتن سابقه بدون دانستن حداکثر سن تحویل مجدد ممکن است امکان تشخیص پیام تکراری یا ناسازگار را از بین ببرد.

پاک‌سازی دسته‌ای با کنار گذاشتن ردیف‌های قفل‌شده، مدت رقابت بر سر داده را محدود می‌کند. هنگام تعیین اندازهٔ دسته و فاصلهٔ اجرا، تعداد رکوردهای واجد شرایط و اثر پاک‌سازی بر کار جاری را هم اندازه بگیر.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۳۴۵–۳۵۶). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

تست نگهداری <span dir="ltr">Outbox</span> را بخوان و برای پنج وضعیتِ در انتظار، در حال پردازش، ناموفق، منتشرشدهٔ تازه و منتشرشدهٔ قدیمی، حذف یا نگهداری را پیش‌بینی کن. در دادهٔ آزمایشی، رفتار یک درخواست تکراری را قبل و بعد از پایان بازه هم مقایسه کن.

**نتیجهٔ مورد انتظار**

فقط ردیف‌های منتشرشدهٔ قدیمی باید مطابق محدودیت دسته حذف شوند. ردیف درگیر و سابقهٔ <span dir="ltr">Inbox</span> باید باقی بمانند.

### تست‌های مرتبط

- <span dir="ltr">[PublishedOutboxRetentionTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)</span>
- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~PublishedOutboxRetentionTests|FullyQualifiedName~BookingIdempotencyPostgresTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا بازهٔ نگهداری <span dir="ltr">Inbox</span> و <span dir="ltr">Outbox</span> را جدا تعیین می‌کنیم؟

<details>
<summary>پاسخ پیشنهادی</summary>

سابقهٔ <span dir="ltr">Outbox</span> منتشرشده برای عملیات انتشار نقش محدودی دارد. <span dir="ltr">Inbox</span> شاهد پردازش قبلی و محتوای پیام است. تا وقتی پیام قدیمی ممکن است دوباره برسد، حذف آن شاهد بر تشخیص تکرار و تعارض اثر دارد.

</details>

## حدود این مثال

<span dir="ltr">Inbox</span> در این نسخه سیاست حذف ندارد و حجم آن با گذشت زمان زیاد می‌شود. تعیین سیاست حذف به دانستن مدت ممکن برای ارسال مجدد نیاز دارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
