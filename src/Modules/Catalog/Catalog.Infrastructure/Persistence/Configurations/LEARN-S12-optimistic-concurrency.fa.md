<div dir="rtl" lang="fa">

# <span dir="ltr">S12</span> | <span dir="ltr">Optimistic Concurrency</span>، <span dir="ltr">Constraint</span> و <span dir="ltr">Query Shape</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 12 از ۳۲ | هفته 3 — <span dir="ltr">PostgreSQL</span> و <span dir="ltr">Concurrency</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) · [جلسه بعد](../../../../Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Optimistic Concurrency</span>، <span dir="ltr">Constraint</span> و <span dir="ltr">Query Shape</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S11](../../../../Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`.IsConcurrencyToken()`</span>
2. <span dir="ltr">[Auditorium.cs](../../../Catalog.Domain/Auditoriums/Auditorium.cs)</span>
3. <span dir="ltr">[SeatConfiguration.cs](SeatConfiguration.cs)</span>
4. <span dir="ltr">[BookingDbContext.cs](../../../../Booking/Booking.Infrastructure/BookingDbContext.cs)</span>
5. <span dir="ltr">[CatalogDbContext.cs](../../CatalogDbContext.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

در <span dir="ltr">Catalog</span>، <span dir="ltr">Revision</span> به عنوان <span dir="ltr">concurrency token</span> در <span dir="ltr">update</span> وارد می‌شود؛ اگر <span dir="ltr">DbContext</span> دیگری همان <span dir="ltr">aggregate</span> را تغییر داده باشد، <span dir="ltr">update</span> با <span dir="ltr">revision</span> قدیمی ردیفی را تغییر نمی‌دهد و <span dir="ltr">EF concurrency exception</span> می‌دهد. <span dir="ltr">LayoutVersion</span> تنها تغییر معنایی چیدمان را نشان می‌دهد و جای <span dir="ltr">Revision</span> نیست.

در <span dir="ltr">Booking</span>، <span dir="ltr">contention</span> صندلی بالا است و قفل بدبینانه با <span dir="ltr">update</span> شرطی انتخاب شده است. <span dir="ltr">Optimistic retry</span> برای تعارض کم مناسب‌تر است؛ در <span dir="ltr">hot-seat</span> می‌تواند دوباره‌کاری زیادی ایجاد کند. <span dir="ltr">Unique/check/FK</span> محلی حتی اگر <span dir="ltr">writer</span> از <span dir="ltr">EF</span> استفاده نکند، بخشی از <span dir="ltr">invariant</span> را تضمین می‌کنند.

<span dir="ltr">`AsNoTracking`</span> برای <span dir="ltr">read</span>های بدون تغییر، <span dir="ltr">tracking</span> اضافه را حذف می‌کند؛ به خودی خود <span dir="ltr">lock</span> یا <span dir="ltr">isolation</span> ایجاد نمی‌کند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 49–60 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

دو <span dir="ltr">DbContext</span> مجزا از <span dir="ltr">fixture Catalog</span> باز کن، یک <span dir="ltr">Auditorium</span> را هر دو بخوان و تغییر معتبر متفاوت را <span dir="ltr">commit</span> کن. شکست <span dir="ltr">writer</span> دوم را با تست موجود تطبیق بده؛ سپس توضیح بده <span dir="ltr">retry</span> باید <span dir="ltr">aggregate</span> را دوباره <span dir="ltr">load</span> کند.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">writer</span> با <span dir="ltr">Revision</span> قدیمی باید <span dir="ltr">conflict concurrency</span> بگیرد؛ تغییر موفق <span dir="ltr">writer</span> اول باقی بماند.

### تست‌های مرجع

- <span dir="ltr">[AuditoriumConcurrencyTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumConcurrencyTests.cs)</span>
- <span dir="ltr">[AuditoriumLayoutChangeTrackingTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumLayoutChangeTrackingTests.cs)</span>
- <span dir="ltr">[AuditoriumRevisionTests.cs](../../../../../../tests/CinemaTicket.UnitTests/Catalog/AuditoriumRevisionTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~AuditoriumConcurrencyTests|FullyQualifiedName~AuditoriumLayoutChangeTrackingTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AuditoriumRevisionTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">Revision</span> با <span dir="ltr">LayoutVersion</span> فرق دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">Revision</span> رقابت <span dir="ltr">writer</span>ها را برای <span dir="ltr">aggregate</span> کنترل می‌کند؛ <span dir="ltr">LayoutVersion</span> معنای نسخه چیدمان برای مصرف‌کننده <span dir="ltr">Snapshot</span> را دارد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هر قید <span dir="ltr">SQL</span> را با مدل دامنه و <span dir="ltr">migration</span> واقعی تطبیق بده؛ <span dir="ltr">green build</span> به‌تنهایی عدم <span dir="ltr">drift</span> را تضمین نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
