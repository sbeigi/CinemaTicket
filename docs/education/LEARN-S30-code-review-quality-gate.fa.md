<div dir="rtl" lang="fa">

# بازبینی تغییر و انتخاب شواهد مناسب · <span dir="ltr">S30</span>

> جلسهٔ ۳۰ از ۳۲ · هفتهٔ ۸، طراحی سیستم و مصاحبه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S29-architecture-adr.fa.md) · [جلسه بعد](LEARN-S31-capacity-risk.fa.md)

## مسئلهٔ این جلسه

فرض کن در یک تغییر کوچک، بررسی اثرانگشت درخواست حذف شده است. هدف بازبینی این است که مسیر مشکل، اثر آن و راه اثباتش را چنان روشن بنویسی که نفر بعد بتواند همان رفتار را مشاهده کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S29-architecture-adr.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[ci.yml](../../.github/workflows/ci.yml)</span> — عبارتِ جست‌وجو <span dir="ltr">`name: CI`</span>
2. <span dir="ltr">[DependencyRulesTests.cs](../../tests/CinemaTicket.ArchitectureTests/DependencyRulesTests.cs)</span>
3. <span dir="ltr">[CompiledDependencyTests.cs](../../tests/CinemaTicket.ArchitectureTests/CompiledDependencyTests.cs)</span>
4. <span dir="ltr">[PHASE-07-FINAL-AUDIT.md](../phases/PHASE-07-FINAL-AUDIT.md)</span>
5. <span dir="ltr">[EXECUTION-STATE.md](../EXECUTION-STATE.md)</span>

## سازوکار و دلیل انتخاب

در <span dir="ltr">GitHub Actions</span> مراحل بازیابی بسته، ساخت، تست و بررسی مدل <span dir="ltr">EF Core</span> را دنبال کن. تست معماری به مرزهای ارجاع می‌پردازد، تست واحد قاعدهٔ محلی را می‌سنجد و تست یکپارچه تماس واقعی با <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> را بررسی می‌کند. هر کدام دربارهٔ بخش مشخصی از رفتار شواهد می‌دهد.

در بازبینی، از خود تغییر و قاعدهٔ در معرض خطر شروع کن. بررسی متمرکز باید سناریوی شکست را روشن کند. برای انتشار گسترده‌تر، تست رگرسیون و وضعیت محیط را هم ثبت کن. اگر طرح‌واره تغییر کرده، مدل و مهاجرت را با هم بررسی کن. شدت یافته را بر پایهٔ اثر عملی آن بنویس، نه تعداد فایل‌های درگیر.

گزارش فاز ۷ برای نسخهٔ پیش از اصلاح نهایی ۲۶۰ تست موفق ثبت کرده است. پس از اصلاح، دو تست واحد اضافه شد و شواهد موجود به ساخت و چهار تست متمرکز مربوط بود. این اعداد را کنار نسخه و نوع اجرا بنویس تا با نتیجهٔ اجرای کامل اشتباه نشوند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[ci.yml](../../.github/workflows/ci.yml)</span> در نسخهٔ پایه است (خط‌های ۱–۱۲). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

تغییر فرضی حذف بررسی اثرانگشت را بازبینی کن. یک درخواست اول و یک درخواست تکراری با کلید یکسان و محتوای تغییرکرده تعریف کن. سپس محل دقیق، اثر بر مشتری، شدت و تست لازم را در قالب یک یافته بنویس.

**نتیجهٔ مورد انتظار**

نفر بعد باید بتواند از روی یافته سناریو را بازسازی کند، رفتار مورد انتظار را بسنجد و بفهمد نتیجهٔ ثبت‌شده از تست محلی آمده یا از <span dir="ltr">CI</span>.

### تست‌های مرتبط

- <span dir="ltr">[CqrsDispatcherTests.cs](../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>
- <span dir="ltr">[BookingIdempotencyPostgresTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingIdempotencyPostgresTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingIdempotencyPostgresTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

موفقیت <span dir="ltr">CI</span> چه چیزی دربارهٔ استقرار واقعی نشان می‌دهد؟

<details>
<summary>پاسخ پیشنهادی</summary>

نشان می‌دهد بررسی‌های تعریف‌شده در همان محیط روی نسخهٔ مشخص موفق بوده‌اند. رفتار در محیط اجرا، هویت کاربران، ظرفیت و بازیابی پس از اختلال به شواهد عملیاتی جداگانه نیاز دارد.

</details>

## حدود این مثال

برای نتیجهٔ <span dir="ltr">CI</span> به گزارش اجرای همان نسخه مراجعه کن. شواهد تاریخی این درس فقط اجراهایی را پوشش می‌دهند که در گزارش ثبت شده‌اند.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
