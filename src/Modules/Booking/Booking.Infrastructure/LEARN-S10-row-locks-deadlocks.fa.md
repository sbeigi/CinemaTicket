# S10 | Row Lock، ترتیب قفل و Deadlock

> دوره CinemaTicket — جلسه 10 از ۳۲ | هفته 3 — PostgreSQL و Concurrency | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S09-mvcc-isolation.fa.md) · [جلسه بعد](LEARN-S11-booking-atomicity-expiry.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Row Lock، ترتیب قفل و Deadlock» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S09](LEARN-S09-mvcc-isolation.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `var lockedSeats = await db.InventorySeats.FromSqlInterpolated`
2. [Reservation.cs](../Booking.Domain/Reservation.cs)
3. [BookingDbContext.cs](BookingDbContext.cs)
4. [PHASE-01-BOOKING.fa.md](../../../../docs/education/PHASE-01-BOOKING.fa.md)

## تحلیل پیاده‌سازی و Trade-off

مسیر `ReserveAsync` شناسه صندلی‌ها را مرتب می‌کند و با `ORDER BY seat_id FOR NO KEY UPDATE` قفل می‌گیرد. NO KEY UPDATE با تغییر غیرکلیدی ردیف سازگار است و نسبت به FOR UPDATE برخی تعارض‌های قفل کمتری دارد. قفل‌ها تا پایان transaction نگه داشته می‌شوند.

اگر A صندلی ۱ و سپس ۲ را بگیرد و B برعکس، هر کدام ممکن است منتظر دیگری بماند. ترتیب پایدار روی مسیرهای همسان این چرخه را کاهش می‌دهد. با این حال deadlock در مسیرهای متفاوت، index/FK یا قفل‌های دیگر همچنان ممکن است. `lock` و SemaphoreSlim در C# فقط process محلی را پوشش می‌دهند.

در کد، تعداد صندلی‌های قفل‌شده و تعداد ردیف‌های UPDATE کنترل می‌شود؛ فقط قفل کافی نیست.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 168–180 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

تست درخواست هم‌پوشان دو مجموعه صندلی را اجرا کن. سپس روی DB disposable ترتیب قفل متفاوت را در دو session بازسازی کن و SQLSTATE 40P01 را در صورت وقوع ثبت کن. هر دو transaction را خاتمه بده.

**معیار مشاهده/پذیرش تمرین:** در contention فقط یک رزرو صندلی مشترک موفق شود؛ در آزمایش deadlock، ترتیب قفل و SQLSTATE را ثبت کن.

### تست‌های مرجع

- [BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا ORDER BY همه deadlockها را حذف می‌کند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ فقط نظم قفل این مسیر را هماهنگ می‌کند؛ سایر مسیرها یا منابع ممکن است چرخه بسازند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

Hot-seat conflict یک نتیجه تجاری مورد انتظار است، نه لزوماً خطای زیرساخت.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
