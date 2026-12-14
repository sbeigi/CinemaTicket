<div dir="rtl" lang="fa">

# رزرو اتمیک، تأیید و پایان مهلت · <span dir="ltr">S11</span>

> جلسهٔ ۱۱ از ۳۲ · هفتهٔ ۳، پایگاه داده و هم‌زمانی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S10-row-locks-deadlocks.fa.md) · [جلسه بعد](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)

## مسئلهٔ این جلسه

مشتری دو صندلی می‌خواهد. اگر یکی آزاد و دیگری قبلاً رزرو شده باشد، سامانه باید درخواست را یکجا رد کند. هنگام تأیید یا آزادسازی صندلی هم باید بررسی شود که صندلی هنوز در اختیار همان رزرو است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S10-row-locks-deadlocks.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`var changed = await db.Database.ExecuteSqlInterpolatedAsync`</span>
2. <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>
3. <span dir="ltr">[Reservation.cs](../Booking.Domain/Reservation.cs)</span>
4. <span dir="ltr">[ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)</span>
5. <span dir="ltr">[ConfirmedReservationForTicketingReader.cs](ConfirmedReservationForTicketingReader.cs)</span>

## سازوکار و دلیل انتخاب

در <span dir="ltr">`ReserveAsync`</span> رکورد درخواست، رزرو، ردیف‌های صندلی، مالکیت موجودی، تصویر پاسخ و پیام <span dir="ltr">Outbox</span> در یک تراکنش ثبت می‌شوند. اگر مجموعهٔ پیدا‌شده ناقص باشد یا به‌روزرسانی تعداد مورد انتظار ردیف‌ها را تغییر ندهد، خروج بدون ثبت نهایی تراکنش اثر ناقص را برمی‌گرداند. پاسخ ۲۰۱ بعد از ثبت قطعی برمی‌گردد.

تأیید ابتدا رکورد رزرو و سپس صندلی‌های متعلق به آن را قفل می‌کند. پس از انتظار، مهلت از روی ساعت <span dir="ltr">PostgreSQL</span> بررسی می‌شود. تکرار تأیید با همان پرداخت قابل پذیرش است و پرداخت دیگری تعارض دارد. در مسیر انقضا نیز آزادسازی مقید به مالکیت صندلی است تا رزرو قدیمی نتواند صندلیِ رزرو دیگری را آزاد کند.

مدل دامنه قواعد وضعیت و مهلت را بیان می‌کند و لایهٔ ذخیره‌سازی هماهنگی چند ردیف را بر عهده دارد. اگر پردازش‌گر انقضا دیر اجرا شود، مسیر تأیید همچنان باید مهلت را خودش بررسی کند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۱۹۵–۲۰۶). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
var changed = await db.Database.ExecuteSqlInterpolatedAsync($"""
    UPDATE booking.inventory_seats
    SET availability = {SeatHeld}, current_reservation_id = {reservationId}
    WHERE screening_id = {screeningId} AND seat_id = ANY ({orderedSeatIds})
      AND availability = {Available} AND current_reservation_id IS NULL
    """, token);
if (changed != orderedSeatIds.Length)
    return Result<ReservationDto>.Failure(new Error("Booking.Seats.Unavailable", "One or more requested seats are unavailable.", ErrorType.Conflict));

var completed = await db.Database.ExecuteSqlInterpolatedAsync($"""
    UPDATE booking.reservation_idempotency
    SET completed_at_utc = clock_timestamp(), reservation_id = {reservationId}, screening_id = {screeningId},
```

</div>

## تمرین و روش سنجش

در دادهٔ آزمایشی، درخواست دو صندلی بده که یکی در اختیار رزروی دیگر است. اثر آن را روی رزرو، صندلی‌ها و <span dir="ltr">Outbox</span> بررسی کن. سپس یک رزرو منقضی‌شده را جداگانه در مسیر تأیید و آزادسازی دنبال کن.

**نتیجهٔ مورد انتظار**

در نمونهٔ اول، هیچ اثر ناقصی از رزرو ناموفق نباید ثبت شود. در نمونهٔ دوم، تأیید پس از مهلت باید رد شود و آزادسازی تنها بر صندلی‌های همان رزرو اثر بگذارد.

### تست‌های مرتبط

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[BookingOutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingOutboxPostgresTests.cs)</span>
- <span dir="ltr">[ReservationTests.cs](../../../../tests/CinemaTicket.UnitTests/Booking/ReservationTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~BookingOutboxPostgresTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~ReservationTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا زمان معتبر را بعد از گرفتن قفل می‌خوانیم؟

<details>
<summary>پاسخ پیشنهادی</summary>

ممکن است رزرو هنگام آغاز انتظار معتبر و هنگام پایان انتظار منقضی شده باشد. خواندن ساعت جاری پس از قفل، مهلت را در لحظه‌ای می‌سنجد که عملیات واقعاً می‌تواند تصمیم بگیرد.

</details>

## حدود این مثال

هر تغییر در شروط <span dir="ltr">SQL</span> یا بررسی تعداد ردیف‌ها را با تست رقابت و بررسی مالکیت ارزیابی کن. درست‌بودن مسیر موفق برای این قاعده کافی نیست.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
