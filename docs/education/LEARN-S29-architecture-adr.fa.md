<div dir="rtl" lang="fa">

# <span dir="ltr">S29</span> | <span dir="ltr">System Design</span>، <span dir="ltr">ADR</span> و <span dir="ltr">Trade-off</span>های معماری

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 29 از ۳۲ | هفته 8 — <span dir="ltr">System Design</span> و مصاحبه | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) · [جلسه بعد](LEARN-S30-code-review-quality-gate.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">System Design</span>، <span dir="ltr">ADR</span> و <span dir="ltr">Trade-off</span>های معماری» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S28](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[ADR-0001-modular-monolith.md](../adr/ADR-0001-modular-monolith.md)</span>
2. <span dir="ltr">[ADR-0002-domain-identity.md](../adr/ADR-0002-domain-identity.md)</span>
3. <span dir="ltr">[ADR-0003-result-and-problem-details.md](../adr/ADR-0003-result-and-problem-details.md)</span>
4. <span dir="ltr">[ADR-0004-application-dispatcher.md](../adr/ADR-0004-application-dispatcher.md)</span>
5. <span dir="ltr">[ADR-0005-catalog-aggregate-boundaries.md](../adr/ADR-0005-catalog-aggregate-boundaries.md)</span>
6. <span dir="ltr">[ARCHITECTURE.md](../ARCHITECTURE.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">ADR</span> تصمیم معماری را همراه <span dir="ltr">context</span>، گزینه‌ها و پیامد ثبت می‌کند. در <span dir="ltr">CinemaTicket</span> انتخاب <span dir="ltr">Modular Monolith</span> هزینه <span dir="ltr">deployment</span> را کم کرده ولی نیاز به مرز قرارداد و <span dir="ltr">schema</span> باقی است. <span dir="ltr">CQRS</span> سبک و <span dir="ltr">Result typed</span> هزینه <span dir="ltr">abstraction</span> دارد و در برابر <span dir="ltr">validation</span> و <span dir="ltr">logging</span> مشترک ارزش ایجاد می‌کند. <span dir="ltr">Outbox/Inbox</span> به دلیل شکست مستقل شبکه و دیتابیس انتخاب شده‌اند، نه برای مد روز بودن فناوری.

هنگام طراحی از <span dir="ltr">invariant</span> شروع کن: هیچ دو <span dir="ltr">hold</span> فعال روی یک صندلی، هیچ <span dir="ltr">charge</span> تکراری برای یک <span dir="ltr">operation</span>، هیچ <span dir="ltr">ticket</span> اضافه. سپس <span dir="ltr">failure model</span>، <span dir="ltr">consistency boundary</span> و هزینه اجرا را تعیین کن. مقایسه راهکارها باید براساس <span dir="ltr">constraint</span> و <span dir="ltr">evidence</span> باشد، نه نام <span dir="ltr">pattern</span>.

برای تکامل معماری، استخراج یک ماژول به سرویس مستقل نیازمند بررسی قرارداد، <span dir="ltr">latency</span>، مالکیت داده، <span dir="ltr">delivery</span> و <span dir="ltr">migration</span> است؛ وجود <span dir="ltr">Contracts</span> به‌تنهایی تضمین استخراج آسان نیست.

## آزمایش و تمرین عملی

یک <span dir="ltr">ADR</span> یک‌صفحه‌ای برای گزینه <span dir="ltr">Redis cache</span> در <span dir="ltr">availability</span> بنویس: مسئله، شواهد لازم، <span dir="ltr">consistency</span>، <span dir="ltr">invalidation</span>، <span dir="ltr">alternatives</span>، تصمیم فعلی و شرط تغییر تصمیم. بدون <span dir="ltr">evidence</span> به سورس اصلی قابلیت اضافه نکن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">ADR</span> حداقل دو گزینه، <span dir="ltr">evidence</span> لازم، <span dir="ltr">trade-off</span> و شرط تغییر تصمیم داشته باشد.

### تست‌های مرجع

- <span dir="ltr">[DependencyRulesTests.cs](../../tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs)</span>
- <span dir="ltr">[CompiledDependencyTests.cs](../../tests/CinemaTicket.ArchitectureTests/CompiledDependencyTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --filter "FullyQualifiedName~DependencyRulesTests|FullyQualifiedName~CompiledDependencyTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چه زمانی <span dir="ltr">Modular Monolith</span> را به <span dir="ltr">Microservices</span> تبدیل می‌کنی؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

زمانی که نیاز واقعی استقلال <span dir="ltr">scale/deployment/team</span> یا <span dir="ltr">failure isolation</span> با هزینه توزیع‌شدگی توجیه شود؛ نه فقط افزایش تعداد ماژول‌ها.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

هدف آموزشی دلیل وجود برخی <span dir="ltr">abstraction</span>هاست؛ برای محصول کوچک همه آن‌ها لزوماً بهینه نیستند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
