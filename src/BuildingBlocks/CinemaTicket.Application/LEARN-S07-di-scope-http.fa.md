# S07 | DI Lifetime، Scope و مرز HTTP

> دوره CinemaTicket — جلسه 07 از ۳۲ | هفته 2 — Application و Persistence | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../LEARNING.fa.md) · [جلسه قبل](Cqrs/LEARN-S06-validation-result-pipeline.fa.md) · [جلسه بعد](../../Modules/Catalog/Catalog.Infrastructure/Persistence/Configurations/LEARN-S08-ef-mapping-migrations.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «DI Lifetime، Scope و مرز HTTP» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S06](Cqrs/LEARN-S06-validation-result-pipeline.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [DependencyInjection.cs](DependencyInjection.cs) — عبارت جست‌وجو: `services.AddScoped<RequestPipeline>`
2. [Program.cs](../../Hosts/CinemaTicket.Api/Program.cs)
3. [BookingRegistration.cs](../../Modules/Booking/Booking.Infrastructure/BookingRegistration.cs)
4. [BookingEndpoints.cs](../../Modules/Booking/Booking.Presentation/BookingEndpoints.cs)
5. [GlobalExceptionHandler.cs](../../Hosts/CinemaTicket.Api/GlobalExceptionHandler.cs)
6. [AbortedRequestMiddleware.cs](../../Hosts/CinemaTicket.Api/AbortedRequestMiddleware.cs)
7. [FulfillmentWorker.cs](../../Modules/Fulfillment/Fulfillment.Infrastructure/FulfillmentWorker.cs)

## تحلیل پیاده‌سازی و Trade-off

Scoped service در یک scope مشترک است، نه لزوماً یک thread. DbContext thread-safe نیست؛ اجرای Task.WhenAll روی یک context می‌تواند خطای concurrent operation بدهد. در Host، `ValidateScopes` و `ValidateOnBuild` خطاهای lifetime را زودتر آشکار می‌کنند. Worker طولانی‌عمر برای هر واحد کار scope تازه می‌سازد.

Endpoint رزرو اندازه body، JSON و تعداد headerها را می‌سنجد؛ اعتبارسنجی Application بعداً اجرا می‌شود. `GlobalExceptionHandler` خطای غیرمنتظره را به ProblemDetails عمومی با traceId تبدیل می‌کند؛ جزئیات خطا برای client افشا نمی‌شود. `AbortedRequestMiddleware` و tokenها را همراه handler مطالعه کن.

جایگزین Service Locator عمومی، تزریق صریح وابستگی است؛ Dispatcher فقط برای resolution handler scoped به provider نیاز دارد.

## قطعه‌ای از سورس

گزیده واقعی از [DependencyInjection.cs](DependencyInjection.cs) در ZIP مبنا؛ شماره خطوط 12–23 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

با دو scope، دو instance از DbContext را resolve و با ReferenceEquals مقایسه کن. سپس درخواست نامعتبر رزرو را در تست HTTP دنبال کن و محل تبدیل Error به status را بیاب.

**معیار مشاهده/پذیرش تمرین:** context دو scope متفاوت باشد؛ validation و HTTP mapping را تفکیک کن.

### تست‌های مرجع

- [ApiEndpointTests.cs](../../../tests/CinemaTicket.IntegrationTests/ApiEndpointTests.cs)
- [CqrsDispatcherTests.cs](../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)
- [BookingHttpValidationTests.cs](../../../tests/CinemaTicket.IntegrationTests/BookingHttpValidationTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~ApiEndpointTests|FullyQualifiedName~BookingHttpValidationTests"
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** چرا BackgroundService نباید DbContext را در constructor بگیرد؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

سرویس hosted طولانی‌عمر است و context scoped نباید captive dependency شود؛ scope تازه برای هر عملیات لازم است.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

X-Actor-Id صرفاً هویت آزمایشی است و امنیت واقعی ایجاد نمی‌کند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
