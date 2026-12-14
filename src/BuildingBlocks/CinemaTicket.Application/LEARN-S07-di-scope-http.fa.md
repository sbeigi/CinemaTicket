<div dir="rtl" lang="fa">

# محدودهٔ تزریق وابستگی و مرز <span dir="ltr">HTTP</span> · <span dir="ltr">S07</span>

> جلسهٔ ۷ از ۳۲ · هفتهٔ ۲، لایهٔ کاربرد و ذخیره‌سازی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه قبل](Cqrs/LEARN-S06-validation-result-pipeline.fa.md) · [جلسه بعد](../../Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)

## مسئلهٔ این جلسه

اگر دو درخواست هم‌زمان به سامانه برسند، آیا باید از یک <span dir="ltr">`DbContext`</span> استفاده کنند؟ پاسخ به طول‌عمر وابستگی‌ها مربوط است. در ادامه، از همین موضوع برای جدا کردن مسئولیت <span dir="ltr">HTTP</span>، لایهٔ کاربرد و پردازش پس‌زمینه استفاده می‌کنیم.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](Cqrs/LEARN-S06-validation-result-pipeline.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[DependencyInjection.cs](DependencyInjection.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`services.AddScoped<RequestPipeline>`</span>
2. <span dir="ltr">[Program.cs](../../Hosts/CinemaTicket.Api/Program.cs)</span>
3. <span dir="ltr">[BookingRegistration.cs](../../Modules/Booking/Booking.Infrastructure/BookingRegistration.cs)</span>
4. <span dir="ltr">[BookingEndpoints.cs](../../Modules/Booking/Booking.Presentation/BookingEndpoints.cs)</span>
5. <span dir="ltr">[GlobalExceptionHandler.cs](../../Hosts/CinemaTicket.Api/GlobalExceptionHandler.cs)</span>
6. <span dir="ltr">[AbortedRequestMiddleware.cs](../../Hosts/CinemaTicket.Api/AbortedRequestMiddleware.cs)</span>
7. <span dir="ltr">[FulfillmentWorker.cs](../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentWorker.cs)</span>

## سازوکار و دلیل انتخاب

یک سرویس <span dir="ltr">Scoped</span> در یک محدودهٔ مشخص دوباره استفاده می‌شود. آن محدوده ممکن است در طول اجرا روی چند رشته ادامه پیدا کند. <span dir="ltr">`DbContext`</span> برای اجرای هم‌زمان چند عملیات طراحی نشده است و اشتراک همان نمونه میان چند کار موازی می‌تواند خطا بدهد. میزبان با <span dir="ltr">`ValidateScopes`</span> و <span dir="ltr">`ValidateOnBuild`</span> بعضی خطاهای پیکربندی را زود آشکار می‌کند. پردازش‌گر پس‌زمینه هم برای واحد کارش محدودهٔ جدا می‌سازد.

در ورودی رزرو، خواندن بدنه، بررسی <span dir="ltr">JSON</span> و محدودیت سربرگ‌ها به <span dir="ltr">HTTP</span> تعلق دارد. اعتبارسنجی معنایی درخواست در لایهٔ کاربرد انجام می‌شود. اگر خطای پیش‌بینی‌نشده‌ای رخ دهد، <span dir="ltr">`GlobalExceptionHandler`</span> پاسخ عمومی <span dir="ltr">ProblemDetails</span> را با شناسهٔ ردیابی برمی‌گرداند. این شناسه به پیدا کردن گزارش خطا کمک می‌کند.

محدوده را با مالکیت عملیات پیوند بده. درخواست <span dir="ltr">HTTP</span> محدودهٔ خودش را دارد و یک پردازش‌گر طولانی‌عمر باید محدوده را در نقطهٔ مناسب بسازد و ببندد. در کنار این دو، مسیر <span dir="ltr">CancellationToken</span> را دنبال کن تا ببینی قطع درخواست چگونه به بخش‌هایی که می‌توانند متوقف شوند اطلاع داده می‌شود.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[DependencyInjection.cs](DependencyInjection.cs)</span> در نسخهٔ پایه است (خط‌های ۱۲–۲۳). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
    services.AddScoped<RequestPipeline>();
    services.AddScoped<ICommandDispatcher, CommandDispatcher>();
    services.AddScoped<IQueryDispatcher, QueryDispatcher>();

    services.AddScoped(typeof(IPipelineBehavior<,>), typeof(OperationLoggingBehavior<,>));
    services.AddScoped(typeof(IPipelineBehavior<,>), typeof(PerformanceBehavior<,>));
    services.AddScoped(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

    if (validatorAssemblies.Length > 0) services.AddValidatorsFromAssemblies(validatorAssemblies, ServiceLifetime.Scoped);
    return services;
}

```

</div>

## تمرین و روش سنجش

از دو محدودهٔ جدا، نمونه‌های <span dir="ltr">`DbContext`</span> بگیر و با <span dir="ltr">`ReferenceEquals`</span> مقایسه کن. سپس یک درخواست نامعتبر رزرو را در تست <span dir="ltr">HTTP</span> دنبال کن و دو نقطه را علامت بزن، یکی برای تشخیص خطا و دیگری برای تبدیل نتیجه به وضعیت <span dir="ltr">HTTP</span>.

**نتیجهٔ مورد انتظار**

نمونه‌های متعلق به دو محدوده باید متفاوت باشند. توضیحت باید نشان دهد کدام بررسی در خود <span dir="ltr">HTTP</span> و کدام در لایهٔ کاربرد انجام شده است.

### تست‌های مرتبط

- <span dir="ltr">[ApiEndpointTests.cs](../../../tests/CinemaTicket.IntegrationTests/ApiEndpointTests.cs)</span>
- <span dir="ltr">[CqrsDispatcherTests.cs](../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>
- <span dir="ltr">[BookingHttpValidationTests.cs](../../../tests/CinemaTicket.IntegrationTests/BookingHttpValidationTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~ApiEndpointTests|FullyQualifiedName~BookingHttpValidationTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

چرا <span dir="ltr">`BackgroundService`</span> نمونهٔ <span dir="ltr">`DbContext`</span> را برای همهٔ عمر خودش نگه نمی‌دارد؟

<details>
<summary>پاسخ پیشنهادی</summary>

پردازش‌گر طولانی‌عمر است و هر واحد کار به محدودهٔ مستقل نیاز دارد. نگه داشتن یک نمونه می‌تواند تغییرات واحدهای کار را در حافظه مخلوط کند یا باعث استفادهٔ هم‌زمان نامعتبر شود.

</details>

## حدود این مثال

هویت درخواست‌کننده در این آزمایشگاه با <span dir="ltr">`X-Actor-Id`</span> شبیه‌سازی می‌شود. طول‌عمر وابستگی‌ها موضوعی جدا از اعتبار هویت کاربر است.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
