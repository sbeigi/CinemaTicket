<div dir="rtl" lang="fa">

# <span dir="ltr">S30</span> | <span dir="ltr">Code Review</span>، تست معماری و <span dir="ltr">Quality Gate</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 30 از ۳۲ | هفته 8 — <span dir="ltr">System Design</span> و مصاحبه | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S29-architecture-adr.fa.md) · [جلسه بعد](LEARN-S31-capacity-risk.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Code Review</span>، تست معماری و <span dir="ltr">Quality Gate</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S29](LEARN-S29-architecture-adr.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[ci.yml](../../.github/workflows/ci.yml)</span> — عبارت جست‌وجو: <span dir="ltr">`name: CI`</span>
2. <span dir="ltr">[DependencyRulesTests.cs](../../tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs)</span>
3. <span dir="ltr">[CompiledDependencyTests.cs](../../tests/CinemaTicket.ArchitectureTests/CompiledDependencyTests.cs)</span>
4. <span dir="ltr">[PHASE-07-FINAL-AUDIT.md](../phases/PHASE-07-FINAL-AUDIT.md)</span>
5. <span dir="ltr">[EXECUTION-STATE.md](../EXECUTION-STATE.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

ممیزی مهندسی باید یافته را با <span dir="ltr">path</span>، رفتار قابل بازتولید، <span dir="ltr">severity</span> و <span dir="ltr">acceptance criteria</span> ثبت کند. تست <span dir="ltr">Architecture</span> مرز پروژه<span dir="ltr">/assembly</span>، <span dir="ltr">Unit</span> قوانین محلی، <span dir="ltr">Integration</span> واقعی <span dir="ltr">PostgreSQL</span> و <span dir="ltr">RabbitMQ</span> رفتار زیرساخت را بررسی می‌کنند. سبز بودن <span dir="ltr">suite</span> فقط موارد پوشش‌داده‌شده را اثبات می‌کند. در <span dir="ltr">CI category</span>ها جدا اجرا و مدل <span dir="ltr">EF</span> شش ماژول و <span dir="ltr">restore/audit</span> بررسی می‌شود.

در <span dir="ltr">review</span> یک تغییر کوچک، ابتدا <span dir="ltr">diff</span> و <span dir="ltr">invariants</span> متاثر را بخوان؛ سپس تست <span dir="ltr">focused</span> و در مرز <span dir="ltr">release full regression</span>. عدم تغییر <span dir="ltr">schema</span> نیازمند <span dir="ltr">migration</span> جدید نیست. <span dir="ltr">No skip</span>، <span dir="ltr">warning</span>، نتیجه <span dir="ltr">audit</span> و محیط را دقیق ثبت کن. یافته غیرمسدودکننده را از <span dir="ltr">defect</span> بحرانی تفکیک کن.

گزارش نهایی <span dir="ltr">Phase 7</span> پیش از <span dir="ltr">patch</span> تعداد ۲۶۰ تست موفق ثبت کرده؛ <span dir="ltr">patch</span> نهایی دو <span dir="ltr">Unit Test</span> اضافه کرده و ۴ تست <span dir="ltr">focused</span> و <span dir="ltr">build</span> موفق گزارش شده، نه اجرای <span dir="ltr">full suite</span> ۲۶۲ مورد توسط ما.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[ci.yml](../../.github/workflows/ci.yml)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 1–12 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```yaml
name: CI

on:
  push:
  pull_request:

permissions:
  contents: read

concurrency:
  group: ci-${{ github.workflow }}-${{ github.ref }}
  cancel-in-progress: true
```

</div>

## آزمایش و تمرین عملی

یک <span dir="ltr">PR</span> فرضی حذف <span dir="ltr">fingerprint check</span> را <span dir="ltr">review</span> کن. <span dir="ltr">finding</span> با <span dir="ltr">severity</span> و مثال <span dir="ltr">replay</span> بنویس، سپس تست لازم را مشخص کن. <span dir="ltr">CI</span> را از <span dir="ltr">restore</span> تا <span dir="ltr">upload artifact</span> دنبال کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">finding</span> شامل محل دقیق، <span dir="ltr">failure scenario</span>، شدت و تست تکرارپذیر باشد؛ <span dir="ltr">CI</span> با تست محلی اشتباه گرفته نشود.

### تست‌های مرجع

- <span dir="ltr">[CqrsDispatcherTests.cs](../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>
- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا سبز بودن <span dir="ltr">CI</span> برای <span dir="ltr">production readiness</span> کافی است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ <span dir="ltr">test scope</span>، امنیت، عملیات، <span dir="ltr">scale</span>، <span dir="ltr">backup</span> و <span dir="ltr">failure model</span> مستقل باید بررسی شوند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

آخرین <span dir="ltr">Hosted CI</span> بعد از <span dir="ltr">patch</span> از این محیط مستقلاً تأیید نشده است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
