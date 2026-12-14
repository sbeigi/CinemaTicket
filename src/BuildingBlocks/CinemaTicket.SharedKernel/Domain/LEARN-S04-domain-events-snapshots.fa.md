<div dir="rtl" lang="fa">

# رویداد دامنه و ثبت چیدمان یک سانس · <span dir="ltr">S04</span>

> جلسهٔ ۴ از ۳۲ · هفتهٔ ۱، معماری و مدل دامنه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S03-entity-value-object-typed-id.fa.md) · [جلسه بعد](../../CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)

## مسئلهٔ این جلسه

سالن امروز چیدمانی دارد که برای سانس فردا ثبت می‌شود. اگر بعدازظهر چیدمان سالن تغییر کند، سانس فردا باید با کدام صندلی‌ها ادامه پیدا کند؟ برای پاسخ، فرق میان تغییر ثبت‌شده در مدل، پیام قابل ارسال و تصویر ثابت چیدمان را بررسی می‌کنیم.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S03-entity-value-object-typed-id.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[AggregateRoot.cs](AggregateRoot.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public IReadOnlyCollection`</span>
2. <span dir="ltr">[Auditorium.cs](../../../Modules/Catalog/Catalog.Domain/Auditoriums/Auditorium.cs)</span>
3. <span dir="ltr">[Screening.cs](../../../Modules/Scheduling/Scheduling.Domain/Screening.cs)</span>
4. <span dir="ltr">[Screenings.cs](../../../Modules/Scheduling/Scheduling.Application/Screenings.cs)</span>
5. <span dir="ltr">[ScreeningCreatedV1.cs](../../../Modules/Scheduling/Scheduling.Contracts/ScreeningCreatedV1.cs)</span>
6. <span dir="ltr">[Registration.cs](../../../Modules/Scheduling/Scheduling.Infrastructure/Registration.cs)</span>

## سازوکار و دلیل انتخاب

رویداد دامنه خبر می‌دهد که در مدل اتفاقی افتاده است. <span dir="ltr">`AggregateRoot`</span> رویدادهای ثبت‌شده در حافظه را برای خواندن در اختیار می‌گذارد. آن مجموعه به‌خودی‌خود صف پیام پایدار نیست. رویداد یکپارچه‌سازی قراردادی نسخه‌دار برای بیرون ماژول است و ثبت پایدارش باید با ذخیرهٔ دادهٔ مربوط هماهنگ باشد.

هنگام ایجاد سانس، <span dir="ltr">Scheduling</span> چیدمان معتبر را از طریق <span dir="ltr">`ISchedulingCatalog`</span> می‌خواند و صندلی‌ها را برای همان سانس ذخیره می‌کند. به این تصویر ثابت، <span dir="ltr">Snapshot</span> می‌گوییم. <span dir="ltr">`LayoutVersion`</span> نسخهٔ معنایی چیدمان را نشان می‌دهد و <span dir="ltr">`Revision`</span> برای تشخیص تغییر هم‌زمان به کار می‌رود. ثبت سانس و پیام <span dir="ltr">`ScreeningCreatedV1`</span> در <span dir="ltr">Outbox</span> باعث می‌شود انتشار پیام بعد از اختلال هم قابل پیگیری باشد.

نگهداری یک کپی برای هر سانس فضای بیشتری می‌خواهد. در عوض، برای تفسیر بلیت‌ها و رزروهای قدیمی به چیدمان فعلی سالن وابسته نمی‌مانیم. هنگام خواندن کد، دنبال لحظه‌ای بگرد که چیدمان از یک دادهٔ قابل تغییر در <span dir="ltr">Catalog</span> به بخشی از دادهٔ تثبیت‌شدهٔ سانس تبدیل می‌شود.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[AggregateRoot.cs](AggregateRoot.cs)</span> در نسخهٔ پایه است (خط‌های ۱۳–۱۶). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
    public IReadOnlyCollection<IDomainEvent> PendingEvents => _eventsView;
    protected void RegisterDomainEvent(IDomainEvent domainEvent) => _pendingEvents.Add(domainEvent ?? throw new ArgumentNullException(nameof(domainEvent)));
    public void ClearProcessedEvents() => _pendingEvents.Clear();
}
```

</div>

## تمرین و روش سنجش

در تست <span dir="ltr">Scheduling</span> سناریوی تغییر چیدمان پس از ساخت سانس را پیدا کن. برای نسخه‌های ۱ و ۲ یک جدول کوچک بکش و مشخص کن سانس قدیمی و سانس جدید هرکدام از کدام مجموعه صندلی استفاده می‌کنند.

**نتیجهٔ مورد انتظار**

پس از تغییر چیدمان سالن، نسخه و مجموعهٔ صندلی‌های سانس قبلی باید ثابت بماند. مسیر انتقال همین مجموعه به <span dir="ltr">Booking</span> را هم مشخص کن.

### تست‌های مرتبط

- <span dir="ltr">[AggregateRootTests.cs](../../../../tests/CinemaTicket.UnitTests/SharedKernel/AggregateRootTests.cs)</span>
- <span dir="ltr">[AuditoriumRevisionTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/AuditoriumRevisionTests.cs)</span>
- <span dir="ltr">[SchedulingTests.cs](../../../../tests/CinemaTicket.IntegrationTests/SchedulingTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AggregateRootTests|FullyQualifiedName~AuditoriumRevisionTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~SchedulingTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

اگر برنامه پس از افزودن رویداد به <span dir="ltr">`PendingEvents`</span> متوقف شود، از کجا می‌فهمیم چه پیامی باید منتشر شود؟

<details>
<summary>پاسخ پیشنهادی</summary>

مجموعهٔ رویدادهای در حافظه با توقف برنامه از دست می‌رود. در مسیرهایی که <span dir="ltr">Outbox</span> دارند، رکورد ثبت‌شدهٔ پیام در پایگاه داده مرجع بازیابی است و منتشرکننده پس از شروع مجدد آن را پیدا می‌کند.

</details>

## حدود این مثال

ثابت‌ماندن چیدمان یک سانس مسئلهٔ رزرو زمانی سالن را حل نمی‌کند. جلوگیری از هم‌پوشانی سانس‌ها در محدودهٔ فعلی پروژه قرار ندارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
