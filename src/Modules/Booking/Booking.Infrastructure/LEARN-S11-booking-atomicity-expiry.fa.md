# S11 | رزرو اتمیک، Confirm و Expiration

> دوره CinemaTicket — جلسه 11 از ۳۲ | هفته 3 — PostgreSQL و Concurrency | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S10-row-locks-deadlocks.fa.md) · [جلسه بعد](../../Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S12-optimistic-concurrency.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «رزرو اتمیک، Confirm و Expiration» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S10](LEARN-S10-row-locks-deadlocks.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [BookingStore.cs](BookingStore.cs) — عبارت جست‌وجو: `var changed = await db.Database.ExecuteSqlInterpolatedAsync`
2. [BookingExpirationWorker.cs](BookingExpirationWorker.cs)
3. [Reservation.cs](../Booking.Domain/Reservation.cs)
4. [ReservationPaymentWindowReader.cs](ReservationPaymentWindowReader.cs)
5. [ConfirmedReservationForTicketingReader.cs](ConfirmedReservationForTicketingReader.cs)

## تحلیل پیاده‌سازی و Trade-off

`ReserveAsync` claim، Reservation، ReservationSeat، مالکیت inventory، snapshot پاسخ و Outbox را در یک transaction می‌نویسد. اگر یک صندلی ناموجود باشد یا row count نخواند، بازگشت بدون commit باعث rollback می‌شود. نتیجه 201 فقط پس از commit برمی‌گردد.

`ConfirmAsync` ابتدا Reservation را قفل می‌کند، سپس صندلی‌های همان reservation را قفل می‌کند؛ deadline پس از انتظار با ساعت PostgreSQL کنترل می‌شود. تأیید تکراری با payment یکسان موفق و payment دیگر conflict است. Expiration نیز از مسیر قفل reservation و شرط مالکیت صندلی استفاده می‌کند؛ آزادسازی نباید مالکیت یک رزرو دیگر را پاک کند.

Domain زمان و وضعیت را کنترل می‌کند و Store consistency چند ردیف را. Expiration worker فقط یکی از مسیرهای تغییر است؛ وجود worker شرط لازم تشخیص deadline در Confirm نیست.

## قطعه‌ای از سورس

گزیده واقعی از [BookingStore.cs](BookingStore.cs) در ZIP مبنا؛ شماره خطوط 195–206 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

یک تست ۲ صندلی اجرا کن که یکی از قبل Held است. بررسی کن بازنده هیچ ReservationSeat یا Outbox اضافه نداشته باشد. سپس deadline را در fixture آزمایشی منقضی کن و Confirm و Expiration را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** بازنده هیچ اثر ناقص و Outbox تازه نداشته باشد؛ confirm پس از deadline رد شود.

### تست‌های مرجع

- [BookingPostgresConcurrencyTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)
- [BookingOutboxPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingOutboxPostgresTests.cs)
- [ReservationTests.cs](../../../../tests/CinemaTicket.UnitTests/Booking/ReservationTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~BookingOutboxPostgresTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~ReservationTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا زمان را بعد از گرفتن قفل می‌خوانیم؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

انتظار قفل ممکن است از deadline عبور کند؛ زمان شروع تراکنش برای تصمیم نهایی معتبر نیست.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

شرط‌های SQL و row count را بدون بررسی همه invariantها حذف نکن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
