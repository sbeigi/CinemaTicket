# S25 | روش‌شناسی k6، Throughput و Latency

> دوره CinemaTicket — جلسه 25 از ۳۲ | هفته 7 — Performance و Observability | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) · [جلسه بعد](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «روش‌شناسی k6، Throughput و Latency» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S24](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [common.js](common.js) — عبارت جست‌وجو: `export function options`
2. [availability.js](availability.js)
3. [hot-seat.js](hot-seat.js)
4. [disjoint-booking.js](disjoint-booking.js)
5. [mixed.js](mixed.js)
6. [LOAD-TEST-RUNBOOK.md](../../docs/performance/LOAD-TEST-RUNBOOK.md)

## تحلیل پیاده‌سازی و Trade-off

VU تعداد کاربر مجازی فعال است و request/s نرخ درخواست HTTP؛ هیچ‌کدام معادل تعداد کاربران واقعی سامانه نیستند. workload closed-loop با constant-vus به latency وابسته است. P95/P99 صدک توزیع latency هستند و از نمونه کوچک نباید tail قطعی استنتاج کرد. HTTP 409 در hot-seat ممکن است outcome مورد انتظار باشد، نه خطای غیرمنتظره.

`common.js` outcomeها را جدا می‌شمارد؛ threshold برای نرخ شکست و latency و unexpected error دارد و در نسخه نهایی abort-on-fail با تأخیر ارزیابی فعال است. workloadهای read، disjoint، hot و replay مستقل‌اند. معیارهای کسب‌وکار مثل تعداد reservation واقعی باید بعد از اجرا با SQL بررسی شوند.

در baseline و final باید fixture، CPU cap، VU، مدت و تنظیم instrumentation ثابت یا تفاوت‌ها گزارش شوند.

## قطعه‌ای از سورس

گزیده واقعی از [common.js](common.js) در ZIP مبنا؛ شماره خطوط 50–61 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```javascript
export function options(tag, scenarioOverrides = {}) {
  const scenario = { executor: 'constant-vus', vus: boundedVus(), ...scenarioOverrides };
  if (scenario.executor === 'constant-vus') scenario.duration = boundedDuration();
  if (scenario.vus !== undefined && (!Number.isInteger(scenario.vus) || scenario.vus < 1 || scenario.vus > MAX_VUS))
    throw new Error(`VUS must be an integer from 1 through ${MAX_VUS}`);
  if (scenario.executor !== 'constant-vus') delete scenario.duration;
  return { scenarios: { [tag]: scenario },
    thresholds: {
      http_req_failed: [{ threshold: 'rate<0.02', abortOnFail: true, delayAbortEval: '30s' }],
      http_req_duration: [{ threshold: 'p(95)<1000', abortOnFail: true, delayAbortEval: '30s' }],
      unexpected_error: [{ threshold: 'count==0', abortOnFail: true, delayAbortEval: '30s' }],
    } };
```

## آزمایش و تمرین عملی

Runbook را بخوان و ابتدا smoke کوتاه روی Compose disposable اجرا کن. قبل از load، تعداد seatها و actor prefix را کنترل کن. P50/P95/P99، throughput و expected conflicts را ثبت و صحت business invariant را جدا بررسی کن.

**معیار مشاهده/پذیرش تمرین:** HTTP throughput و business throughput جدا ثبت شوند؛ conflict مورد انتظار به‌عنوان failure زیرساخت محاسبه نشود.

### تست‌های مرجع

- [BookingPostgresConcurrencyTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا ۱۰۰۰ req/s در availability به معنی ۱۰۰۰ فروش بلیت در ثانیه نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

endpoint خواندن با جریان async چندمرحله‌ای رزرو/پرداخت/بلیت هزینه و معیار متفاوت دارد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

بار آزمایش را به میزبان یا سرویس عملیاتی هدایت نکن؛ capها و abort thresholdها را حفظ کن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
