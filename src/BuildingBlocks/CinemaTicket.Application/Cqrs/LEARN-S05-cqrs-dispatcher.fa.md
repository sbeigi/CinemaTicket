<div dir="rtl" lang="fa">

# <span dir="ltr">S05</span> | <span dir="ltr">CQRS</span> و <span dir="ltr">Dispatcher</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 05 از ۳۲ | هفته 2 — <span dir="ltr">Application</span> و <span dir="ltr">Persistence</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) · [جلسه بعد](LEARN-S06-validation-result-pipeline.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">CQRS</span> و <span dir="ltr">Dispatcher</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S04](../../CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[Dispatchers.cs](Dispatchers.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`class CommandDispatcher`</span>
2. <span dir="ltr">[Contracts.cs](Contracts.cs)</span>
3. <span dir="ltr">[RequestPipeline.cs](RequestPipeline.cs)</span>
4. <span dir="ltr">[Screenings.cs](../../../Modules/Scheduling/Scheduling.Application/Screenings.cs)</span>
5. <span dir="ltr">[CQRS-Dispatcher.md](../../../../docs/CQRS-Dispatcher.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">CQRS</span> در این پروژه جداسازی مسیر <span dir="ltr">command</span> و <span dir="ltr">query</span> است، نه الزام دو دیتابیس یا <span dir="ltr">Event Sourcing</span>. <span dir="ltr">Handler</span> عملیات مشخصی را اجرا می‌کند و <span dir="ltr">Dispatcher resolution</span> را در <span dir="ltr">scope</span> جاری انجام می‌دهد. قراردادهای <span dir="ltr">generic</span> نتیجه <span dir="ltr">typed</span> دارند و فراخوانی <span dir="ltr">handler</span> از <span dir="ltr">pipeline</span> مشترک عبور می‌کند.

در <span dir="ltr">`RequestPipeline`</span> ابتدا دقیقاً یک <span dir="ltr">handler resolve</span> می‌شود. صفر یا بیش از یک <span dir="ltr">handler</span> خطای پیکربندی است؛ رفتارها از <span dir="ltr">DI</span> گرفته و از انتها به ابتدا زنجیره می‌شوند. در <span dir="ltr">`CreateScreeningHandler`</span> می‌توان قرارداد <span dir="ltr">Catalog</span>، ساخت <span dir="ltr">Aggregate</span> و فراخوانی <span dir="ltr">Store</span> را از لایه <span dir="ltr">HTTP</span> جدا دید.

جایگزین مستقیم <span dir="ltr">endpoint-to-service</span> برای سیستم کوچک ساده‌تر است؛ <span dir="ltr">pipeline</span> وقتی <span dir="ltr">logging</span> و <span dir="ltr">validation</span> تکرارشونده و قرارداد ثابت داریم ارزش دارد.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[Dispatchers.cs](Dispatchers.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 8–19 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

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

</div>

## آزمایش و تمرین عملی

یک <span dir="ltr">query</span> کوچک موجود را از <span dir="ltr">endpoint</span> تا <span dir="ltr">handler</span> و <span dir="ltr">store</span> دنبال کن. در تست آزمایشی <span dir="ltr">handler</span> را دوبار ثبت کن و پیش از اجرا نوع خطای مورد انتظار را مشخص کن.

**معیار مشاهده/پذیرش تمرین:** ثبت چند <span dir="ltr">handler</span> منجر به خطای پیکربندی شود و <span dir="ltr">query</span> معتبر <span dir="ltr">Result typed</span> بدهد.

### تست‌های مرجع

- <span dir="ltr">[CqrsDispatcherTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">CQRS</span> یعنی <span dir="ltr">query</span> حتماً از دیتابیس جدا می‌خواند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ اینجا جدایی مسئولیت و مدل درخواست است، نه الزام جدایی فیزیکی <span dir="ltr">storage</span>.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

<span dir="ltr">Dispatcher</span> جایگزین مدیریت تراکنش در <span dir="ltr">Store</span> نیست و تمام <span dir="ltr">command</span>ها به شکل خودکار <span dir="ltr">transaction</span> ندارند.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
