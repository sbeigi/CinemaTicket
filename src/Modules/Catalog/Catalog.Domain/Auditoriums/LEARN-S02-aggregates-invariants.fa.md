# S02 | Aggregate و Invariantهای سالن

> دوره CinemaTicket — جلسه 02 از ۳۲ | هفته 1 — معماری و DDD | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) · [جلسه بعد](../../../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Aggregate و Invariantهای سالن» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S01](../../../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [Auditorium.cs](Auditorium.cs) — عبارت جست‌وجو: `public AuditoriumOutcome ConfigureLayout`
2. [Cinema.cs](../Cinemas/Cinema.cs)
3. [Movie.cs](../Movies/Movie.cs)
4. [AggregateRoot.cs](../../../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/AggregateRoot.cs)
5. [ADR-0005-catalog-aggregate-boundaries.md](../../../../../docs/adr/ADR-0005-catalog-aggregate-boundaries.md)

## تحلیل پیاده‌سازی و Trade-off

Aggregate مرز consistency است. `Auditorium` مالک مجموعه `Seat` است و تغییر Layout از متد کنترل‌شده انجام می‌شود؛ `Seat` API عمومی تغییر آزاد ندارد. ساخت سالن ابتدا غیرفعال است و تغییر ساختاری سالن فعال پذیرفته نمی‌شود. شماره و موقعیت صندلی و هویت صندلی‌های باقی‌مانده باید در بازآرایی معتبر بمانند.

`ConfigureLayout` را از اعتبارسنجی ورودی تا تشخیص تغییر واقعی و افزایش نسخه بخوان. تغییر بدون اثر با تغییر ساختاری یکسان نیست. `Activate` و `Deactivate` قواعد lifecycle را تکمیل می‌کنند. `Cinema` و `Movie` aggregateهای جدا هستند؛ قرار دادن همه سالن‌ها زیر یک Aggregate بزرگ تراکنش و contention را بی‌جهت افزایش می‌دهد.

Domain invariant در حافظه برای رفتار درست لازم است ولی در چند DbContext هم‌زمان کافی نیست؛ قیود و optimistic concurrency در Infrastructure لایه دوم دفاع هستند.

## قطعه‌ای از سورس

گزیده واقعی از [Auditorium.cs](Auditorium.cs) در ZIP مبنا؛ شماره خطوط 74–85 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
public AuditoriumOutcome ConfigureLayout(IEnumerable<SeatSpecification> seats, DateTimeOffset now)
{
    ArgumentNullException.ThrowIfNull(seats);
    if (Status == AuditoriumStatus.Active) return AuditoriumOutcome.ActiveLayoutCannotChange;

    var proposed = seats.ToArray();

    var proposedIds = new HashSet<SeatId>();
    var proposedNumbers = new HashSet<SeatNumber>();
    var proposedPositions = new HashSet<(int Row, int Position)>();
    foreach (var seat in proposed)
    {
```

## آزمایش و تمرین عملی

یک تست در شاخه آموزشی بنویس: تغییر layout سالن فعال باید رد شود و نسخه و صندلی‌ها بدون تغییر بمانند. سپس no-op layout را بررسی کن. پیش از اجرا، outcome مورد انتظار را بنویس.

**معیار مشاهده/پذیرش تمرین:** در تغییر ردشده وضعیت و نسخه ثابت بمانند؛ no-op نباید LayoutVersion را زیاد کند.

### تست‌های مرجع

- [AggregateTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/AggregateTests.cs)
- [LayoutRegressionTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/LayoutRegressionTests.cs)
- [AcceptanceGapTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/AcceptanceGapTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AggregateTests|FullyQualifiedName~LayoutRegressionTests|FullyQualifiedName~AcceptanceGapTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا Seat خودش AggregateRoot نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

قواعد layout روی مجموعه صندلی‌ها اعمال می‌شوند و باید در مرز سالن کنترل شوند؛ دستکاری مستقل صندلی می‌تواند invariant مجموعه را نقض کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

مدل Catalog عمداً CRUD تجاری کامل یا مدیریت همه امکانات سالن را پوشش نمی‌دهد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
