<div dir="rtl" lang="fa">

# <span dir="ltr">S11</span> | رزرو اتمیک، <span dir="ltr">Confirm</span> و <span dir="ltr">Expiration</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 11 از ۳۲ | هفته 3 — <span dir="ltr">PostgreSQL</span> و <span dir="ltr">Concurrency</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S10-row-locks-deadlocks.fa.md) · [جلسه بعد](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «رزرو اتمیک، <span dir="ltr">Confirm</span> و <span dir="ltr">Expiration</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S10](LEARN-S10-row-locks-deadlocks.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`var changed = await db.Database.ExecuteSqlInterpolatedAsync`</span>
2. <span dir="ltr">[BookingExpirationWorker.cs](BookingExpirationWorker.cs)</span>
3. <span dir="ltr">[Reservation.cs](../Booking.Domain/Reservation.cs)</span>
4. <span dir="ltr">[ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)</span>
5. <span dir="ltr">[ConfirmedReservationForTicketingReader.cs](ConfirmedReservationForTicketingReader.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">`ReserveAsync`</span> <span dir="ltr">claim</span>، <span dir="ltr">Reservation</span>، <span dir="ltr">ReservationSeat</span>، مالکیت <span dir="ltr">inventory</span>، <span dir="ltr">snapshot</span> پاسخ و <span dir="ltr">Outbox</span> را در یک <span dir="ltr">transaction</span> می‌نویسد. اگر یک صندلی ناموجود باشد یا <span dir="ltr">row count</span> نخواند، بازگشت بدون <span dir="ltr">commit</span> باعث <span dir="ltr">rollback</span> می‌شود. نتیجه 201 فقط پس از <span dir="ltr">commit</span> برمی‌گردد.

<span dir="ltr">`ConfirmAsync`</span> ابتدا <span dir="ltr">Reservation</span> را قفل می‌کند، سپس صندلی‌های همان <span dir="ltr">reservation</span> را قفل می‌کند؛ <span dir="ltr">deadline</span> پس از انتظار با ساعت <span dir="ltr">PostgreSQL</span> کنترل می‌شود. تأیید تکراری با <span dir="ltr">payment</span> یکسان موفق و <span dir="ltr">payment</span> دیگر <span dir="ltr">conflict</span> است. <span dir="ltr">Expiration</span> نیز از مسیر قفل <span dir="ltr">reservation</span> و شرط مالکیت صندلی استفاده می‌کند؛ آزادسازی نباید مالکیت یک رزرو دیگر را پاک کند.

<span dir="ltr">Domain</span> زمان و وضعیت را کنترل می‌کند و <span dir="ltr">Store consistency</span> چند ردیف را. <span dir="ltr">Expiration worker</span> فقط یکی از مسیرهای تغییر است؛ وجود <span dir="ltr">worker</span> شرط لازم تشخیص <span dir="ltr">deadline</span> در <span dir="ltr">Confirm</span> نیست.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[BookingStore.cs](BookingStore.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 195–206 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

یک تست ۲ صندلی اجرا کن که یکی از قبل <span dir="ltr">Held</span> است. بررسی کن بازنده هیچ <span dir="ltr">ReservationSeat</span> یا <span dir="ltr">Outbox</span> اضافه نداشته باشد. سپس <span dir="ltr">deadline</span> را در <span dir="ltr">fixture</span> آزمایشی منقضی کن و <span dir="ltr">Confirm</span> و <span dir="ltr">Expiration</span> را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** بازنده هیچ اثر ناقص و <span dir="ltr">Outbox</span> تازه نداشته باشد؛ <span dir="ltr">confirm</span> پس از <span dir="ltr">deadline</span> رد شود.

### تست‌های مرجع

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[BookingOutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingOutboxPostgresTests.cs)</span>
- <span dir="ltr">[ReservationTests.cs](../../../../tests/CinemaTicket.UnitTests/Booking/ReservationTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~BookingOutboxPostgresTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~ReservationTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا زمان را بعد از گرفتن قفل می‌خوانیم؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

انتظار قفل ممکن است از <span dir="ltr">deadline</span> عبور کند؛ زمان شروع تراکنش برای تصمیم نهایی معتبر نیست.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

شرط‌های <span dir="ltr">SQL</span> و <span dir="ltr">row count</span> را بدون بررسی همه <span dir="ltr">invariant</span>ها حذف نکن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
