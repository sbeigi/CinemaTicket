# S30 | Code Review، تست معماری و Quality Gate

> دوره CinemaTicket — جلسه 30 از ۳۲ | هفته 8 — System Design و مصاحبه | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S29-architecture-adr.fa.md) · [جلسه بعد](LEARN-S31-capacity-risk.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Code Review، تست معماری و Quality Gate» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S29](LEARN-S29-architecture-adr.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [ci.yml](../../.github/workflows/ci.yml) — عبارت جست‌وجو: `name: CI`
2. [DependencyRulesTests.cs](../../tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs)
3. [CompiledDependencyTests.cs](../../tests/CinemaTicket.ArchitectureTests/CompiledDependencyTests.cs)
4. [PHASE-07-FINAL-AUDIT.md](../phases/PHASE-07-FINAL-AUDIT.md)
5. [EXECUTION-STATE.md](../EXECUTION-STATE.md)

## تحلیل پیاده‌سازی و Trade-off

ممیزی مهندسی باید یافته را با path، رفتار قابل بازتولید، severity و acceptance criteria ثبت کند. تست Architecture مرز پروژه/assembly، Unit قوانین محلی، Integration واقعی PostgreSQL و RabbitMQ رفتار زیرساخت را بررسی می‌کنند. سبز بودن suite فقط موارد پوشش‌داده‌شده را اثبات می‌کند. در CI categoryها جدا اجرا و مدل EF شش ماژول و restore/audit بررسی می‌شود.

در review یک تغییر کوچک، ابتدا diff و invariants متاثر را بخوان؛ سپس تست focused و در مرز release full regression. عدم تغییر schema نیازمند migration جدید نیست. No skip، warning، نتیجه audit و محیط را دقیق ثبت کن. یافته غیرمسدودکننده را از defect بحرانی تفکیک کن.

گزارش نهایی Phase 7 پیش از patch تعداد ۲۶۰ تست موفق ثبت کرده؛ patch نهایی دو Unit Test اضافه کرده و ۴ تست focused و build موفق گزارش شده، نه اجرای full suite ۲۶۲ مورد توسط ما.

## قطعه‌ای از سورس

گزیده واقعی از [ci.yml](../../.github/workflows/ci.yml) در ZIP مبنا؛ شماره خطوط 1–12 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

یک PR فرضی حذف fingerprint check را review کن. finding با severity و مثال replay بنویس، سپس تست لازم را مشخص کن. CI را از restore تا upload artifact دنبال کن.

**معیار مشاهده/پذیرش تمرین:** finding شامل محل دقیق، failure scenario، شدت و تست تکرارپذیر باشد؛ CI با تست محلی اشتباه گرفته نشود.

### تست‌های مرجع

- [CqrsDispatcherTests.cs](../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)
- [BookingIdempotencyPostgresTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)
- [FulfillmentBrokerTests.cs](../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests|FullyQualifiedName~FulfillmentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا سبز بودن CI برای production readiness کافی است؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ test scope، امنیت، عملیات، scale، backup و failure model مستقل باید بررسی شوند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

آخرین Hosted CI بعد از patch از این محیط مستقلاً تأیید نشده است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.
