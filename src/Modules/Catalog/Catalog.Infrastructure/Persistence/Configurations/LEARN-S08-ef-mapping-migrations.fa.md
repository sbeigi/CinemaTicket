# S08 | EF Core Mapping و Migration مستقل

> دوره CinemaTicket — جلسه 08 از ۳۲ | هفته 2 — Application و Persistence | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md) · [جلسه بعد](../../../../Booking/Booking.Infrastructure/LEARN-S09-mvcc-isolation.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «EF Core Mapping و Migration مستقل» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S07](../../../../../BuildingBlocks/CinemaTicket.Application/LEARN-S07-di-scope-http.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [AuditoriumConfiguration.cs](AuditoriumConfiguration.cs) — عبارت جست‌وجو: `builder.Property(auditorium => auditorium.Revision)`
2. [CatalogDbContext.cs](../../CatalogDbContext.cs)
3. [SeatConfiguration.cs](SeatConfiguration.cs)
4. [BookingDbContext.cs](../../../../Booking/Booking.Infrastructure/BookingDbContext.cs)
5. [PaymentsDbContext.cs](../../../../Payments/Payments.Infrastructure/PaymentsDbContext.cs)
6. [Development-Database.md](../../../../../../docs/Development-Database.md)

## تحلیل پیاده‌سازی و Trade-off

EF Core مدل دامنه را به schema ترجمه می‌کند. در mapping سالن، typed ID converter، backing field صندلی‌ها، constraint وضعیت، index یکتا و concurrency token صریح‌اند. `LayoutVersion` و `Revision` هر دو ستون‌اند ولی هدف متفاوت دارند. PendingEvents و ظرفیت محاسبه‌شده mapped نیستند.

هر ماژول DbContext و تاریخچه migration جدا دارد. بررسی مدل با snapshot از drift جلوگیری می‌کند؛ `EnsureCreated` جای migration تکاملی نیست. API هنگام startup دیتابیس را نمی‌سازد و migration خودکار انجام نمی‌دهد. قیود دیتابیس مکمل domain هستند، چون چند process می‌توانند هم‌زمان بنویسند.

نگاشت convention-only برای مدل ساده ممکن است کافی باشد؛ mapping صریح اینجا هزینه نگهداری دارد ولی schema و invariantها را قابل ممیزی می‌کند.

## قطعه‌ای از سورس

گزیده واقعی از [AuditoriumConfiguration.cs](AuditoriumConfiguration.cs) در ZIP مبنا؛ شماره خطوط 45–56 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

مطابق Development-Database روی دیتابیس disposable migrationها را اعمال کن. history هر context را پیدا کن؛ `dotnet ef migrations has-pending-model-changes` را با project و startup درست (نمونه CI) اجرا کن. قبل از تغییر mapping، SQL migration مورد انتظار را پیش‌بینی کن.

**معیار مشاهده/پذیرش تمرین:** هر context migration history مستقل داشته باشد و pending model changes گزارش نشود.

### تست‌های مرجع

- [CatalogMigrationTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/CatalogMigrationTests.cs)
- [AuditoriumPersistenceTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/AuditoriumPersistenceTests.cs)
- [CinemaMovieMappingTests.cs](../../../../../../tests/CinemaTicket.IntegrationTests/CinemaMovieMappingTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~CatalogMigrationTests|FullyQualifiedName~AuditoriumPersistenceTests|FullyQualifiedName~CinemaMovieMappingTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** ValueGeneratedNever چه معنایی دارد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

کلید توسط application تعیین شده و EF نباید آن را به تولید خودکار دیتابیس واگذار کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هیچ migration یا reset را روی دیتابیس توسعه یا واقعی برای تمرین اجرا نکن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
