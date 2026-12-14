<div dir="rtl" lang="fa">

# <span dir="ltr">S06</span> | <span dir="ltr">Pipeline</span>، <span dir="ltr">FluentValidation</span> و <span dir="ltr">Result Pattern</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 06 از ۳۲ | هفته 2 — <span dir="ltr">Application</span> و <span dir="ltr">Persistence</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S05-cqrs-dispatcher.fa.md) · [جلسه بعد](../LEARN-S07-di-scope-http.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Pipeline</span>، <span dir="ltr">FluentValidation</span> و <span dir="ltr">Result Pattern</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S05](LEARN-S05-cqrs-dispatcher.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[PipelineBehaviors.cs](PipelineBehaviors.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`foreach (var validator`</span>
2. <span dir="ltr">[DependencyInjection.cs](../DependencyInjection.cs)</span>
3. <span dir="ltr">[RequestPipeline.cs](RequestPipeline.cs)</span>
4. <span dir="ltr">[ResultOfT.cs](../Results/ResultOfT.cs)</span>
5. <span dir="ltr">[Error.cs](../Results/Error.cs)</span>
6. <span dir="ltr">[BookingContracts.cs](../../../Modules/Booking/Booking.Application/BookingContracts.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

ترتیب ثبت <span dir="ltr">Behavior</span>ها <span dir="ltr">logging</span>، <span dir="ltr">performance</span> و <span dir="ltr">validation</span> است؛ ساخت زنجیره معکوس باعث می‌شود اولین <span dir="ltr">behavior</span> بیرونی‌ترین <span dir="ltr">wrapper</span> باشد. <span dir="ltr">Validation</span> تمام <span dir="ltr">validator</span>های همان درخواست را <span dir="ltr">async</span> اجرا و خطاها را به <span dir="ltr">`ValidationFailure`</span> تبدیل می‌کند. در صورت خطا <span dir="ltr">handler</span> فراخوانی نمی‌شود. ثبت <span dir="ltr">validator</span> در <span dir="ltr">DI</span> به‌تنهایی اجرای <span dir="ltr">validation</span> نیست.

<span dir="ltr">Result</span> برای شکست‌های قابل انتظار کسب‌وکار است؛ <span dir="ltr">Exception</span> برای خطای غیرمنتظره یا قرارداد نادرست داخلی. کد خطای پایدار از متن انسانی مستقل است. <span dir="ltr">Result generic</span> با <span dir="ltr">response typed</span> سازگار است و <span dir="ltr">mapping HTTP</span> در <span dir="ltr">Presentation</span> باقی می‌ماند.

در حلقه <span dir="ltr">validator</span>ها، اجرای ترتیبی از اجرای هم‌زمان <span dir="ltr">validator</span>هایی که وابستگی <span dir="ltr">scoped</span> مشترک دارند جلوگیری می‌کند. ترتیب و <span dir="ltr">cancellation</span> را در تست دنبال کن.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[PipelineBehaviors.cs](PipelineBehaviors.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 50–61 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

یک <span dir="ltr">validation</span> نامعتبر مثل <span dir="ltr">GUID</span> خالی به <span dir="ltr">command</span> بده و با تست اثبات کن <span dir="ltr">handler</span> اجرا نمی‌شود. سپس یک خطای مدل بدون <span dir="ltr">PropertyName</span> را بررسی کن و انتظار <span dir="ltr">`$model`</span> را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** برای <span dir="ltr">validation failure</span> نتیجه ناموفق و تعداد فراخوانی <span dir="ltr">handler</span> صفر باشد.

### تست‌های مرجع

- <span dir="ltr">[CqrsDispatcherTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>
- <span dir="ltr">[ResultTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/ResultTests.cs)</span>
- <span dir="ltr">[BookingHttpValidationTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingHttpValidationTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests|FullyQualifiedName~ResultTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingHttpValidationTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا همه خطاها <span dir="ltr">Exception</span> نیستند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">Conflict</span> و <span dir="ltr">validation</span> مسیر عادی قابل انتظار هستند؛ <span dir="ltr">Result</span> امکان مدیریت صریح آن‌ها را بدون <span dir="ltr">stack unwind</span> به <span dir="ltr">caller</span> می‌دهد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">Pipeline</span> تضمین نمی‌کند تمام <span dir="ltr">logging provider</span>ها بی‌خطا باشند؛ خطای غیرمنتظره همچنان مسیر <span dir="ltr">ExceptionHandler</span> دارد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
