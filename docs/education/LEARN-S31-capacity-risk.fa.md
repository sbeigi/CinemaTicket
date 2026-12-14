# S31 | Capacity Planning، ریسک و تکامل عملیاتی

> دوره CinemaTicket — جلسه 31 از ۳۲ | هفته 8 — System Design و مصاحبه | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S30-code-review-quality-gate.fa.md) · [جلسه بعد](LEARN-S32-final-interview.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Capacity Planning، ریسک و تکامل عملیاتی» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S30](LEARN-S30-code-review-quality-gate.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md)
2. [LOAD-TEST-REPORT.md](../performance/LOAD-TEST-REPORT.md)
3. [LOAD-TEST-RUNBOOK.md](../performance/LOAD-TEST-RUNBOOK.md)
4. [Program.cs](../../src/Hosts/CinemaTicket.Api/Program.cs)
5. [CatalogDatabaseHealthCheck.cs](../../src/Modules/Catalog/Catalog.Infrastructure/CatalogDatabaseHealthCheck.cs)
6. [compose.yaml](../../perf/compose.yaml)

## تحلیل پیاده‌سازی و Trade-off

Capacity planning از workload هدف و SLO آغاز می‌شود: نسبت read/write، peak concurrency، conflict rate، queue lag، recovery time و headroom. نتیجه soak پنج دقیقه روی fixture محدود (۹۷۹٫۹ read req/s و P99 برابر ۳٫۲۹ ms) مدرک ظرفیت کل فروش بلیت نیست. زمان payment-to-Booking هم ticket latency نیست. برای تخمین production باید چند حجم داده، منابع مستقل، مدت بیشتر و fault model واقعی بررسی شود.

ریسک‌های شناخته‌شده: هویت caller-controlled، readiness فقط Catalog، نبود جلوگیری هم‌پوشانی سانس، gateway شبیه‌سازی، Inbox رشد نامحدود، نبود آزمایش commit ACK loss، manual review و هزینه backlog aggregate در مقیاس بزرگ. این‌ها را به requirement، risk و acceptance test تبدیل کن؛ لازم نیست اکنون همگی پیاده‌سازی شوند.

در deployment، readiness واقعی باید وابستگی‌های لازم را با semantics مناسب بررسی کند؛ liveness نباید به هر قطعی موقت وابسته باشد.

## آزمایش و تمرین عملی

یک طرح فرضی ۱۰۰۰ req/s mixed بنویس. SLO، workload، داده، منابع، حد توقف، معیار business، recovery و محدودیت extrapolation را تعریف کن. سه ریسک اول برای ورود به production را اولویت‌بندی کن.

**معیار مشاهده/پذیرش تمرین:** طرح ظرفیت هدف، SLO و حدود اعتبار benchmark را بیان کند و production readiness ادعا نکند.

### تست‌های مرجع

- [ApiEndpointTests.cs](../../tests/CinemaTicket.IntegrationTests/ApiEndpointTests.cs)
- [PublishedOutboxRetentionTests.cs](../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~ApiEndpointTests|FullyQualifiedName~PublishedOutboxRetentionTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا readiness فعلی کافی نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

فقط connectivity Catalog را می‌سنجد؛ ماژول‌های دیگر یا broker ممکن است در دسترس نباشند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

این پروژه برای آموزش complete است نه deployment تجاری؛ برنامه ظرفیت صرفاً تمرین طراحی است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.
