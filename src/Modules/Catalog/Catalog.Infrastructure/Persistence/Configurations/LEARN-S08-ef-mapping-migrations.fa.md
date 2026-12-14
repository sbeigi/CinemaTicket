<div dir="rtl" lang="fa">

# نگاشت مدل دامنه و تکامل پایگاه داده با <span dir="ltr">EF Core</span> · <span dir="ltr">S08</span>

> جلسهٔ ۸ از ۳۲ · هفتهٔ ۲، لایهٔ کاربرد و ذخیره‌سازی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) · [جلسه بعد](../../../../Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)

## مسئلهٔ این جلسه

وقتی یک سالن را ذخیره می‌کنی، بعضی ویژگی‌هایش به ستون تبدیل می‌شوند و بعضی فقط در مدل دامنه معنا دارند. در این درس از روی نگاشت <span dir="ltr">EF Core</span> تشخیص می‌دهی پایگاه داده چه می‌داند و پس از تغییر مدل، چطور جدول‌ها به‌روزرسانی می‌شوند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`builder.Property(auditorium => auditorium.Revision)`</span>
2. <span dir="ltr">[CatalogDbContext.cs](../../CatalogDbContext.cs)</span>
3. <span dir="ltr">[SeatConfiguration.cs](SeatConfiguration.cs)</span>
4. <span dir="ltr">[BookingDbContext.cs](../../../../Booking/Booking.Infrastructure/BookingDbContext.cs)</span>
5. <span dir="ltr">[PaymentsDbContext.cs](../../../../Payments/Payments.Infrastructure/PaymentsDbContext.cs)</span>
6. <span dir="ltr">[Development-Database.md](../../../../../../docs/Development-Database.md)</span>

## سازوکار و دلیل انتخاب

در <span dir="ltr">`AuditoriumConfiguration.cs`</span> مبدل شناسهٔ نوع‌دار، فیلد داخلی فهرست صندلی‌ها، قید وضعیت، ایندکس یکتا و نشانهٔ هم‌زمانی را پیدا کن. <span dir="ltr">`LayoutVersion`</span> و <span dir="ltr">`Revision`</span> هر دو ذخیره می‌شوند اما دو پرسش متفاوت را پاسخ می‌دهند، یکی دربارهٔ تغییر چیدمان و دیگری دربارهٔ تغییر داده از زمان خواندن. ظرفیت محاسبه‌شده و رویدادهای در انتظار انتشار، بخشی از نگاشت جدول سالن نیستند.

هر ماژول <span dir="ltr">`DbContext`</span> و تاریخچهٔ مهاجرت خودش را دارد. مهاجرت، تغییر نسخه‌دار ساختار موجود است. فایل تصویر مدل <span dir="ltr">(Model Snapshot)</span> نسخه‌ای را که آخرین مهاجرت بر اساس آن ساخته شده ثبت می‌کند. مقایسهٔ آن با مدل جاری کمک می‌کند تغییری را پیدا کنی که هنوز مهاجرتی برایش نوشته نشده است.

وقتی بیش از یک فرایند داده می‌نویسد، قیود پایگاه داده بخش مهمی از حفاظت قواعد هستند. نگاشت صریح هزینهٔ نگهداری دارد اما به بازبین نشان می‌دهد کدام قاعده در کد مدل و کدام در ساختار پایگاه داده اعمال می‌شود.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> در نسخهٔ پایه است (خط‌های ۴۵–۵۶). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
builder.Property(auditorium => auditorium.Revision)
    .HasColumnName("revision")
    .HasColumnType("bigint")
    .IsRequired()
    .IsConcurrencyToken()
    .ValueGeneratedNever();

builder.HasIndex(auditorium => new { auditorium.CinemaId, auditorium.Name })
    .IsUnique()
    .HasDatabaseName("ux_auditoriums_cinema_id_name");

builder.HasOne<Cinema>()
```

</div>

## تمرین و روش سنجش

طبق راهنمای دیتابیس، مهاجرت‌ها را در یک پایگاه دادهٔ آزمایشی جدا اعمال کن. تاریخچهٔ هر ماژول را پیدا کن و با نمونهٔ <span dir="ltr">CI</span>، بررسی تغییر ثبت‌نشدهٔ مدل را اجرا کن. پیش از هر تغییر فرضی در نگاشت، اثر مورد انتظارش بر طرح‌واره را بنویس.

**نتیجهٔ مورد انتظار**

تاریخچهٔ ماژول‌ها باید مستقل باشد و روی نسخهٔ هماهنگ، بررسی مدل نباید تغییرِ بدون مهاجرت گزارش کند.

### تست‌های مرتبط

- <span dir="ltr">[CatalogMigrationTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/CatalogMigrationTests.cs)</span>
- <span dir="ltr">[AuditoriumPersistenceTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumPersistenceTests.cs)</span>
- <span dir="ltr">[CinemaMovieMappingTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/CinemaMovieMappingTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~CatalogMigrationTests|FullyQualifiedName~AuditoriumPersistenceTests|FullyQualifiedName~CinemaMovieMappingTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

<span dir="ltr">`ValueGeneratedNever`</span> دربارهٔ تولید مقدار چه می‌گوید؟

<details>
<summary>پاسخ پیشنهادی</summary>

به <span dir="ltr">EF Core</span> می‌گوید مقدار ویژگی هنگام افزودن رکورد به‌صورت خودکار تولید نمی‌شود. بنابراین کد فراخواننده باید مقدار لازم را پیش از ذخیره در مدل قرار دهد.

</details>

## حدود این مثال

این تمرین را با دادهٔ دورریختنی انجام بده. اعمال مهاجرت در راه‌اندازی عادی <span dir="ltr">API</span> و بازنشانی پایگاه دادهٔ توسعه بخشی از تمرین نیست.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
