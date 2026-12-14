<div dir="rtl" lang="fa">

# <span dir="ltr">S01</span> | <span dir="ltr">Bounded Context</span> و مرز ماژول‌ها

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 01 از ۳۲ | هفته 1 — معماری و <span dir="ltr">DDD</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) · [جلسه بعد](../../src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Bounded Context</span> و مرز ماژول‌ها» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S00](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[DependencyRulesTests.cs](DependencyRulesTests.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`class DependencyRulesTests`</span>
2. <span dir="ltr">[CompiledDependencyTests.cs](CompiledDependencyTests.cs)</span>
3. <span dir="ltr">[ADR-0001-modular-monolith.md](../../docs/adr/ADR-0001-modular-monolith.md)</span>
4. <span dir="ltr">[SchedulingCatalog.cs](../../src/Modules/Catalog/Catalog.Contracts/SchedulingCatalog.cs)</span>
5. <span dir="ltr">[ReservationConfirmation.cs](../../src/Modules/Booking/Booking.Contracts/ReservationConfirmation.cs)</span>
6. <span dir="ltr">[ARCHITECTURE.md](../../docs/ARCHITECTURE.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Bounded Context</span> مرز معنایی مدل است، نه صرفاً یک فولدر. <span dir="ltr">Seat</span> در <span dir="ltr">Catalog</span> مشخصات فیزیکی دارد، در <span dir="ltr">Scheduling</span> یک <span dir="ltr">Snapshot</span> از سانس است و در <span dir="ltr">Booking</span> موجودی قابل رزرو با وضعیت و مالکیت. به همین دلیل این سه مفهوم یک <span dir="ltr">Entity</span> مشترک نیستند.

در تست‌های معماری، ارجاع پروژه‌ای و وابستگی اسمبلی را جداگانه دنبال کن. ارتباط میان ماژول‌ها باید از <span dir="ltr">Contracts</span> عبور کند؛ <span dir="ltr">Host</span> مجاز به ترکیب پیاده‌سازی‌ها است. داشتن یک دیتابیس فیزیکی، مالکیت داده را مشترک نمی‌کند: <span dir="ltr">schema</span>ها و <span dir="ltr">migration</span>های جدا، وابستگی پنهان را کاهش می‌دهند.

جایگزین: <span dir="ltr">Microservice</span> مستقل هزینه استقرار و شبکه و هماهنگی بیشتری دارد. <span dir="ltr">Modular Monolith</span> برای این آزمایشگاه همان مرزهای مفهومی را با یک واحد استقرار تمرین می‌کند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[DependencyRulesTests.cs](DependencyRulesTests.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 6–17 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

در شاخه آموزشی، یک <span dir="ltr">ProjectReference</span> ممنوع از <span dir="ltr">Domain</span> به <span dir="ltr">Infrastructure</span> اضافه کن و فقط تست معماری را اجرا کن؛ خطا را تحلیل و تغییر را برگردان. سپس یک ارتباط مجاز از طریق <span dir="ltr">Contracts</span> را روی نمودار مشخص کن.

**معیار مشاهده/پذیرش تمرین:** تست <span dir="ltr">Architecture</span> یا <span dir="ltr">build</span> وابستگی نامعتبر را رد کند و تغییر آزمایشی برگردانده شود.

### تست‌های مرجع

- <span dir="ltr">[DependencyRulesTests.cs](DependencyRulesTests.cs)</span>
- <span dir="ltr">[CompiledDependencyTests.cs](CompiledDependencyTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --filter "FullyQualifiedName~DependencyRulesTests|FullyQualifiedName~CompiledDependencyTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا جدا بودن <span dir="ltr">schema</span> یعنی دو ماژول مستقل‌اند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ اگر مستقیماً جدول یا مدل داخلی هم را تغییر دهند <span dir="ltr">coupling</span> باقی می‌ماند. استقلال نیازمند قرارداد و مالکیت <span dir="ltr">write</span> است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

تست معماری همه <span dir="ltr">coupling</span>های معنایی یا وابستگی <span dir="ltr">SQL</span> خام را به‌تنهایی اثبات نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
