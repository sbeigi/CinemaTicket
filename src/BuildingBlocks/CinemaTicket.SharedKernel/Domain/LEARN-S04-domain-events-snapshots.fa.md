<div dir="rtl" lang="fa">

# <span dir="ltr">S04</span> | <span dir="ltr">Domain Event</span>، <span dir="ltr">LayoutVersion</span> و <span dir="ltr">Snapshot</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 04 از ۳۲ | هفته 1 — معماری و <span dir="ltr">DDD</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S03-entity-value-object-typed-id.fa.md) · [جلسه بعد](../../CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Domain Event</span>، <span dir="ltr">LayoutVersion</span> و <span dir="ltr">Snapshot</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S03](LEARN-S03-entity-value-object-typed-id.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[AggregateRoot.cs](AggregateRoot.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public IReadOnlyCollection`</span>
2. <span dir="ltr">[Auditorium.cs](../../../Modules/Catalog/Catalog.Domain/Auditoriums/Auditorium.cs)</span>
3. <span dir="ltr">[Screening.cs](../../../Modules/Scheduling/Scheduling.Domain/Screening.cs)</span>
4. <span dir="ltr">[Screenings.cs](../../../Modules/Scheduling/Scheduling.Application/Screenings.cs)</span>
5. <span dir="ltr">[ScreeningCreatedV1.cs](../../../Modules/Scheduling/Scheduling.Contracts/ScreeningCreatedV1.cs)</span>
6. <span dir="ltr">[Registration.cs](../../../Modules/Scheduling/Scheduling.Infrastructure/Registration.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Domain Event</span> بیان رخداد داخل مدل است. <span dir="ltr">AggregateRoot</span> رویدادهای <span dir="ltr">pending</span> را در یک مجموعه فقط‌خواندنی نگه می‌دارد؛ ثبت رویداد در حافظه به معنی انتشار <span dir="ltr">durable</span> نیست. <span dir="ltr">Integration Event</span> قراردادی نسخه‌دار برای مصرف بیرون از ماژول است و باید با منطق <span dir="ltr">persistence</span> هماهنگ شود.

<span dir="ltr">`LayoutVersion`</span> نسخه معنایی چیدمان است و <span dir="ltr">`Revision`</span> برای <span dir="ltr">concurrency aggregate</span> استفاده می‌شود. <span dir="ltr">Scheduling</span> با <span dir="ltr">`ISchedulingCatalog`</span> چیدمان معتبر را می‌خواند و صندلی‌های سانس را کپی می‌کند؛ تغییر بعدی سالن، <span dir="ltr">Snapshot</span> قبلی را بازنویسی نمی‌کند. ثبت سانس و <span dir="ltr">`ScreeningCreatedV1`</span> در <span dir="ltr">Outbox</span> مسیر قابل بازیابی دارد.

این روش با <span dir="ltr">reference</span> زنده به <span dir="ltr">Catalog</span> متفاوت است: هزینه ذخیره بیشتر دارد ولی تفسیر تاریخی سانس پایدار می‌ماند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[AggregateRoot.cs](AggregateRoot.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 13–16 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
    public IReadOnlyCollection<IDomainEvent> PendingEvents => _eventsView;
    protected void RegisterDomainEvent(IDomainEvent domainEvent) => _pendingEvents.Add(domainEvent ?? throw new ArgumentNullException(nameof(domainEvent)));
    public void ClearProcessedEvents() => _pendingEvents.Clear();
}
```

</div>

## آزمایش و تمرین عملی

تست <span dir="ltr">Scheduling</span> را برای تغییر <span dir="ltr">layout</span> پس از ایجاد سانس پیدا کن. یک سناریو با نسخه ۱ و نسخه ۲ ترسیم کن و توضیح بده <span dir="ltr">Booking</span> کدام <span dir="ltr">seat</span>ها را برای سانس قبلی می‌بیند.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">Snapshot</span> سانس قدیمی بعد از تغییر سالن همان نسخه و <span dir="ltr">seat set</span> قبلی را حفظ کند.

### تست‌های مرجع

- <span dir="ltr">[AggregateRootTests.cs](../../../../tests/CinemaTicket.UnitTests/SharedKernel/AggregateRootTests.cs)</span>
- <span dir="ltr">[AuditoriumRevisionTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/AuditoriumRevisionTests.cs)</span>
- <span dir="ltr">[SchedulingTests.cs](../../../../tests/CinemaTicket.IntegrationTests/SchedulingTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AggregateRootTests|FullyQualifiedName~AuditoriumRevisionTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~SchedulingTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">PendingEvents</span> معادل <span dir="ltr">Outbox</span> است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ اولی حافظه محلی <span dir="ltr">aggregate</span> است، دومی رکورد پایدار در تراکنش <span dir="ltr">business write</span> است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

جلوگیری از هم‌پوشانی زمانی سانس‌های یک سالن خارج از محدوده فعلی است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
