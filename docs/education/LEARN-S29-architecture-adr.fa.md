<div dir="rtl" lang="fa">

# ثبت تصمیم معماری و مقایسهٔ گزینه‌ها · <span dir="ltr">S29</span>

> جلسهٔ ۲۹ از ۳۲ · هفتهٔ ۸، طراحی سیستم و مصاحبه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) · [جلسه بعد](LEARN-S30-code-review-quality-gate.fa.md)

## مسئلهٔ این جلسه

اگر کسی پیشنهاد کند ماژول رزرو را به سرویس مستقل تبدیل کنیم، نام فناوری معیار تصمیم نیست. باید بدانیم کدام مسئله حل می‌شود، چه رفتارهایی باید حفظ شوند و هزینهٔ جابه‌جایی مرز کجاست.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../src/BuildingBlocks/CinemaTicket.Infrastructure/Messaging/LEARN-S28-fault-isolation.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[ADR-0001-modular-monolith.md](../adr/ADR-0001-modular-monolith.md)</span>
2. <span dir="ltr">[ADR-0002-domain-identity.md](../adr/ADR-0002-domain-identity.md)</span>
3. <span dir="ltr">[ADR-0003-result-and-problem-details.md](../adr/ADR-0003-result-and-problem-details.md)</span>
4. <span dir="ltr">[ADR-0004-application-dispatcher.md](../adr/ADR-0004-application-dispatcher.md)</span>
5. <span dir="ltr">[ADR-0005-catalog-aggregate-boundaries.md](../adr/ADR-0005-catalog-aggregate-boundaries.md)</span>
6. <span dir="ltr">[ARCHITECTURE.md](../ARCHITECTURE.md)</span>

## سازوکار و دلیل انتخاب

سند تصمیم معماری <span dir="ltr">(ADR)</span> مسئله، گزینه‌ها، دلیل انتخاب و پیامدها را ثبت می‌کند. در <span dir="ltr">CinemaTicket</span>، معماری یکپارچهٔ ماژولار تعداد واحدهای استقرار را کم کرده و ماژول‌ها همچنان مالکیت داده و قرارداد مستقل دارند. <span dir="ltr">CQRS</span> سبک برای رفتارهای مشترک هزینه و فایده دارد. <span dir="ltr">Outbox</span> و <span dir="ltr">Inbox</span> پاسخ به یک مسئلهٔ مشخص‌اند، داده و پیام ممکن است مستقل از هم شکست بخورند.

بحث طراحی را با قواعدی آغاز کن که باید همیشه برقرار بمانند. یک صندلی نباید دو رزرو فعال داشته باشد. یک عملیات پرداخت نباید دوبار اثر بگذارد و مجموعهٔ بلیت باید با رزرو تأییدشده سازگار باشد. بعد برای هر گزینه یک سناریوی خطا بساز و ببین مرز تراکنش، زمان بازیابی و شواهد تست چطور تغییر می‌کنند.

اگر روزی یک ماژول مستقل شود، داشتن قرارداد عمومی نقطهٔ شروع است. زمان تماس شبکه، مالکیت داده، ترتیب مهاجرت، تحویل پیام و عیب‌یابی بین دو واحد استقرار باید دوباره بررسی شوند.

## تمرین و روش سنجش

برای اضافه‌کردن کش <span dir="ltr">Redis</span> به خواندن موجودی، یک <span dir="ltr">ADR</span> یک‌صفحه‌ای بنویس. مسیر فعلی را با گزینهٔ کش‌شده مقایسه کن. بگو دادهٔ کهنه در چه وضعیتی قابل‌تحمل است، چه زمانی کش باید نوسازی شود و کدام اندازه‌گیری تو را به تغییر تصمیم قانع می‌کند.

**نتیجهٔ مورد انتظار**

حداقل دو گزینه با اثرشان بر سازگاری و پیچیدگی مقایسه شوند. تصمیم فعلی و شواهدی که می‌تواند آن را عوض کند، از متن قابل استخراج باشد.

### تست‌های مرتبط

- <span dir="ltr">[DependencyRulesTests.cs](../../tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs)</span>
- <span dir="ltr">[CompiledDependencyTests.cs](../../tests/CinemaTicket.ArchitectureTests/CompiledDependencyTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.ArchitectureTests -c Release --filter "FullyQualifiedName~DependencyRulesTests|FullyQualifiedName~CompiledDependencyTests"
```

</div>

## پرسش برای سنجش فهم

چه شواهدی می‌تواند جدا کردن یک ماژول به سرویس مستقل را توجیه کند؟

<details>
<summary>پاسخ پیشنهادی</summary>

نیاز قابل اندازه‌گیری به استقرار، مقیاس یا توافق سطح خدمت مستقل می‌تواند انگیزه باشد. باید آن را با هزینهٔ تماس شبکه، انتقال مالکیت داده و پیچیدگی بازیابی بسنجیم و شرط روشن تغییر تصمیم داشته باشیم.

</details>

## حدود این مثال

بعضی ابزارهای این مخزن برای تمرین و دیدن رفتار سامانه انتخاب شده‌اند. هنگام انتقال الگو به محصولی کوچک، دوباره هزینهٔ نگهداری و ارزشش را بسنج.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
