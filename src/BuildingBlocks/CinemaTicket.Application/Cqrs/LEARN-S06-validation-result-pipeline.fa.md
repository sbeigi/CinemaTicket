# S06 | Pipeline، FluentValidation و Result Pattern

> دوره CinemaTicket — جلسه 06 از ۳۲ | هفته 2 — Application و Persistence | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](LEARN-S05-cqrs-dispatcher.fa.md) · [جلسه بعد](../LEARN-S07-di-scope-http.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Pipeline، FluentValidation و Result Pattern» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S05](LEARN-S05-cqrs-dispatcher.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [PipelineBehaviors.cs](PipelineBehaviors.cs) — عبارت جست‌وجو: `foreach (var validator`
2. [DependencyInjection.cs](../DependencyInjection.cs)
3. [RequestPipeline.cs](RequestPipeline.cs)
4. [ResultOfT.cs](../Results/ResultOfT.cs)
5. [Error.cs](../Results/Error.cs)
6. [BookingContracts.cs](../../../Modules/Booking/Booking.Application/BookingContracts.cs)

## تحلیل پیاده‌سازی و Trade-off

ترتیب ثبت Behaviorها logging، performance و validation است؛ ساخت زنجیره معکوس باعث می‌شود اولین behavior بیرونی‌ترین wrapper باشد. Validation تمام validatorهای همان درخواست را async اجرا و خطاها را به `ValidationFailure` تبدیل می‌کند. در صورت خطا handler فراخوانی نمی‌شود. ثبت validator در DI به‌تنهایی اجرای validation نیست.

Result برای شکست‌های قابل انتظار کسب‌وکار است؛ Exception برای خطای غیرمنتظره یا قرارداد نادرست داخلی. کد خطای پایدار از متن انسانی مستقل است. Result generic با response typed سازگار است و mapping HTTP در Presentation باقی می‌ماند.

در حلقه validatorها، اجرای ترتیبی از اجرای هم‌زمان validatorهایی که وابستگی scoped مشترک دارند جلوگیری می‌کند. ترتیب و cancellation را در تست دنبال کن.

## قطعه‌ای از سورس

گزیده واقعی از [PipelineBehaviors.cs](PipelineBehaviors.cs) در ZIP مبنا؛ شماره خطوط 50–61 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

یک validation نامعتبر مثل GUID خالی به command بده و با تست اثبات کن handler اجرا نمی‌شود. سپس یک خطای مدل بدون PropertyName را بررسی کن و انتظار `$model` را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** برای validation failure نتیجه ناموفق و تعداد فراخوانی handler صفر باشد.

### تست‌های مرجع

- [CqrsDispatcherTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)
- [ResultTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/ResultTests.cs)
- [BookingHttpValidationTests.cs](../../../../tests/CinemaTicket.IntegrationTests/BookingHttpValidationTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests|FullyQualifiedName~ResultTests"
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingHttpValidationTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا همه خطاها Exception نیستند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

Conflict و validation مسیر عادی قابل انتظار هستند؛ Result امکان مدیریت صریح آن‌ها را بدون stack unwind به caller می‌دهد.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

Pipeline تضمین نمی‌کند تمام logging providerها بی‌خطا باشند؛ خطای غیرمنتظره همچنان مسیر ExceptionHandler دارد.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
