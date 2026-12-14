<div dir="rtl" lang="fa">

# زمینهٔ محدود و مرز ماژول‌ها · <span dir="ltr">S01</span>

> جلسهٔ ۱ از ۳۲ · هفتهٔ ۱، معماری و مدل دامنه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) · [جلسه بعد](../../src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)

## مسئلهٔ این جلسه

واژهٔ «صندلی» برای مدیر سالن و سامانهٔ رزرو یک معنی ندارد. در این درس یاد می‌گیری این تفاوت را به مرز مدل تبدیل کنی و با کمک تست‌های معماری ببینی کدام بخش آن مرز واقعاً قابل بررسی است.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[DependencyRulesTests.cs](DependencyRulesTests.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`class DependencyRulesTests`</span>
2. <span dir="ltr">[CompiledDependencyTests.cs](CompiledDependencyTests.cs)</span>
3. <span dir="ltr">[ADR-0001-modular-monolith.md](../../docs/adr/ADR-0001-modular-monolith.md)</span>
4. <span dir="ltr">[SchedulingCatalog.cs](../../src/Modules/Catalog/Catalog.Contracts/SchedulingCatalog.cs)</span>
5. <span dir="ltr">[ReservationConfirmation.cs](../../src/Modules/Booking/Booking.Contracts/ReservationConfirmation.cs)</span>
6. <span dir="ltr">[ARCHITECTURE.md](../../docs/ARCHITECTURE.md)</span>

## سازوکار و دلیل انتخاب

زمینهٔ محدود <span dir="ltr">(Bounded Context)</span> محدوده‌ای است که در آن یک مدل و واژگانش معنای مشترک دارند. صندلی در <span dir="ltr">Catalog</span> جزئی از چیدمان فیزیکی سالن است. <span dir="ltr">Scheduling</span> تصویری از آن چیدمان را برای یک سانس ثبت می‌کند. <span dir="ltr">Booking</span> همان صندلی را از دید موجودی می‌بیند و باید بداند آزاد است یا به یک رزرو تعلق دارد. اگر هر سه مدل را در یک کلاس جمع کنیم، قواعدی که فقط به یکی از آن‌ها تعلق دارند به دو بخش دیگر هم سرایت می‌کنند.

از <span dir="ltr">`DependencyRulesTests.cs`</span> شروع کن و قواعد ارجاع پروژه‌ها را بخوان. سپس با <span dir="ltr">`CompiledDependencyTests.cs`</span> مقایسه کن تا فرق میان وابستگی تعریف‌شده در فایل پروژه و وابستگی دیده‌شده در اسمبلی را بفهمی. ماژول‌ها از قراردادهای عمومی هم استفاده می‌کنند و میزبان، پیاده‌سازی‌ها را در نقطهٔ ترکیب به هم وصل می‌کند.

جداسازی مالکیت داده با وجود یک <span dir="ltr">PostgreSQL</span> مشترک هم اهمیت دارد. طرح‌واره و تاریخچهٔ مهاجرت مستقل، مسئولیت هر جدول را روشن می‌کند. جدا کردن هر ماژول به یک سرویس شبکه‌ای، هزینهٔ استقرار و هماهنگی تازه‌ای ایجاد می‌کند. در این پروژه، مرزهای مدل را می‌توان در یک واحد استقرار تمرین کرد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[DependencyRulesTests.cs](DependencyRulesTests.cs)</span> در نسخهٔ پایه است (خط‌های ۶–۱۷). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
public sealed class DependencyRulesTests
{
    [Fact]
    public void Project_references_follow_the_approved_dependency_direction()
    {
        var root = FindRoot();
        var projects = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        var edges = projects.SelectMany(project => ProjectReferences(project).Select(reference =>
                (From: RelativeProjectPath(root, project), To: RelativeProjectPath(root, Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, reference))))))
            .ToHashSet();

        var allowed = new HashSet<(string From, string To)>
```

</div>

## تمرین و روش سنجش

در شاخهٔ آموزشی، یک ارجاع ممنوع از <span dir="ltr">Domain</span> به <span dir="ltr">Infrastructure</span> اضافه کن و ساخت یا تست معماری را اجرا کن. محل خطا را پیدا کن، تغییر آزمایشی را برگردان و یک نمونهٔ مجاز از ارتباط با <span dir="ltr">Contracts</span> را کنار آن رسم کن.

**نتیجهٔ مورد انتظار**

با اشاره به فایل پروژه یا اسمبلی توضیح بده چه وابستگی‌ای رد شد. سپس نشان بده ارتباط مجاز از کدام قرارداد می‌گذرد.

### تست‌های مرتبط

- <span dir="ltr">[DependencyRulesTests.cs](DependencyRulesTests.cs)</span>
- <span dir="ltr">[CompiledDependencyTests.cs](CompiledDependencyTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --filter "FullyQualifiedName~DependencyRulesTests|FullyQualifiedName~CompiledDependencyTests"
```

</div>

## پرسش برای سنجش فهم

آیا جدا بودن طرح‌واره برای استقلال دو ماژول کافی است؟

<details>
<summary>پاسخ پیشنهادی</summary>

مالکیت جدول‌ها را روشن می‌کند، اما کافی نیست. ماژول می‌تواند از طریق <span dir="ltr">SQL</span> خام به جدول همسایه وابسته شود یا قراردادش را به جزئیات داخلی او گره بزند. ارجاع کد، مسیر داده و قرارداد را کنار هم بررسی کن.

</details>

## حدود این مثال

تست‌های معماری فقط وابستگی‌هایی را بررسی می‌کنند که برایشان قاعده تعریف شده است. برای کشف وابستگی معنایی یا خواندن جدول ماژول دیگر با <span dir="ltr">SQL</span> خام، مسیر واقعی داده را هم بررسی کن.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
