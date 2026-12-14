<div dir="rtl" lang="fa">

# <span dir="ltr">S10</span> | <span dir="ltr">Row Lock</span>، ترتیب قفل و <span dir="ltr">Deadlock</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 10 از ۳۲ | هفته 3 — <span dir="ltr">PostgreSQL</span> و <span dir="ltr">Concurrency</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S09-mvcc-isolation.fa.md) · [جلسه بعد](LEARN-S11-booking-atomicity-expiry.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Row Lock</span>، ترتیب قفل و <span dir="ltr">Deadlock</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S09](LEARN-S09-mvcc-isolation.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`var lockedSeats = await db.InventorySeats.FromSqlInterpolated`</span>
2. <span dir="ltr">[Reservation.cs](../Booking.Domain/Reservation.cs)</span>
3. <span dir="ltr">[BookingDbContext.cs](BookingDbContext.cs)</span>
4. <span dir="ltr">[PHASE-01-BOOKING.fa.md](../../../../docs/education/PHASE-01-BOOKING.fa.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

مسیر <span dir="ltr">`ReserveAsync`</span> شناسه صندلی‌ها را مرتب می‌کند و با <span dir="ltr">`ORDER BY seat_id FOR NO KEY UPDATE`</span> قفل می‌گیرد. <span dir="ltr">NO KEY UPDATE</span> با تغییر غیرکلیدی ردیف سازگار است و نسبت به <span dir="ltr">FOR UPDATE</span> برخی تعارض‌های قفل کمتری دارد. قفل‌ها تا پایان <span dir="ltr">transaction</span> نگه داشته می‌شوند.

اگر <span dir="ltr">A</span> صندلی ۱ و سپس ۲ را بگیرد و <span dir="ltr">B</span> برعکس، هر کدام ممکن است منتظر دیگری بماند. ترتیب پایدار روی مسیرهای همسان این چرخه را کاهش می‌دهد. با این حال <span dir="ltr">deadlock</span> در مسیرهای متفاوت، <span dir="ltr">index/FK</span> یا قفل‌های دیگر همچنان ممکن است. <span dir="ltr">`lock`</span> و <span dir="ltr">SemaphoreSlim</span> در <span dir="ltr">C#</span> فقط <span dir="ltr">process</span> محلی را پوشش می‌دهند.

در کد، تعداد صندلی‌های قفل‌شده و تعداد ردیف‌های <span dir="ltr">UPDATE</span> کنترل می‌شود؛ فقط قفل کافی نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 168–180 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست درخواست هم‌پوشان دو مجموعه صندلی را اجرا کن. سپس روی <span dir="ltr">DB disposable</span> ترتیب قفل متفاوت را در دو <span dir="ltr">session</span> بازسازی کن و <span dir="ltr">SQLSTATE 40P01</span> را در صورت وقوع ثبت کن. هر دو <span dir="ltr">transaction</span> را خاتمه بده.

**معیار مشاهده/پذیرش تمرین:** در <span dir="ltr">contention</span> فقط یک رزرو صندلی مشترک موفق شود؛ در آزمایش <span dir="ltr">deadlock</span>، ترتیب قفل و <span dir="ltr">SQLSTATE</span> را ثبت کن.

### تست‌های مرجع

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">ORDER BY</span> همه <span dir="ltr">deadlock</span>ها را حذف می‌کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ فقط نظم قفل این مسیر را هماهنگ می‌کند؛ سایر مسیرها یا منابع ممکن است چرخه بسازند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">Hot-seat conflict</span> یک نتیجه تجاری مورد انتظار است، نه لزوماً خطای زیرساخت.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
