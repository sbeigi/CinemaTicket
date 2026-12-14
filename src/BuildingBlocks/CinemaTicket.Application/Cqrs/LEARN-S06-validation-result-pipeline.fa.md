<div dir="rtl" lang="fa">

# زنجیرهٔ اعتبارسنجی و نتیجهٔ کاربردی · <span dir="ltr">S06</span>

> جلسهٔ ۶ از ۳۲ · هفتهٔ ۲، لایهٔ کاربرد و ذخیره‌سازی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S05-cqrs-dispatcher.fa.md) · [جلسه بعد](../LEARN-S07-di-scope-http.fa.md)

## مسئلهٔ این جلسه

وقتی شناسهٔ ورودی نامعتبر است، بهتر است درخواست پیش از رسیدن به منطق کسب‌وکار متوقف شود. این درس نشان می‌دهد خطا کجا تشخیص داده می‌شود، چگونه به لایهٔ <span dir="ltr">HTTP</span> می‌رسد و چه فرقی با یک استثنای غیرمنتظره دارد.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S05-cqrs-dispatcher.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[PipelineBehaviors.cs](PipelineBehaviors.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`foreach (var validator`</span>
2. <span dir="ltr">[DependencyInjection.cs](../DependencyInjection.cs)</span>
3. <span dir="ltr">[RequestPipeline.cs](RequestPipeline.cs)</span>
4. <span dir="ltr">[ResultOfT.cs](../Results/ResultOfT.cs)</span>
5. <span dir="ltr">[Error.cs](../Results/Error.cs)</span>
6. <span dir="ltr">[BookingContracts.cs](../../../Modules/Booking/Booking.Application/BookingContracts.cs)</span>

## سازوکار و دلیل انتخاب

ترتیب ثبت رفتارها، ثبت گزارش، سنجش زمان و اعتبارسنجی است. <span dir="ltr">`RequestPipeline`</span> زنجیره را از انتها می‌سازد، بنابراین اولین رفتار ثبت‌شده دور بقیه قرار می‌گیرد. <span dir="ltr">FluentValidation</span> اعتبارسنج‌های درخواست را اجرا می‌کند و خطاها در قالب <span dir="ltr">`ValidationFailure`</span> جمع می‌شوند. اگر خطایی وجود داشته باشد، رسیدگی‌کننده فراخوانی نمی‌شود.

برای ردهای قابل انتظار، لایهٔ کاربرد نتیجه‌ای از نوع <span dir="ltr">Result</span> برمی‌گرداند. کد خطا برای مصرف‌کنندهٔ <span dir="ltr">API</span> پایدار می‌ماند و متن پیام می‌تواند خواناتر شود. تبدیل این نتیجه به وضعیت <span dir="ltr">HTTP</span> در لایهٔ ارائه انجام می‌شود. استثناهای پیش‌بینی‌نشده از مسیر رسیدگی به خطای عمومی عبور می‌کنند.

اعتبارسنج‌ها معمولاً در همان محدودهٔ تزریق وابستگی درخواست اجرا می‌شوند و ممکن است یک وابستگی مشترک داشته باشند. اجرای ترتیبی از استفادهٔ هم‌زمان ناخواسته از آن وابستگی جلوگیری می‌کند. هنگام خواندن تست، علاوه بر محتوای خطا، توقف زنجیره و انتقال درخواست لغو را هم بررسی کن.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[PipelineBehaviors.cs](PipelineBehaviors.cs)</span> در نسخهٔ پایه است (خط‌های ۵۰–۶۱). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
foreach (var validator in validators)
{
    var validation = await validator.ValidateAsync(new ValidationContext<TRequest>(request), cancellationToken).ConfigureAwait(false);
    foreach (var failure in validation.Errors)
    {
        var code = failure.ErrorCode;
        var isApplicationCode = Error.IsApplicationCode(code);
        failures.Add(new ValidationFailure(
            string.IsNullOrWhiteSpace(failure.PropertyName) ? "$model" : failure.PropertyName,
            isApplicationCode ? code! : "Application.Validation.Invalid",
            failure.ErrorMessage)
        {
```

</div>

## تمرین و روش سنجش

شناسهٔ خالی را به یکی از فرمان‌ها بده و در تست تعداد فراخوانی رسیدگی‌کننده را ثبت کن. بعد خطایی را بررسی کن که به یک فیلد مشخص تعلق ندارد و ببین کلید <span dir="ltr">`$model`</span> در کدام مرحله ساخته می‌شود.

**نتیجهٔ مورد انتظار**

برای ورودی نامعتبر، نتیجه باید ناموفق و شمار فراخوانی رسیدگی‌کننده صفر باشد. پاسخ <span dir="ltr">HTTP</span> را به‌عنوان مرحله‌ای جدا در نمودار مشخص کن.

### تست‌های مرتبط

- <span dir="ltr">[CqrsDispatcherTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>
- <span dir="ltr">[ResultTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/ResultTests.cs)</span>
- <span dir="ltr">[BookingHttpValidationTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingHttpValidationTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests|FullyQualifiedName~ResultTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingHttpValidationTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا تعارض قابل انتظار رزرو را در قالب <span dir="ltr">Result</span> برمی‌گردانیم؟

<details>
<summary>پاسخ پیشنهادی</summary>

رد رزرو در رقابت بر سر صندلی یکی از پاسخ‌های شناخته‌شدهٔ عملیات است. <span dir="ltr">Result</span> به لایهٔ ارائه اجازه می‌دهد کد خطای پایدار را به پاسخ مناسب تبدیل کند. شکست پیش‌بینی‌نشدهٔ وابستگی مسیر استثنا را طی می‌کند.

</details>

## حدود این مثال

زنجیره از خطاهای قابل پیش‌بینی ورودی خبر می‌دهد. رفتار سیستم در برابر استثنای فراهم‌کنندهٔ گزارش یا وابستگی داخلی را در مسیر رسیدگی به استثنا بررسی کن.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
