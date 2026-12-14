<div dir="rtl" lang="fa">

# بازیابی انتشار پس از قطعی <span dir="ltr">RabbitMQ</span> · <span dir="ltr">S20</span>

> جلسهٔ ۲۰ از ۳۲ · هفتهٔ ۵، پیام‌رسانی قابل بازیابی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) · [جلسه بعد](../../../Modules/Payments/Payments.Domain/LEARN-S21-payment-unknown-failover.fa.md)

## مسئلهٔ این جلسه

اگر <span dir="ltr">RabbitMQ</span> موقتاً از دسترس خارج شود، ثبت رزرو می‌تواند همچنان موفق باشد. پرسش این جلسه این است که پیام از کجا دوباره پیدا می‌شود و چه زمانی تلاش مجدد متوقف خواهد شد.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../Modules/Booking/Booking.Infrastructure/LEARN-S19-inbox-duplicates.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`private async Task ProcessBatchAsync`</span>
2. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span>
3. <span dir="ltr">[OutboxRetentionWorker.cs](OutboxRetentionWorker.cs)</span>
4. <span dir="ltr">[MessagingRegistration.cs](../../../Hosts/CinemaTicket.Api/MessagingRegistration.cs)</span>
5. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## سازوکار و دلیل انتخاب

پردازش‌گر <span dir="ltr">Outbox</span> در هر دور محدودهٔ وابستگی جدا باز می‌کند و از طرح‌واره‌های ثبت‌شده کار می‌گیرد. تعداد کارهای برداشته‌شده با ظرفیت پردازش هماهنگ است تا پیام‌ها بی‌دلیل زیر اجاره منتظر نمانند. تماس شبکه بیرون از تراکنش و با مهلت محدود انجام می‌شود. فاصلهٔ تلاش‌ها افزایش می‌یابد و اندکی پراکندگی زمانی دارد تا همهٔ کارها هم‌زمان دوباره به کارگزار فشار نیاورند.

هنگام قطعی، پیام در جدول باقی می‌ماند. وقتی کارگزار برگردد یا <span dir="ltr">API</span> دوباره راه بیفتد، انتشار با همان شناسه ادامه پیدا می‌کند. عملیات ثبت تغییر وضعیت، مالکیت و شمارهٔ نسل را می‌سنجد. پیام پس از رسیدن به سقف تلاش ناموفق علامت می‌خورد و برای ورود دوباره به صف، مسیر صریح دارد.

برای خواندن وضعیت یک پیام ابتدا بپرس آخرین تغییر پایدار چه بوده است. خطای گذرای شبکه ممکن است با تلاش دوباره رفع شود. محتوای ناسازگار با قرارداد برای اصلاح به بررسی دیگری نیاز دارد و صرف تکرار کردن همان پیام کمکی نمی‌کند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[OutboxPublisher.cs](OutboxPublisher.cs)</span> در نسخهٔ پایه است (خط‌های ۷۰–۸۱). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
private async Task ProcessBatchAsync(PostgresOutbox store, CancellationToken token)
{
    // A claim wave contains only work that can attempt publication immediately.
    var remaining = options.BatchSize;
    while (remaining > 0)
    {
        var requested = Math.Min(remaining, options.Concurrency);
        var claims = await store.ClaimAsync(_owner, requested, options.LeaseDuration, token);
        await Task.WhenAll(claims.Select(claim => PublishOneAsync(store, claim, token)));
        if (claims.Count < requested)
            break;

```

</div>

## تمرین و روش سنجش

طبق راهنمای آزمایش، در محیط جدا <span dir="ltr">RabbitMQ</span> را متوقف کن، یک رزرو ثبت کن و شناسهٔ پیام در انتظار را یادداشت کن. سپس محیط را به وضعیت سالم برگردان و همان شناسه را تا انتشار و ثبت اثر محلی دنبال کن.

**نتیجهٔ مورد انتظار**

در هر دو سوی قطعی باید همان شناسه را ببینی. تغییر وضعیت انتشار را جدا از تعداد اثرهای ثبت‌شده در مصرف‌کننده گزارش کن.

### تست‌های مرتبط

- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)</span>
- <span dir="ltr">[PublishedOutboxRetentionTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~OutboxPostgresTests|FullyQualifiedName~PublishedOutboxRetentionTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا گرفتن همهٔ کارهای دسته در ابتدای دور می‌تواند به انتشار دوباره بینجامد؟

<details>
<summary>پاسخ پیشنهادی</summary>

اگر ظرفیت ارسال از شمار کارهای گرفته‌شده کمتر باشد، بعضی پیام‌ها پیش از رسیدن نوبتشان زمان زیادی در اجاره می‌مانند. وقتی مهلت تمام شود، پردازش‌گر دیگری می‌تواند همان کار را دوباره بردارد.

</details>

## حدود این مثال

خطای خواندن شاخص عقب‌ماندگی از عملیات اصلی جدا شده است. اگر خود پرس‌وجو کند باشد، می‌تواند آغاز یک دور پردازش را عقب بیندازد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
