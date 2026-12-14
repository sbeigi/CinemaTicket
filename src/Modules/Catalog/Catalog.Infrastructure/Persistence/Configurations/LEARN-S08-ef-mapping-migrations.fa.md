<div dir="rtl" lang="fa">

# <span dir="ltr">S08</span> | <span dir="ltr">EF Core Mapping</span> و <span dir="ltr">Migration</span> مستقل

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 08 از ۳۲ | هفته 2 — <span dir="ltr">Application</span> و <span dir="ltr">Persistence</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) · [جلسه بعد](../../../../Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">EF Core Mapping</span> و <span dir="ltr">Migration</span> مستقل» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S07](../../../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`builder.Property(auditorium => auditorium.Revision)`</span>
2. <span dir="ltr">[CatalogDbContext.cs](../../CatalogDbContext.cs)</span>
3. <span dir="ltr">[SeatConfiguration.cs](SeatConfiguration.cs)</span>
4. <span dir="ltr">[BookingDbContext.cs](../../../../Booking/Booking.Infrastructure/BookingDbContext.cs)</span>
5. <span dir="ltr">[PaymentsDbContext.cs](../../../../Payments/Payments.Infrastructure/PaymentsDbContext.cs)</span>
6. <span dir="ltr">[Development-Database.md](../../../../../../docs/Development-Database.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">EF Core</span> مدل دامنه را به <span dir="ltr">schema</span> ترجمه می‌کند. در <span dir="ltr">mapping</span> سالن، <span dir="ltr">typed ID converter</span>، <span dir="ltr">backing field</span> صندلی‌ها، <span dir="ltr">constraint</span> وضعیت، <span dir="ltr">index</span> یکتا و <span dir="ltr">concurrency token</span> صریح‌اند. <span dir="ltr">`LayoutVersion`</span> و <span dir="ltr">`Revision`</span> هر دو ستون‌اند ولی هدف متفاوت دارند. <span dir="ltr">PendingEvents</span> و ظرفیت محاسبه‌شده <span dir="ltr">mapped</span> نیستند.

هر ماژول <span dir="ltr">DbContext</span> و تاریخچه <span dir="ltr">migration</span> جدا دارد. بررسی مدل با <span dir="ltr">snapshot</span> از <span dir="ltr">drift</span> جلوگیری می‌کند؛ <span dir="ltr">`EnsureCreated`</span> جای <span dir="ltr">migration</span> تکاملی نیست. <span dir="ltr">API</span> هنگام <span dir="ltr">startup</span> دیتابیس را نمی‌سازد و <span dir="ltr">migration</span> خودکار انجام نمی‌دهد. قیود دیتابیس مکمل <span dir="ltr">domain</span> هستند، چون چند <span dir="ltr">process</span> می‌توانند هم‌زمان بنویسند.

نگاشت <span dir="ltr">convention-only</span> برای مدل ساده ممکن است کافی باشد؛ <span dir="ltr">mapping</span> صریح اینجا هزینه نگهداری دارد ولی <span dir="ltr">schema</span> و <span dir="ltr">invariant</span>ها را قابل ممیزی می‌کند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[AuditoriumConfiguration.cs](AuditoriumConfiguration.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 45–56 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

مطابق <span dir="ltr">Development-Database</span> روی دیتابیس <span dir="ltr">disposable migration</span>ها را اعمال کن. <span dir="ltr">history</span> هر <span dir="ltr">context</span> را پیدا کن؛ <span dir="ltr">`dotnet ef migrations has-pending-model-changes`</span> را با <span dir="ltr">project</span> و <span dir="ltr">startup</span> درست (نمونه <span dir="ltr">CI</span>) اجرا کن. قبل از تغییر <span dir="ltr">mapping</span>، <span dir="ltr">SQL migration</span> مورد انتظار را پیش‌بینی کن.

**معیار مشاهده/پذیرش تمرین:** هر <span dir="ltr">context migration history</span> مستقل داشته باشد و <span dir="ltr">pending model changes</span> گزارش نشود.

### تست‌های مرجع

- <span dir="ltr">[CatalogMigrationTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/CatalogMigrationTests.cs)</span>
- <span dir="ltr">[AuditoriumPersistenceTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumPersistenceTests.cs)</span>
- <span dir="ltr">[CinemaMovieMappingTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/CinemaMovieMappingTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~CatalogMigrationTests|FullyQualifiedName~AuditoriumPersistenceTests|FullyQualifiedName~CinemaMovieMappingTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** <span dir="ltr">ValueGeneratedNever</span> چه معنایی دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

کلید توسط <span dir="ltr">application</span> تعیین شده و <span dir="ltr">EF</span> نباید آن را به تولید خودکار دیتابیس واگذار کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هیچ <span dir="ltr">migration</span> یا <span dir="ltr">reset</span> را روی دیتابیس توسعه یا واقعی برای تمرین اجرا نکن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
