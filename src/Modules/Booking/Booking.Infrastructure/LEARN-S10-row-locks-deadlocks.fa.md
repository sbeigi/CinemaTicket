<div dir="rtl" lang="fa">

# قفل ردیفی و بن‌بست · <span dir="ltr">S10</span>

> جلسهٔ ۱۰ از ۳۲ · هفتهٔ ۳، پایگاه داده و هم‌زمانی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S09-mvcc-isolation.fa.md) · [جلسه بعد](LEARN-S11-booking-atomicity-expiry.fa.md)

## مسئلهٔ این جلسه

دو درخواست هم‌زمان برای صندلی‌های ۱ و ۲ را تصور کن. اگر اولی صندلی ۱ و دومی صندلی ۲ را گرفته باشند و هر کدام منتظر دیگری بماند، به بن‌بست می‌رسیم. این مثال توضیح می‌دهد چرا ترتیب گرفتن قفل در مسیر رزرو مهم است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S09-mvcc-isolation.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`var lockedSeats = await db.InventorySeats.FromSqlInterpolated`</span>
2. <span dir="ltr">[Reservation.cs](../Booking.Domain/Reservation.cs)</span>
3. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
4. <span dir="ltr">[PHASE-01-BOOKING.fa.md](../../../../docs/education/PHASE-01-BOOKING.fa.md)</span>

## سازوکار و دلیل انتخاب

<span dir="ltr">`ReserveAsync`</span> شناسه‌های صندلی را مرتب می‌کند و در <span dir="ltr">PostgreSQL</span> ردیف‌ها را با <span dir="ltr">`FOR NO KEY UPDATE`</span> می‌گیرد. این حالت برای به‌روزرسانی غیرکلیدی مناسب است و با بعضی انواع قفل که <span dir="ltr">`FOR UPDATE`</span> با آن‌ها تعارض دارد سازگار است. قفل‌های گرفته‌شده تا پایان تراکنش باقی می‌مانند.

وقتی مسیرهای همسان از یک ترتیب ثابت پیروی می‌کنند، چرخهٔ سادهٔ انتظار روی دو صندلی شکل نمی‌گیرد. مسیرهای دیگر ممکن است قفل‌های متفاوتی بگیرند و هنوز باید احتمال بن‌بست را در نظر گرفت. قفل درون برنامه، مانند <span dir="ltr">`SemaphoreSlim`</span>، تنها پردازش همان نمونه از برنامه را هماهنگ می‌کند.

گرفتن قفل تازه آغاز بررسی است. تعداد ردیف‌های پیدا‌شده و تعداد ردیف‌های تغییرکرده را در سورس دنبال کن. پایداری رزرو وابسته به این است که نتیجهٔ واقعی عملیات با مجموعهٔ صندلی‌های درخواست‌شده سازگار باشد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در نسخهٔ پایه است (خط‌های ۱۶۸–۱۸۰). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
var lockedSeats = await db.InventorySeats.FromSqlInterpolated($"""
    SELECT screening_id, seat_id, number, row_number, position, category, availability, current_reservation_id
    FROM booking.inventory_seats
    WHERE screening_id = {screeningId} AND seat_id = ANY ({orderedSeatIds})
    ORDER BY seat_id
    FOR NO KEY UPDATE
    """).AsNoTracking().ToListAsync(token);

if (lockedSeats.Count != orderedSeatIds.Length || lockedSeats.Any(x => x.Availability != Available))
    return Result<ReservationDto>.Failure(new Error("Booking.Seats.Unavailable", "One or more requested seats are unavailable.", ErrorType.Conflict));

var now = ToPostgresPrecision(await ReadDatabaseClockAsync(token));
var expiresAt = ToPostgresPrecision(now.Add(options.ReservationDuration));
```

</div>

## تمرین و روش سنجش

تست رزرو دو مجموعهٔ هم‌پوشان را بخوان و برنده و بازنده را مشخص کن. در دو نشست آزمایشی، مسیر معکوس گرفتن قفل را بازسازی کن و در صورت وقوع بن‌بست، ترتیب انتظار و کد <span dir="ltr">SQLSTATE</span> را ثبت کن.

**نتیجهٔ مورد انتظار**

در رقابت روی صندلی مشترک، حداکثر یک رزرو باید موفق شود. اگر آزمایش دوم بن‌بست ساخت، <span dir="ltr">`40P01`</span> را از پیام رد عادی رزرو جدا ثبت کن.

### تست‌های مرتبط

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

ترتیب ثابت صندلی‌ها کدام بن‌بست را کم می‌کند؟

<details>
<summary>پاسخ پیشنهادی</summary>

اگر هر دو مسیر ابتدا شناسهٔ کوچک‌تر را بگیرند، چرخهٔ انتظار ناشی از گرفتن دو صندلی مشترک به ترتیب معکوس شکل نمی‌گیرد. مسیرهای دیگر ممکن است برای ردیف‌ها یا قفل‌های دیگری چرخه بسازند.

</details>

## حدود این مثال

رد شدن رزرو در رقابت بر سر یک صندلی می‌تواند پاسخ عادی کسب‌وکار باشد. آن را جدا از بن‌بست و خطای زیرساخت ثبت کن.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
