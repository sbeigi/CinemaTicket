# S01 | Bounded Context و مرز ماژول‌ها

> دوره CinemaTicket — جلسه 01 از ۳۲ | هفته 1 — معماری و DDD | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md) · [جلسه بعد](../../src/Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Bounded Context و مرز ماژول‌ها» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S00](../../src/Hosts/CinemaTicket.Api/LEARN-S00-architecture-overview.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [DependencyRulesTests.cs](DependencyRulesTests.cs) — عبارت جست‌وجو: `class DependencyRulesTests`
2. [CompiledDependencyTests.cs](CompiledDependencyTests.cs)
3. [ADR-0001-modular-monolith.md](../../docs/adr/ADR-0001-modular-monolith.md)
4. [SchedulingCatalog.cs](../../src/Modules/Catalog/Catalog.Contracts/SchedulingCatalog.cs)
5. [ReservationConfirmation.cs](../../src/Modules/Booking/Booking.Contracts/ReservationConfirmation.cs)
6. [ARCHITECTURE.md](../../docs/ARCHITECTURE.md)

## تحلیل پیاده‌سازی و Trade-off

Bounded Context مرز معنایی مدل است، نه صرفاً یک فولدر. Seat در Catalog مشخصات فیزیکی دارد، در Scheduling یک Snapshot از سانس است و در Booking موجودی قابل رزرو با وضعیت و مالکیت. به همین دلیل این سه مفهوم یک Entity مشترک نیستند.

در تست‌های معماری، ارجاع پروژه‌ای و وابستگی اسمبلی را جداگانه دنبال کن. ارتباط میان ماژول‌ها باید از Contracts عبور کند؛ Host مجاز به ترکیب پیاده‌سازی‌ها است. داشتن یک دیتابیس فیزیکی، مالکیت داده را مشترک نمی‌کند: schemaها و migrationهای جدا، وابستگی پنهان را کاهش می‌دهند.

جایگزین: Microservice مستقل هزینه استقرار و شبکه و هماهنگی بیشتری دارد. Modular Monolith برای این آزمایشگاه همان مرزهای مفهومی را با یک واحد استقرار تمرین می‌کند.

## قطعه‌ای از سورس

گزیده واقعی از [DependencyRulesTests.cs](DependencyRulesTests.cs) در ZIP مبنا؛ شماره خطوط 6–17 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

در شاخه آموزشی، یک ProjectReference ممنوع از Domain به Infrastructure اضافه کن و فقط تست معماری را اجرا کن؛ خطا را تحلیل و تغییر را برگردان. سپس یک ارتباط مجاز از طریق Contracts را روی نمودار مشخص کن.

**معیار مشاهده/پذیرش تمرین:** تست Architecture یا build وابستگی نامعتبر را رد کند و تغییر آزمایشی برگردانده شود.

### تست‌های مرجع

- [DependencyRulesTests.cs](DependencyRulesTests.cs)
- [CompiledDependencyTests.cs](CompiledDependencyTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --filter "FullyQualifiedName~DependencyRulesTests|FullyQualifiedName~CompiledDependencyTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا جدا بودن schema یعنی دو ماژول مستقل‌اند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ اگر مستقیماً جدول یا مدل داخلی هم را تغییر دهند coupling باقی می‌ماند. استقلال نیازمند قرارداد و مالکیت write است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

تست معماری همه couplingهای معنایی یا وابستگی SQL خام را به‌تنهایی اثبات نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
