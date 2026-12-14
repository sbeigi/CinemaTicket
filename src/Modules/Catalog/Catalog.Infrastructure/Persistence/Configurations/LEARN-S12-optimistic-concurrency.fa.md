<div dir="rtl" lang="fa">

# هم‌زمانی خوش‌بینانه و قیود پایگاه داده · <span dir="ltr">S12</span>

> جلسهٔ ۱۲ از ۳۲ · هفتهٔ ۳، پایگاه داده و هم‌زمانی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) · [جلسه بعد](../../../../Booking/Booking.Infrastructure/LEARN-S13-idempotency-fingerprint.fa.md)

## مسئلهٔ این جلسه

اگر دو نفر نسخه‌ای یکسان از یک سالن را بخوانند و هر کدام تغییری بدهند، ذخیرهٔ دومی ممکن است تغییر اولی را پاک کند. در این جلسه یاد می‌گیری <span dir="ltr">EF Core</span> چگونه این وضعیت را تشخیص می‌دهد و چرا برای صندلی‌های پررقابت از راه دیگری استفاده شده است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../../Booking/Booking.Infrastructure/LEARN-S11-booking-atomicity-expiry.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`.IsConcurrencyToken()`</span>
2. <span dir="ltr">[Auditorium.cs](../../../Catalog.Domain/Auditoriums/Auditorium.cs)</span>
3. <span dir="ltr">[SeatConfiguration.cs](SeatConfiguration.cs)</span>
4. <span dir="ltr">[BookingDbContext.cs](../../../../Booking/Booking.Infrastructure/BookingDbContext.cs)</span>
5. <span dir="ltr">[CatalogDbContext.cs](../../CatalogDbContext.cs)</span>

## سازوکار و دلیل انتخاب

در نگاشت سالن، <span dir="ltr">`Revision`</span> نشانهٔ هم‌زمانی است. <span dir="ltr">EF Core</span> نسخه‌ای را که هنگام خواندن دیده در شرط به‌روزرسانی می‌گذارد. اگر نویسندهٔ دیگری نسخه را عوض کرده باشد، به‌روزرسانی دوم ردیفی پیدا نمی‌کند و خطای هم‌زمانی رخ می‌دهد. برای تلاش دوباره، باید سالن را با نسخهٔ جدید بخوانی و اعتبار تغییر را دوباره بسنجی.

در <span dir="ltr">Catalog</span> فرض می‌شود تعارض آن‌قدر رایج نیست که از ابتدا همهٔ عملیات را منتظر قفل بگذاریم. <span dir="ltr">Booking</span> برای صندلی پرتقاضا از قفل ردیف و به‌روزرسانی شرطی استفاده می‌کند. در آن شرایط، اجرای دوبارهٔ چندبارهٔ کل مسیر می‌تواند به رقابت هزینهٔ بیشتری اضافه کند.

قید یکتا، قید بررسی مقدار و کلید خارجی همچنان مهم‌اند و نویسنده‌ای را هم که <span dir="ltr">EF Core</span> را دور زده محدود می‌کنند. در مقابل، <span dir="ltr">`AsNoTracking`</span> صرفاً هزینهٔ نگهداری تغییراتِ یک خواندن را کم می‌کند. سطح جداسازی و قفل همچنان بر اساس عملیات و تراکنش تعیین می‌شوند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> در نسخهٔ پایه است (خط‌های ۴۹–۶۰). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

در دو <span dir="ltr">`DbContext`</span> جدا یک سالن را بخوان، دو تغییر معتبر متفاوت بده و ابتدا یکی را ذخیره کن. سپس رفتار ذخیرهٔ دوم را با تست پروژه تطبیق بده و داده را از نو بخوان.

**نتیجهٔ مورد انتظار**

ذخیره با نسخهٔ قدیمی باید تعارض بگیرد و تغییر اول باقی بماند. توضیح بده برای تلاش دوباره کدام بخش از تصمیم قبلی نیاز به بازبینی دارد.

### تست‌های مرتبط

- <span dir="ltr">[AuditoriumConcurrencyTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumConcurrencyTests.cs)</span>
- <span dir="ltr">[AuditoriumLayoutChangeTrackingTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumLayoutChangeTrackingTests.cs)</span>
- <span dir="ltr">[AuditoriumRevisionTests.cs](../../../../../../tests/CinemaTicket.UnitTests/Catalog/AuditoriumRevisionTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~AuditoriumConcurrencyTests|FullyQualifiedName~AuditoriumLayoutChangeTrackingTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AuditoriumRevisionTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

تفاوت <span dir="ltr">`LayoutVersion`</span> و <span dir="ltr">`Revision`</span> در یک تغییر سالن چیست؟

<details>
<summary>پاسخ پیشنهادی</summary>

اولی می‌گوید نسخهٔ چیدمان معنایی سالن تغییر کرده است. دومی برای تشخیص نویسنده‌ای است که داده را با نسخه‌ای قدیمی ذخیره می‌کند. تغییر مرتبط با هم‌زمانی لزوماً تغییر چیدمان نیست.

</details>

## حدود این مثال

قیدهای مدل را با مهاجرت و طرح‌وارهٔ واقعی مقایسه کن. نتیجهٔ موفق ساخت به‌تنهایی وضعیت پایگاه داده را نشان نمی‌دهد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
