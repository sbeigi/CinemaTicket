# S04 | Domain Event، LayoutVersion و Snapshot

> دوره CinemaTicket — جلسه 04 از ۳۲ | هفته 1 — معماری و DDD | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S03-entity-value-object-typed-id.fa.md) · [جلسه بعد](../../CinemaTicket.Application/Cqrs/LEARN-S05-cqrs-dispatcher.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Domain Event، LayoutVersion و Snapshot» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S03](LEARN-S03-entity-value-object-typed-id.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [AggregateRoot.cs](AggregateRoot.cs) — عبارت جست‌وجو: `public IReadOnlyCollection`
2. [Auditorium.cs](../../../Modules/Catalog/Catalog.Domain/Auditoriums/Auditorium.cs)
3. [Screening.cs](../../../Modules/Scheduling/Scheduling.Domain/Screening.cs)
4. [Screenings.cs](../../../Modules/Scheduling/Scheduling.Application/Screenings.cs)
5. [ScreeningCreatedV1.cs](../../../Modules/Scheduling/Scheduling.Contracts/ScreeningCreatedV1.cs)
6. [Registration.cs](../../../Modules/Scheduling/Scheduling.Infrastructure/Registration.cs)

## تحلیل پیاده‌سازی و Trade-off

Domain Event بیان رخداد داخل مدل است. AggregateRoot رویدادهای pending را در یک مجموعه فقط‌خواندنی نگه می‌دارد؛ ثبت رویداد در حافظه به معنی انتشار durable نیست. Integration Event قراردادی نسخه‌دار برای مصرف بیرون از ماژول است و باید با منطق persistence هماهنگ شود.

`LayoutVersion` نسخه معنایی چیدمان است و `Revision` برای concurrency aggregate استفاده می‌شود. Scheduling با `ISchedulingCatalog` چیدمان معتبر را می‌خواند و صندلی‌های سانس را کپی می‌کند؛ تغییر بعدی سالن، Snapshot قبلی را بازنویسی نمی‌کند. ثبت سانس و `ScreeningCreatedV1` در Outbox مسیر قابل بازیابی دارد.

این روش با reference زنده به Catalog متفاوت است: هزینه ذخیره بیشتر دارد ولی تفسیر تاریخی سانس پایدار می‌ماند.

## قطعه‌ای از سورس

گزیده واقعی از [AggregateRoot.cs](AggregateRoot.cs) در ZIP مبنا؛ شماره خطوط 13–16 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
    public IReadOnlyCollection<IDomainEvent> PendingEvents => _eventsView;
    protected void RegisterDomainEvent(IDomainEvent domainEvent) => _pendingEvents.Add(domainEvent ?? throw new ArgumentNullException(nameof(domainEvent)));
    public void ClearProcessedEvents() => _pendingEvents.Clear();
}
```

## آزمایش و تمرین عملی

تست Scheduling را برای تغییر layout پس از ایجاد سانس پیدا کن. یک سناریو با نسخه ۱ و نسخه ۲ ترسیم کن و توضیح بده Booking کدام seatها را برای سانس قبلی می‌بیند.

**معیار مشاهده/پذیرش تمرین:** Snapshot سانس قدیمی بعد از تغییر سالن همان نسخه و seat set قبلی را حفظ کند.

### تست‌های مرجع

- [AggregateRootTests.cs](../../../../tests/CinemaTicket.UnitTests/SharedKernel/AggregateRootTests.cs)
- [AuditoriumRevisionTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/AuditoriumRevisionTests.cs)
- [SchedulingTests.cs](../../../../tests/CinemaTicket.IntegrationTests/SchedulingTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AggregateRootTests|FullyQualifiedName~AuditoriumRevisionTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~SchedulingTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا PendingEvents معادل Outbox است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ اولی حافظه محلی aggregate است، دومی رکورد پایدار در تراکنش business write است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

جلوگیری از هم‌پوشانی زمانی سانس‌های یک سالن خارج از محدوده فعلی است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
