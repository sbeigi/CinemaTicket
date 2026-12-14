# S12 | Optimistic Concurrency، Constraint و Query Shape

> دوره CinemaTicket — جلسه 12 از ۳۲ | هفته 3 — PostgreSQL و Concurrency | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) · [جلسه بعد](../../../../Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Optimistic Concurrency، Constraint و Query Shape» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S11](../../../../Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [AuditoriumConfiguration.cs](AuditoriumConfiguration.cs) — عبارت جست‌وجو: `.IsConcurrencyToken()`
2. [Auditorium.cs](../../../Catalog.Domain/Auditoriums/Auditorium.cs)
3. [SeatConfiguration.cs](SeatConfiguration.cs)
4. [BookingDbContext.cs](../../../../Booking/Booking.Infrastructure/BookingDbContext.cs)
5. [CatalogDbContext.cs](../../CatalogDbContext.cs)

## تحلیل پیاده‌سازی و Trade-off

در Catalog، Revision به عنوان concurrency token در update وارد می‌شود؛ اگر DbContext دیگری همان aggregate را تغییر داده باشد، update با revision قدیمی ردیفی را تغییر نمی‌دهد و EF concurrency exception می‌دهد. LayoutVersion تنها تغییر معنایی چیدمان را نشان می‌دهد و جای Revision نیست.

در Booking، contention صندلی بالا است و قفل بدبینانه با update شرطی انتخاب شده است. Optimistic retry برای تعارض کم مناسب‌تر است؛ در hot-seat می‌تواند دوباره‌کاری زیادی ایجاد کند. Unique/check/FK محلی حتی اگر writer از EF استفاده نکند، بخشی از invariant را تضمین می‌کنند.

`AsNoTracking` برای readهای بدون تغییر، tracking اضافه را حذف می‌کند؛ به خودی خود lock یا isolation ایجاد نمی‌کند.

## قطعه‌ای از سورس

گزیده واقعی از [AuditoriumConfiguration.cs](AuditoriumConfiguration.cs) در ZIP مبنا؛ شماره خطوط 49–60 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
    .IsConcurrencyToken()
    .ValueGeneratedNever();

builder.HasIndex(auditorium => new { auditorium.CinemaId, auditorium.Name })
    .IsUnique()
    .HasDatabaseName("ux_auditoriums_cinema_id_name");

builder.HasOne<Cinema>()
    .WithMany()
    .HasForeignKey(auditorium => auditorium.CinemaId)
    .OnDelete(DeleteBehavior.Restrict);

```

## آزمایش و تمرین عملی

دو DbContext مجزا از fixture Catalog باز کن، یک Auditorium را هر دو بخوان و تغییر معتبر متفاوت را commit کن. شکست writer دوم را با تست موجود تطبیق بده؛ سپس توضیح بده retry باید aggregate را دوباره load کند.

**معیار مشاهده/پذیرش تمرین:** writer با Revision قدیمی باید conflict concurrency بگیرد؛ تغییر موفق writer اول باقی بماند.

### تست‌های مرجع

- [AuditoriumConcurrencyTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumConcurrencyTests.cs)
- [AuditoriumLayoutChangeTrackingTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumLayoutChangeTrackingTests.cs)
- [AuditoriumRevisionTests.cs](../../../../../../tests/CinemaTicket.UnitTests/Catalog/AuditoriumRevisionTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~AuditoriumConcurrencyTests|FullyQualifiedName~AuditoriumLayoutChangeTrackingTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AuditoriumRevisionTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا Revision با LayoutVersion فرق دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

Revision رقابت writerها را برای aggregate کنترل می‌کند؛ LayoutVersion معنای نسخه چیدمان برای مصرف‌کننده Snapshot را دارد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هر قید SQL را با مدل دامنه و migration واقعی تطبیق بده؛ green build به‌تنهایی عدم drift را تضمین نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
