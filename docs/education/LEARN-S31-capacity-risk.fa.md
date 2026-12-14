<div dir="rtl" lang="fa">

# برنامه‌ریزی ظرفیت و ریسک‌های بهره‌برداری · <span dir="ltr">S31</span>

> جلسهٔ ۳۱ از ۳۲ · هفتهٔ ۸، طراحی سیستم و مصاحبه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S30-code-review-quality-gate.fa.md) · [جلسه بعد](LEARN-S32-final-interview.fa.md)

## مسئلهٔ این جلسه

فرض کن هدف، پاسخ‌گویی به هزار درخواست در ثانیه است. اگر همهٔ درخواست‌ها برای مشاهدهٔ سانس باشند، رفتار سیستم با حالتی که همگی روی چند صندلی رقابت کنند فرق دارد. ظرفیت را از روی ترکیب کار واقعی و هدف سطح خدمت تعریف کن.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S30-code-review-quality-gate.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md)</span>
2. <span dir="ltr">[LOAD-TEST-REPORT.md](../performance/LOAD-TEST-REPORT.md)</span>
3. <span dir="ltr">[LOAD-TEST-RUNBOOK.md](../performance/LOAD-TEST-RUNBOOK.md)</span>
4. <span dir="ltr">[Program.cs](../../src/Hosts/CinemaTicket.Api/Program.cs)</span>
5. <span dir="ltr">[CatalogDatabaseHealthCheck.cs](../../src/Modules/Catalog/Catalog.Infrastructure/CatalogDatabaseHealthCheck.cs)</span>
6. <span dir="ltr">[compose.yaml](../../perf/compose.yaml)</span>

## سازوکار و دلیل انتخاب

پیش از انتخاب منابع، نسبت خواندن به نوشتن، اوج رقابت، زمان پاسخ مطلوب، تأخیر صف و زمان بازیابی را مشخص کن. در گزارش، اجرای پنج‌دقیقه‌ای خواندن حدود ۹۷۹٫۹ درخواست در ثانیه و صدک ۹۹ برابر ۳٫۲۹ میلی‌ثانیه داشته است. این اندازه‌گیری برای همان داده و بار معتبر است. زمان رسیدن اثر پرداخت به <span dir="ltr">Booking</span> هم فقط یک مرحله از مسیر صدور بلیت را اندازه می‌گیرد.

از محدودیت‌های ثبت‌شده، ریسک‌های مربوط به هویت آزمایشی، آمادگی محدود سرویس، هم‌پوشانی سانس، درگاه شبیه‌سازی‌شده، رشد <span dir="ltr">Inbox</span> و هزینهٔ خواندن عقب‌ماندگی را پیدا کن. هر مورد را به یک پرسش قابل آزمایش تبدیل کن. برای مثال، اگر سرویس ظاهراً آماده باشد و کارگزار پیام قطع شده باشد، چه نوع درخواست‌هایی هنوز واقعاً خدمت می‌گیرند؟

آزمون آمادگی باید وابستگی‌های لازم برای پذیرش کار را بسنجد. آزمون زنده‌بودن دربارهٔ قابلیت ادامهٔ خود فرایند است. اگر هر قطعی گذرا فرایند را دوباره راه‌اندازی کند، ممکن است بازیابی کندتر شود. این دو رفتار را برای سناریوی قطعی جدا تعریف کن.

## تمرین و روش سنجش

برای بار فرضی هزار درخواست ترکیبی، هدف سطح خدمت، دادهٔ آزمایشی، ترکیب درخواست، منابع، حد توقف و معیار بازیابی را بنویس. سه ریسک اول را انتخاب کن و برای هر کدام یک آزمایش یا شاهد لازم بنویس.

**نتیجهٔ مورد انتظار**

طرح باید نشان دهد چه چیزی اندازه‌گیری می‌شود و تا کجا می‌توان نتیجه را تعمیم داد. معیارهایی مانند شمار رزرو سالم و عقب‌ماندگی پیام را در کنار شاخص‌های <span dir="ltr">HTTP</span> بیاور.

### تست‌های مرتبط

- <span dir="ltr">[ApiEndpointTests.cs](../../tests/CinemaTicket.IntegrationTests/ApiEndpointTests.cs)</span>
- <span dir="ltr">[PublishedOutboxRetentionTests.cs](../../tests/CinemaTicket.IntegrationTests/PublishedOutboxRetentionTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~ApiEndpointTests|FullyQualifiedName~PublishedOutboxRetentionTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

اگر بررسی آمادگی فقط <span dir="ltr">Catalog</span> را بسنجد، قطعی کدام وابستگی‌ها ممکن است از نظر آن پنهان بماند؟

<details>
<summary>پاسخ پیشنهادی</summary>

ممکن است مسیرهای لازم برای رزرو، پرداخت یا پیام‌رسانی آماده نباشند و بررسی همچنان موفق باشد. قرارداد آمادگی را برای پذیرش کار مشخص کن و وابستگی‌های همان کار را با آزمون قطعی بسنج.

</details>

## حدود این مثال

این تمرین یک طرح ظرفیت است. برآورد ظرفیت بهره‌برداری به آزمون جدا در حجم داده، منابع و الگوی اختلالِ نماینده نیاز دارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
