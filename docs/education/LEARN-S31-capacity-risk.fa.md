<div dir="rtl" lang="fa">

# <span dir="ltr">S31</span> | <span dir="ltr">Capacity Planning</span>، ریسک و تکامل عملیاتی

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 31 از ۳۲ | هفته 8 — <span dir="ltr">System Design</span> و مصاحبه | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S30-code-review-quality-gate.fa.md) · [جلسه بعد](LEARN-S32-final-interview.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Capacity Planning</span>، ریسک و تکامل عملیاتی» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S30](LEARN-S30-code-review-quality-gate.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md)</span>
2. <span dir="ltr">[LOAD-TEST-REPORT.md](../performance/LOAD-TEST-REPORT.md)</span>
3. <span dir="ltr">[LOAD-TEST-RUNBOOK.md](../performance/LOAD-TEST-RUNBOOK.md)</span>
4. <span dir="ltr">[Program.cs](../../src/Hosts/CinemaTicket.Api/Program.cs)</span>
5. <span dir="ltr">[CatalogDatabaseHealthCheck.cs](../../src/Modules/Catalog/Catalog.Infrastructure/CatalogDatabaseHealthCheck.cs)</span>
6. <span dir="ltr">[compose.yaml](../../perf/compose.yaml)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Capacity planning</span> از <span dir="ltr">workload</span> هدف و <span dir="ltr">SLO</span> آغاز می‌شود: نسبت <span dir="ltr">read/write</span>، <span dir="ltr">peak concurrency</span>، <span dir="ltr">conflict rate</span>، <span dir="ltr">queue lag</span>، <span dir="ltr">recovery time</span> و <span dir="ltr">headroom</span>. نتیجه <span dir="ltr">soak</span> پنج دقیقه روی <span dir="ltr">fixture</span> محدود (۹۷۹٫۹ <span dir="ltr">read req/s</span> و <span dir="ltr">P99</span> برابر ۳٫۲۹ <span dir="ltr">ms</span>) مدرک ظرفیت کل فروش بلیت نیست. زمان <span dir="ltr">payment-to-Booking</span> هم <span dir="ltr">ticket latency</span> نیست. برای تخمین <span dir="ltr">production</span> باید چند حجم داده، منابع مستقل، مدت بیشتر و <span dir="ltr">fault model</span> واقعی بررسی شود.

ریسک‌های شناخته‌شده: هویت <span dir="ltr">caller-controlled</span>، <span dir="ltr">readiness</span> فقط <span dir="ltr">Catalog</span>، نبود جلوگیری هم‌پوشانی سانس، <span dir="ltr">gateway</span> شبیه‌سازی، <span dir="ltr">Inbox</span> رشد نامحدود، نبود آزمایش <span dir="ltr">commit ACK loss</span>، <span dir="ltr">manual review</span> و هزینه <span dir="ltr">backlog aggregate</span> در مقیاس بزرگ. این‌ها را به <span dir="ltr">requirement</span>، <span dir="ltr">risk</span> و <span dir="ltr">acceptance test</span> تبدیل کن؛ لازم نیست اکنون همگی پیاده‌سازی شوند.

در <span dir="ltr">deployment</span>، <span dir="ltr">readiness</span> واقعی باید وابستگی‌های لازم را با <span dir="ltr">semantics</span> مناسب بررسی کند؛ <span dir="ltr">liveness</span> نباید به هر قطعی موقت وابسته باشد.

## آزمایش و تمرین عملی

یک طرح فرضی ۱۰۰۰ <span dir="ltr">req/s mixed</span> بنویس. <span dir="ltr">SLO</span>، <span dir="ltr">workload</span>، داده، منابع، حد توقف، معیار <span dir="ltr">business</span>، <span dir="ltr">recovery</span> و محدودیت <span dir="ltr">extrapolation</span> را تعریف کن. سه ریسک اول برای ورود به <span dir="ltr">production</span> را اولویت‌بندی کن.

**معیار مشاهده/پذیرش تمرین:** طرح ظرفیت هدف، <span dir="ltr">SLO</span> و حدود اعتبار <span dir="ltr">benchmark</span> را بیان کند و <span dir="ltr">production readiness</span> ادعا نکند.

### تست‌های مرجع

- <span dir="ltr">[ApiEndpointTests.cs](../../tests/CinemaTicket.IntegrationTests/ApiEndpointTests.cs)</span>
- <span dir="ltr">[PublishedOutboxRetentionTests.cs](../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~ApiEndpointTests|FullyQualifiedName~PublishedOutboxRetentionTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">readiness</span> فعلی کافی نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

فقط <span dir="ltr">connectivity Catalog</span> را می‌سنجد؛ ماژول‌های دیگر یا <span dir="ltr">broker</span> ممکن است در دسترس نباشند.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

این پروژه برای آموزش <span dir="ltr">complete</span> است نه <span dir="ltr">deployment</span> تجاری؛ برنامه ظرفیت صرفاً تمرین طراحی است.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
