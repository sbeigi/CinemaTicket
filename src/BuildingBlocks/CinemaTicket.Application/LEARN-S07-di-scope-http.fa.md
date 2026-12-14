<div dir="rtl" lang="fa">

# <span dir="ltr">S07</span> | <span dir="ltr">DI Lifetime</span>، <span dir="ltr">Scope</span> و مرز <span dir="ltr">HTTP</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 07 از ۳۲ | هفته 2 — <span dir="ltr">Application</span> و <span dir="ltr">Persistence</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه قبل](Cqrs/LEARN-S06-validation-result-pipeline.fa.md) · [جلسه بعد](../../Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">DI Lifetime</span>، <span dir="ltr">Scope</span> و مرز <span dir="ltr">HTTP</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S06](Cqrs/LEARN-S06-validation-result-pipeline.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[DependencyInjection.cs](DependencyInjection.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`services.AddScoped<RequestPipeline>`</span>
2. <span dir="ltr">[Program.cs](../../Hosts/CinemaTicket.Api/Program.cs)</span>
3. <span dir="ltr">[BookingRegistration.cs](../../Modules/Booking/Booking.Infrastructure/BookingRegistration.cs)</span>
4. <span dir="ltr">[BookingEndpoints.cs](../../Modules/Booking/Booking.Presentation/BookingEndpoints.cs)</span>
5. <span dir="ltr">[GlobalExceptionHandler.cs](../../Hosts/CinemaTicket.Api/GlobalExceptionHandler.cs)</span>
6. <span dir="ltr">[AbortedRequestMiddleware.cs](../../Hosts/CinemaTicket.Api/AbortedRequestMiddleware.cs)</span>
7. <span dir="ltr">[FulfillmentWorker.cs](../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentWorker.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Scoped service</span> در یک <span dir="ltr">scope</span> مشترک است، نه لزوماً یک <span dir="ltr">thread</span>. <span dir="ltr">DbContext thread-safe</span> نیست؛ اجرای <span dir="ltr">Task.WhenAll</span> روی یک <span dir="ltr">context</span> می‌تواند خطای <span dir="ltr">concurrent operation</span> بدهد. در <span dir="ltr">Host</span>، <span dir="ltr">`ValidateScopes`</span> و <span dir="ltr">`ValidateOnBuild`</span> خطاهای <span dir="ltr">lifetime</span> را زودتر آشکار می‌کنند. <span dir="ltr">Worker</span> طولانی‌عمر برای هر واحد کار <span dir="ltr">scope</span> تازه می‌سازد.

<span dir="ltr">Endpoint</span> رزرو اندازه <span dir="ltr">body</span>، <span dir="ltr">JSON</span> و تعداد <span dir="ltr">header</span>ها را می‌سنجد؛ اعتبارسنجی <span dir="ltr">Application</span> بعداً اجرا می‌شود. <span dir="ltr">`GlobalExceptionHandler`</span> خطای غیرمنتظره را به <span dir="ltr">ProblemDetails</span> عمومی با <span dir="ltr">traceId</span> تبدیل می‌کند؛ جزئیات خطا برای <span dir="ltr">client</span> افشا نمی‌شود. <span dir="ltr">`AbortedRequestMiddleware`</span> و <span dir="ltr">token</span>ها را همراه <span dir="ltr">handler</span> مطالعه کن.

جایگزین <span dir="ltr">Service Locator</span> عمومی، تزریق صریح وابستگی است؛ <span dir="ltr">Dispatcher</span> فقط برای <span dir="ltr">resolution handler scoped</span> به <span dir="ltr">provider</span> نیاز دارد.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[DependencyInjection.cs](DependencyInjection.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 12–23 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

با دو <span dir="ltr">scope</span>، دو <span dir="ltr">instance</span> از <span dir="ltr">DbContext</span> را <span dir="ltr">resolve</span> و با <span dir="ltr">ReferenceEquals</span> مقایسه کن. سپس درخواست نامعتبر رزرو را در تست <span dir="ltr">HTTP</span> دنبال کن و محل تبدیل <span dir="ltr">Error</span> به <span dir="ltr">status</span> را بیاب.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">context</span> دو <span dir="ltr">scope</span> متفاوت باشد؛ <span dir="ltr">validation</span> و <span dir="ltr">HTTP mapping</span> را تفکیک کن.

### تست‌های مرجع

- <span dir="ltr">[ApiEndpointTests.cs](../../../tests/CinemaTicket.IntegrationTests/ApiEndpointTests.cs)</span>
- <span dir="ltr">[CqrsDispatcherTests.cs](../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>
- <span dir="ltr">[BookingHttpValidationTests.cs](../../../tests/CinemaTicket.IntegrationTests/BookingHttpValidationTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~ApiEndpointTests|FullyQualifiedName~BookingHttpValidationTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا <span dir="ltr">BackgroundService</span> نباید <span dir="ltr">DbContext</span> را در <span dir="ltr">constructor</span> بگیرد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

سرویس <span dir="ltr">hosted</span> طولانی‌عمر است و <span dir="ltr">context scoped</span> نباید <span dir="ltr">captive dependency</span> شود؛ <span dir="ltr">scope</span> تازه برای هر عملیات لازم است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">X-Actor-Id</span> صرفاً هویت آزمایشی است و امنیت واقعی ایجاد نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
