<div dir="rtl" lang="fa">

# مالکیت موقت کار و شمارهٔ نسل آن · <span dir="ltr">S15</span>

> جلسهٔ ۱۵ از ۳۲ · هفتهٔ ۴، تکرار امن عملیات و هماهنگی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) · [جلسه بعد](../../../Modules/Booking/Booking.Infrastructure/LEARN-S16-cleanup-time-horizon.fa.md)

## مسئلهٔ این جلسه

یک پردازش‌گر پیام را برمی‌دارد و هنگام ارسال کند می‌شود. وقتی مدت مالکیتش تمام شد، پردازش‌گر دوم همان کار را می‌گیرد. اگر نتیجهٔ اولی دیرتر برسد، پایگاه داده چگونه تشخیص می‌دهد کدام پردازش‌گر اجازهٔ ثبت پایان کار را دارد؟

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../Modules/Booking/Booking.Infrastructure/LEARN-S14-durable-claim-replay.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public async Task<IReadOnlyList<OutboxClaim>> ClaimAsync`</span>
2. <span dir="ltr">[FulfillmentStore.cs](../../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentStore.cs)</span>
3. <span dir="ltr">[PaymentStore.cs](../../../Modules/Payments/Payments.Infrastructure/PaymentStore.cs)</span>
4. <span dir="ltr">[BookingLeaseFencingExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingLeaseFencingExperiment.cs)</span>
5. <span dir="ltr">[PHASE-03-MESSAGING.fa.md](../../../../docs/education/PHASE-03-MESSAGING.fa.md)</span>

## سازوکار و دلیل انتخاب

اجارهٔ کار <span dir="ltr">(Lease)</span> مالکیت موقت یک ردیف را مشخص می‌کند. <span dir="ltr">`ClaimAsync`</span> کارهای موعدرسیده یا ردیف‌های دارای اجارهٔ منقضی‌شده را با <span dir="ltr">`FOR UPDATE SKIP LOCKED`</span> انتخاب می‌کند. سپس نام مالک، مهلت و شمارهٔ نسل مالکیت <span dir="ltr">(Fencing Token)</span> ثبت می‌شود. تراکنش کوتاه می‌ماند تا ارسال شبکه زیر قفل پایگاه داده انجام نشود.

وقتی پردازش‌گر دوم کار را تحویل می‌گیرد، شمارهٔ نسل بیشتر می‌شود. عملیات تکمیل مالک، شمارهٔ نسل و مهلت را بررسی می‌کند. پاسخ دیرهنگام مالک اول با شمارهٔ قدیمی می‌رسد و نباید وضعیت جاری را تغییر دهد. مهلت از روی ساعت جاری <span dir="ltr">PostgreSQL</span> سنجیده می‌شود.

رد ثبت قدیمی در پایگاه داده به معنای جلوگیری از هر اثر بیرونی نیست. شاید پردازش‌گر اول قبلاً به مقصد درخواست فرستاده باشد. مقصد باید با شناسهٔ پایدار عملیات بتواند درخواست تکراری را تشخیص دهد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[PostgresOutbox.cs](PostgresOutbox.cs)</span> در نسخهٔ پایه است (خط‌های ۷۰–۸۱). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
public async Task<IReadOnlyList<OutboxClaim>> ClaimAsync(Guid owner, int batchSize, TimeSpan leaseDuration,
    CancellationToken token)
{
    ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
    ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 200);
    ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
    await using var connection = await OpenAsync(token);
    await using var retire = new NpgsqlCommand($"""
        WITH exhausted AS (
            SELECT message_id FROM {_table}
            WHERE state = 'processing' AND lease_expires_at_utc <= statement_timestamp()
                AND attempt_count >= @maximum
```

</div>

## تمرین و روش سنجش

در دادهٔ آزمایشی، کار را به مالک اول بده، مهلت را منقضی کن و همان کار را به مالک دوم بسپار. ثبت تکمیل را ابتدا با اطلاعات اولی و سپس با اطلاعات دومی امتحان کن.

**نتیجهٔ مورد انتظار**

شمارهٔ نسل مالک دوم باید بیشتر باشد. ثبت دیرهنگام مالک اول باید بی‌اثر بماند و مالک جاری بتواند کار را به پایان برساند.

### تست‌های مرتبط

- <span dir="ltr">[OutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/OutboxPostgresTests.cs)</span>
- <span dir="ltr">[FulfillmentPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentPostgresTests.cs)</span>
- <span dir="ltr">[BookingLeaseFencingExperiment.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingLeaseFencingExperiment.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~OutboxPostgresTests|FullyQualifiedName~FulfillmentPostgresTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

انقضای اجاره چگونه جلوی ثبت نتیجهٔ پردازش‌گر قدیمی را می‌گیرد؟

<details>
<summary>پاسخ پیشنهادی</summary>

مهلت به‌تنهایی نشان می‌دهد کار می‌تواند دوباره واگذار شود. هر واگذاری شمارهٔ نسل را عوض می‌کند و ثبت نتیجه با شمارهٔ نسل قدیمی رد می‌شود. برای اثری که قبلاً به مقصد رسیده همچنان باید هویت عملیات را در مقصد کنترل کرد.

</details>

## حدود این مثال

ردیفِ درگیرِ قفل ممکن است در یک دور انتخاب نشود. <span dir="ltr">`SKIP LOCKED`</span> به پیشروی کارهای دیگر کمک می‌کند و نوبت‌دهی قطعی یا تحویل یکتا را تضمین نمی‌کند.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
