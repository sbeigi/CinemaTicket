# S29 | System Design، ADR و Trade-offهای معماری

> دوره CinemaTicket — جلسه 29 از ۳۲ | هفته 8 — System Design و مصاحبه | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) · [جلسه بعد](LEARN-S30-code-review-quality-gate.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «System Design، ADR و Trade-offهای معماری» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S28](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [ADR-0001-modular-monolith.md](../adr/ADR-0001-modular-monolith.md)
2. [ADR-0002-domain-identity.md](../adr/ADR-0002-domain-identity.md)
3. [ADR-0003-result-and-problem-details.md](../adr/ADR-0003-result-and-problem-details.md)
4. [ADR-0004-application-dispatcher.md](../adr/ADR-0004-application-dispatcher.md)
5. [ADR-0005-catalog-aggregate-boundaries.md](../adr/ADR-0005-catalog-aggregate-boundaries.md)
6. [ARCHITECTURE.md](../ARCHITECTURE.md)

## تحلیل پیاده‌سازی و Trade-off

ADR تصمیم معماری را همراه context، گزینه‌ها و پیامد ثبت می‌کند. در CinemaTicket انتخاب Modular Monolith هزینه deployment را کم کرده ولی نیاز به مرز قرارداد و schema باقی است. CQRS سبک و Result typed هزینه abstraction دارد و در برابر validation و logging مشترک ارزش ایجاد می‌کند. Outbox/Inbox به دلیل شکست مستقل شبکه و دیتابیس انتخاب شده‌اند، نه برای مد روز بودن فناوری.

هنگام طراحی از invariant شروع کن: هیچ دو hold فعال روی یک صندلی، هیچ charge تکراری برای یک operation، هیچ ticket اضافه. سپس failure model، consistency boundary و هزینه اجرا را تعیین کن. مقایسه راهکارها باید براساس constraint و evidence باشد، نه نام pattern.

برای تکامل معماری، استخراج یک ماژول به سرویس مستقل نیازمند بررسی قرارداد، latency، مالکیت داده، delivery و migration است؛ وجود Contracts به‌تنهایی تضمین استخراج آسان نیست.

## آزمایش و تمرین عملی

یک ADR یک‌صفحه‌ای برای گزینه Redis cache در availability بنویس: مسئله، شواهد لازم، consistency، invalidation، alternatives، تصمیم فعلی و شرط تغییر تصمیم. بدون evidence به سورس اصلی قابلیت اضافه نکن.

**معیار مشاهده/پذیرش تمرین:** ADR حداقل دو گزینه، evidence لازم، trade-off و شرط تغییر تصمیم داشته باشد.

### تست‌های مرجع

- [DependencyRulesTests.cs](../../tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs)
- [CompiledDependencyTests.cs](../../tests/CinemaTicket.ArchitectureTests/CompiledDependencyTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --filter "FullyQualifiedName~DependencyRulesTests|FullyQualifiedName~CompiledDependencyTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چه زمانی Modular Monolith را به Microservices تبدیل می‌کنی؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

زمانی که نیاز واقعی استقلال scale/deployment/team یا failure isolation با هزینه توزیع‌شدگی توجیه شود؛ نه فقط افزایش تعداد ماژول‌ها.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هدف آموزشی دلیل وجود برخی abstractionهاست؛ برای محصول کوچک همه آن‌ها لزوماً بهینه نیستند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.
