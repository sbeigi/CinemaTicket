<div dir="rtl" lang="fa">

# <span dir="ltr">S25</span> | روش‌شناسی <span dir="ltr">k6</span>، <span dir="ltr">Throughput</span> و <span dir="ltr">Latency</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 25 از ۳۲ | هفته 7 — <span dir="ltr">Performance</span> و <span dir="ltr">Observability</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) · [جلسه بعد](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «روش‌شناسی <span dir="ltr">k6</span>، <span dir="ltr">Throughput</span> و <span dir="ltr">Latency</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S24](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[common.js](common.js)</span> — عبارت جست‌وجو: <span dir="ltr">`export function options`</span>
2. <span dir="ltr">[availability.js](availability.js)</span>
3. <span dir="ltr">[hot-seat.js](hot-seat.js)</span>
4. <span dir="ltr">[disjoint-booking.js](disjoint-booking.js)</span>
5. <span dir="ltr">[mixed.js](mixed.js)</span>
6. <span dir="ltr">[LOAD-TEST-RUNBOOK.md](../../docs/performance/LOAD-TEST-RUNBOOK.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">VU</span> تعداد کاربر مجازی فعال است و <span dir="ltr">request/s</span> نرخ درخواست <span dir="ltr">HTTP</span>؛ هیچ‌کدام معادل تعداد کاربران واقعی سامانه نیستند. <span dir="ltr">workload closed-loop</span> با <span dir="ltr">constant-vus</span> به <span dir="ltr">latency</span> وابسته است. <span dir="ltr">P95/P99</span> صدک توزیع <span dir="ltr">latency</span> هستند و از نمونه کوچک نباید <span dir="ltr">tail</span> قطعی استنتاج کرد. <span dir="ltr">HTTP 409</span> در <span dir="ltr">hot-seat</span> ممکن است <span dir="ltr">outcome</span> مورد انتظار باشد، نه خطای غیرمنتظره.

<span dir="ltr">`common.js`</span> <span dir="ltr">outcome</span>ها را جدا می‌شمارد؛ <span dir="ltr">threshold</span> برای نرخ شکست و <span dir="ltr">latency</span> و <span dir="ltr">unexpected error</span> دارد و در نسخه نهایی <span dir="ltr">abort-on-fail</span> با تأخیر ارزیابی فعال است. <span dir="ltr">workload</span>های <span dir="ltr">read</span>، <span dir="ltr">disjoint</span>، <span dir="ltr">hot</span> و <span dir="ltr">replay</span> مستقل‌اند. معیارهای کسب‌وکار مثل تعداد <span dir="ltr">reservation</span> واقعی باید بعد از اجرا با <span dir="ltr">SQL</span> بررسی شوند.

در <span dir="ltr">baseline</span> و <span dir="ltr">final</span> باید <span dir="ltr">fixture</span>، <span dir="ltr">CPU cap</span>، <span dir="ltr">VU</span>، مدت و تنظیم <span dir="ltr">instrumentation</span> ثابت یا تفاوت‌ها گزارش شوند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[common.js](common.js)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 50–61 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

<span dir="ltr">Runbook</span> را بخوان و ابتدا <span dir="ltr">smoke</span> کوتاه روی <span dir="ltr">Compose disposable</span> اجرا کن. قبل از <span dir="ltr">load</span>، تعداد <span dir="ltr">seat</span>ها و <span dir="ltr">actor prefix</span> را کنترل کن. <span dir="ltr">P50/P95/P99</span>، <span dir="ltr">throughput</span> و <span dir="ltr">expected conflicts</span> را ثبت و صحت <span dir="ltr">business invariant</span> را جدا بررسی کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">HTTP throughput</span> و <span dir="ltr">business throughput</span> جدا ثبت شوند؛ <span dir="ltr">conflict</span> مورد انتظار به‌عنوان <span dir="ltr">failure</span> زیرساخت محاسبه نشود.

### تست‌های مرجع

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا ۱۰۰۰ <span dir="ltr">req/s</span> در <span dir="ltr">availability</span> به معنی ۱۰۰۰ فروش بلیت در ثانیه نیست؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">endpoint</span> خواندن با جریان <span dir="ltr">async</span> چندمرحله‌ای رزرو/پرداخت/بلیت هزینه و معیار متفاوت دارد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

بار آزمایش را به میزبان یا سرویس عملیاتی هدایت نکن؛ <span dir="ltr">cap</span>ها و <span dir="ltr">abort threshold</span>ها را حفظ کن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
