<div dir="rtl" lang="fa">

# خواندن درست نتایج آزمایش بار با <span dir="ltr">k6</span> · <span dir="ltr">S25</span>

> جلسهٔ ۲۵ از ۳۲ · هفتهٔ ۷، کارایی و مشاهده‌پذیری · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) · [جلسه بعد](../../src/Modules/Booking/Booking.Infrastructure/LEARN-S26-benchmark-query-plan.fa.md)

## مسئلهٔ این جلسه

اگر یک آزمایش صدها درخواست در ثانیه گزارش کند، هنوز نمی‌دانیم چند رزرو سالم ثبت شده یا کاربرِ کندترین بخش سیستم چقدر منتظر مانده است. در این درس شاخص‌های <span dir="ltr">HTTP</span> را در کنار نتیجهٔ کسب‌وکار می‌خوانیم.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../src/Modules/Fulfillment/Fulfillment.Application/LEARN-S24-ticketing-compensation.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[common.js](common.js)</span> — عبارتِ جست‌وجو <span dir="ltr">`export function options`</span>
2. <span dir="ltr">[availability.js](availability.js)</span>
3. <span dir="ltr">[hot-seat.js](hot-seat.js)</span>
4. <span dir="ltr">[disjoint-booking.js](disjoint-booking.js)</span>
5. <span dir="ltr">[mixed.js](mixed.js)</span>
6. <span dir="ltr">[LOAD-TEST-RUNBOOK.md](../../docs/performance/LOAD-TEST-RUNBOOK.md)</span>

## سازوکار و دلیل انتخاب

کاربر مجازی در <span dir="ltr">k6</span> یک عامل آزمایشی است که سناریو را اجرا می‌کند. در آزمایش با تعداد ثابت کاربر مجازی، هر عامل برای درخواست قبلی منتظر می‌ماند؛ بنابراین افزایش زمان پاسخ ممکن است نرخ درخواست را پایین بیاورد. صدک ۹۵ می‌گوید ۹۵ درصد اندازه‌گیری‌ها در آن زمان یا کمتر انجام شده‌اند. برای نتیجه‌گیری دربارهٔ صدک‌های بالاتر، به حجم نمونه و مدت اجرا هم توجه کن.

در <span dir="ltr">`common.js`</span> ببین پاسخ‌ها چگونه دسته‌بندی می‌شوند. در رقابت بر سر یک صندلی، پاسخ ۴۰۹ می‌تواند نشانهٔ سالم کار کردن قاعدهٔ رزرو باشد. آن را از خطای غیرمنتظره جدا بشمار و پس از آزمایش، تعداد رزروهای واقعی را با خواندن داده بررسی کن. بار خواندن، رزروهای بدون رقابت، رزروهای پررقابت و تکرار یک کلید پرسش‌های متفاوتی دارند.

برای مقایسهٔ دو نسخه، داده، سقف <span dir="ltr">CPU</span>، شمار کاربران مجازی، زمان اجرا و تنظیمات مشاهده‌پذیری را ثبت کن. اختلاف این شرایط می‌تواند خودش بخشی از اختلاف نتیجه را توضیح دهد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[common.js](common.js)</span> در نسخهٔ پایه است (خط‌های ۵۰–۶۱). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

طبق <span dir="ltr">Runbook</span> ابتدا روی محیط آزمایشی جدا یک اجرای کوتاه انجام بده. بعد از کنترل تعداد صندلی و پیشوند شناسهٔ درخواست‌کننده، زمان پاسخ، نرخ درخواست و تعداد تعارض‌های مورد انتظار را ثبت کن. در پایان، تعداد رزروهای واقعی را جدا از شمار پاسخ‌ها بسنج.

**نتیجهٔ مورد انتظار**

گزارش باید نرخ درخواست <span dir="ltr">HTTP</span> و نرخ ایجاد رزرو را از هم جدا کند و نشان دهد پاسخ‌های ۴۰۹ کدام قاعده را آزموده‌اند.

### تست‌های مرتبط

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا هزار خواندن موجودی در ثانیه معادل هزار فروش بلیت در ثانیه نیست؟

<details>
<summary>پاسخ پیشنهادی</summary>

فروش صندلی را تغییر می‌دهد، بر سر داده رقابت می‌کند و از مسیر پرداخت، تأیید و صدور می‌گذرد. نرخ خواندن فقط همان کار خواندنی را توصیف می‌کند. شمار فروش سالم باید در بار ترکیبی و از روی اثر نهایی اندازه‌گیری شود.

</details>

## حدود این مثال

بار را فقط به محیط آزمایش تعیین‌شده بفرست. حدود منابع و شرط توقف به‌هنگام افزایش خطا را در اجرای آموزشی حفظ کن.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
