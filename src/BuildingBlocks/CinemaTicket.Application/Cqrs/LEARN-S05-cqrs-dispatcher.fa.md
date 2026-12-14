# S05 | CQRS و Dispatcher

> دوره CinemaTicket — جلسه 05 از ۳۲ | هفته 2 — Application و Persistence | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) · [جلسه بعد](LEARN-S06-validation-result-pipeline.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «CQRS و Dispatcher» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S04](../../CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [Dispatchers.cs](Dispatchers.cs) — عبارت جست‌وجو: `class CommandDispatcher`
2. [Contracts.cs](Contracts.cs)
3. [RequestPipeline.cs](RequestPipeline.cs)
4. [Screenings.cs](../../../Modules/Scheduling/Scheduling.Application/Screenings.cs)
5. [CQRS-Dispatcher.md](../../../../docs/CQRS-Dispatcher.md)

## تحلیل پیاده‌سازی و Trade-off

CQRS در این پروژه جداسازی مسیر command و query است، نه الزام دو دیتابیس یا Event Sourcing. Handler عملیات مشخصی را اجرا می‌کند و Dispatcher resolution را در scope جاری انجام می‌دهد. قراردادهای generic نتیجه typed دارند و فراخوانی handler از pipeline مشترک عبور می‌کند.

در `RequestPipeline` ابتدا دقیقاً یک handler resolve می‌شود. صفر یا بیش از یک handler خطای پیکربندی است؛ رفتارها از DI گرفته و از انتها به ابتدا زنجیره می‌شوند. در `CreateScreeningHandler` می‌توان قرارداد Catalog، ساخت Aggregate و فراخوانی Store را از لایه HTTP جدا دید.

جایگزین مستقیم endpoint-to-service برای سیستم کوچک ساده‌تر است؛ pipeline وقتی logging و validation تکرارشونده و قرارداد ثابت داریم ارزش دارد.

## قطعه‌ای از سورس

گزیده واقعی از [Dispatchers.cs](Dispatchers.cs) در ZIP مبنا؛ شماره خطوط 8–19 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

```csharp
internal sealed class CommandDispatcher(RequestPipeline pipeline) : ICommandDispatcher
{
    public Task<Result> DispatchAsync(ICommand command, CancellationToken cancellationToken = default) =>
        DispatchPlan<ICommand, Result>.Execute(pipeline, command, cancellationToken);

    public Task<Result<T>> DispatchAsync<T>(ICommand<T> command, CancellationToken cancellationToken = default) where T : notnull =>
        DispatchPlan<ICommand<T>, Result<T>>.Execute(pipeline, command, cancellationToken);
}

internal sealed class QueryDispatcher(RequestPipeline pipeline) : IQueryDispatcher
{
    public Task<Result<T>> DispatchAsync<T>(IQuery<T> query, CancellationToken cancellationToken = default) where T : notnull =>
```

## آزمایش و تمرین عملی

یک query کوچک موجود را از endpoint تا handler و store دنبال کن. در تست آزمایشی handler را دوبار ثبت کن و پیش از اجرا نوع خطای مورد انتظار را مشخص کن.

**معیار مشاهده/پذیرش تمرین:** ثبت چند handler منجر به خطای پیکربندی شود و query معتبر Result typed بدهد.

### تست‌های مرجع

- [CqrsDispatcherTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا CQRS یعنی query حتماً از دیتابیس جدا می‌خواند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ اینجا جدایی مسئولیت و مدل درخواست است، نه الزام جدایی فیزیکی storage.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

Dispatcher جایگزین مدیریت تراکنش در Store نیست و تمام commandها به شکل خودکار transaction ندارند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
