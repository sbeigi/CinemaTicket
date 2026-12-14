<div dir="rtl" lang="fa">

# <span dir="ltr">S02</span> | <span dir="ltr">Aggregate</span> و <span dir="ltr">Invariant</span>های سالن

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 02 از ۳۲ | هفته 1 — معماری و <span dir="ltr">DDD</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) · [جلسه بعد](../../../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Aggregate</span> و <span dir="ltr">Invariant</span>های سالن» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S01](../../../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[Auditorium.cs](Auditorium.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public AuditoriumOutcome ConfigureLayout`</span>
2. <span dir="ltr">[Cinema.cs](../Cinemas/Cinema.cs)</span>
3. <span dir="ltr">[Movie.cs](../Movies/Movie.cs)</span>
4. <span dir="ltr">[AggregateRoot.cs](../../../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/AggregateRoot.cs)</span>
5. <span dir="ltr">[ADR-0005-catalog-aggregate-boundaries.md](../../../../../docs/adr/ADR-0005-catalog-aggregate-boundaries.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Aggregate</span> مرز <span dir="ltr">consistency</span> است. <span dir="ltr">`Auditorium`</span> مالک مجموعه <span dir="ltr">`Seat`</span> است و تغییر <span dir="ltr">Layout</span> از متد کنترل‌شده انجام می‌شود؛ <span dir="ltr">`Seat`</span> <span dir="ltr">API</span> عمومی تغییر آزاد ندارد. ساخت سالن ابتدا غیرفعال است و تغییر ساختاری سالن فعال پذیرفته نمی‌شود. شماره و موقعیت صندلی و هویت صندلی‌های باقی‌مانده باید در بازآرایی معتبر بمانند.

<span dir="ltr">`ConfigureLayout`</span> را از اعتبارسنجی ورودی تا تشخیص تغییر واقعی و افزایش نسخه بخوان. تغییر بدون اثر با تغییر ساختاری یکسان نیست. <span dir="ltr">`Activate`</span> و <span dir="ltr">`Deactivate`</span> قواعد <span dir="ltr">lifecycle</span> را تکمیل می‌کنند. <span dir="ltr">`Cinema`</span> و <span dir="ltr">`Movie`</span> <span dir="ltr">aggregate</span>های جدا هستند؛ قرار دادن همه سالن‌ها زیر یک <span dir="ltr">Aggregate</span> بزرگ تراکنش و <span dir="ltr">contention</span> را بی‌جهت افزایش می‌دهد.

<span dir="ltr">Domain invariant</span> در حافظه برای رفتار درست لازم است ولی در چند <span dir="ltr">DbContext</span> هم‌زمان کافی نیست؛ قیود و <span dir="ltr">optimistic concurrency</span> در <span dir="ltr">Infrastructure</span> لایه دوم دفاع هستند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[Auditorium.cs](Auditorium.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 74–85 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

یک تست در شاخه آموزشی بنویس: تغییر <span dir="ltr">layout</span> سالن فعال باید رد شود و نسخه و صندلی‌ها بدون تغییر بمانند. سپس <span dir="ltr">no-op layout</span> را بررسی کن. پیش از اجرا، <span dir="ltr">outcome</span> مورد انتظار را بنویس.

**معیار مشاهده/پذیرش تمرین:** در تغییر ردشده وضعیت و نسخه ثابت بمانند؛ <span dir="ltr">no-op</span> نباید <span dir="ltr">LayoutVersion</span> را زیاد کند.

### تست‌های مرجع

- <span dir="ltr">[AggregateTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/AggregateTests.cs)</span>
- <span dir="ltr">[LayoutRegressionTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/LayoutRegressionTests.cs)</span>
- <span dir="ltr">[AcceptanceGapTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/AcceptanceGapTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AggregateTests|FullyQualifiedName~LayoutRegressionTests|FullyQualifiedName~AcceptanceGapTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">Seat</span> خودش <span dir="ltr">AggregateRoot</span> نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

قواعد <span dir="ltr">layout</span> روی مجموعه صندلی‌ها اعمال می‌شوند و باید در مرز سالن کنترل شوند؛ دستکاری مستقل صندلی می‌تواند <span dir="ltr">invariant</span> مجموعه را نقض کند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

مدل <span dir="ltr">Catalog</span> عمداً <span dir="ltr">CRUD</span> تجاری کامل یا مدیریت همه امکانات سالن را پوشش نمی‌دهد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
