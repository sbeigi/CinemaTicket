<div dir="rtl" lang="fa">

# قواعد چیدمان سالن و مرز <span dir="ltr">Aggregate</span> · <span dir="ltr">S02</span>

> جلسهٔ ۲ از ۳۲ · هفتهٔ ۱، معماری و مدل دامنه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../../LEARNING.fa.md) · [جلسه قبل](../../../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) · [جلسه بعد](../../../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/LEARN-S03-entity-value-object-typed-id.fa.md)

## مسئلهٔ این جلسه

فرض کن مدیر سالن می‌خواهد پس از فعال‌شدن آن، چند صندلی را جابه‌جا کند. آیا تغییر مستقیم فهرست صندلی‌ها کافی است؟ این درس نشان می‌دهد چگونه مدل دامنه همهٔ تغییرات مرتبط را از یک نقطه عبور می‌دهد و از اعتبار چیدمان محافظت می‌کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../../../tests/CinemaTicket.ArchitectureTests/LEARN-S01-bounded-context.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[Auditorium.cs](Auditorium.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public AuditoriumOutcome ConfigureLayout`</span>
2. <span dir="ltr">[Cinema.cs](../Cinemas/Cinema.cs)</span>
3. <span dir="ltr">[Movie.cs](../Movies/Movie.cs)</span>
4. <span dir="ltr">[AggregateRoot.cs](../../../../BuildingBlocks/CinemaTicket.SharedKernel/Domain/AggregateRoot.cs)</span>
5. <span dir="ltr">[ADR-0005-catalog-aggregate-boundaries.md](../../../../../docs/adr/ADR-0005-catalog-aggregate-boundaries.md)</span>

## سازوکار و دلیل انتخاب

خوشهٔ دامنه <span dir="ltr">(Aggregate)</span> مجموعه‌ای از اشیای مرتبط است که قواعد سازگاری‌شان یکجا اعمال می‌شود. ریشهٔ این خوشه <span dir="ltr">`Auditorium`</span> است. کد درخواست‌کننده چیدمان را از طریق <span dir="ltr">`ConfigureLayout`</span> تغییر می‌دهد. این متد باید اعتبار شماره و جایگاه صندلی‌ها را بررسی کند و در بازآرایی، هویت صندلی‌های باقی‌مانده را حفظ کند. سالن ابتدا غیرفعال است و تغییر ساختاری سالن فعال رد می‌شود.

در کد، اعتبارسنجیِ ورودی را از تشخیص تغییر واقعی چیدمان جدا کن. ارسال دوبارهٔ همان چیدمان نباید <span dir="ltr">`LayoutVersion`</span> را بالا ببرد. سپس <span dir="ltr">`Activate`</span> و <span dir="ltr">`Deactivate`</span> را بخوان تا ببینی تغییر وضعیت چگونه روی عملیات بعدی اثر می‌گذارد. <span dir="ltr">Cinema</span> و <span dir="ltr">Movie</span> قواعد مستقل دارند و بزرگ‌تر کردن این خوشه، دامنهٔ رقابت بر سر داده را بی‌دلیل گسترش می‌دهد.

مدل دامنه می‌تواند وضعیت نامعتبر یک نمونهٔ در حافظه را رد کند. وقتی دو درخواست، سالن را در دو <span dir="ltr">`DbContext`</span> جدا می‌خوانند، امکان تغییر هم‌زمان همچنان وجود دارد. جلسهٔ مربوط به هم‌زمانی خوش‌بینانه نشان می‌دهد نسخهٔ داده و قیود پایگاه داده چگونه این فاصله را پوشش می‌دهند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[Auditorium.cs](Auditorium.cs)</span> در نسخهٔ پایه است (خط‌های ۷۴–۸۵). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

برای تغییر ساختاری سالن فعال و ارسال دوبارهٔ چیدمان یکسان، دو سناریوی مستقل بساز. پیش از اجرا، نتیجهٔ متد، نسخهٔ چیدمان و وضعیت صندلی‌ها را بنویس و پس از اجرا آن‌ها را با دادهٔ واقعی مقایسه کن.

**نتیجهٔ مورد انتظار**

در عملیات ردشده، وضعیت و صندلی‌ها باید ثابت بمانند. در عملیات بی‌اثر، <span dir="ltr">`LayoutVersion`</span> باید همان مقدار قبلی را داشته باشد.

### تست‌های مرتبط

- <span dir="ltr">[AggregateTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/AggregateTests.cs)</span>
- <span dir="ltr">[LayoutRegressionTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/LayoutRegressionTests.cs)</span>
- <span dir="ltr">[AcceptanceGapTests.cs](../../../../../tests/CinemaTicket.UnitTests/Catalog/AcceptanceGapTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~AggregateTests|FullyQualifiedName~LayoutRegressionTests|FullyQualifiedName~AcceptanceGapTests"
```

</div>

## پرسش برای سنجش فهم

چرا <span dir="ltr">`Seat`</span> ریشهٔ یک خوشهٔ مستقل نیست؟

<details>
<summary>پاسخ پیشنهادی</summary>

اعتبار یک صندلی به کل چیدمان سالن وابسته است. برای نمونه، بررسی تکراری نبودن شماره به صندلی‌های دیگر هم نیاز دارد. <span dir="ltr">`Auditorium`</span> این تغییرهای مرتبط را یکجا کنترل می‌کند.

</details>

## حدود این مثال

<span dir="ltr">Catalog</span> عمداً بر چند قاعدهٔ نمایندهٔ دامنه تمرکز دارد. مدیریت همهٔ امکانات سالن یا ساخت یک سامانهٔ کامل مدیریت سینما در محدودهٔ این مدل نیست.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
