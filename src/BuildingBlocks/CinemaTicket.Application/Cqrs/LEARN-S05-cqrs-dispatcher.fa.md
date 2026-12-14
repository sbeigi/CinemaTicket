<div dir="rtl" lang="fa">

# جداسازی مسیر خواندن و نوشتن با <span dir="ltr">CQRS</span> · <span dir="ltr">S05</span>

> جلسهٔ ۵ از ۳۲ · هفتهٔ ۲، لایهٔ کاربرد و ذخیره‌سازی · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) · [جلسه بعد](LEARN-S06-validation-result-pipeline.fa.md)

## مسئلهٔ این جلسه

یک درخواستِ نمایش اطلاعات سانس چه فرقی با درخواستِ ساخت سانس دارد؟ در این درس، مسیر هر دو را از <span dir="ltr">HTTP</span> تا اجرا دنبال می‌کنی و می‌بینی جداسازی آن‌ها چگونه فهم وظیفهٔ هر بخش را ساده‌تر می‌کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../CinemaTicket.SharedKernel/Domain/LEARN-S04-domain-events-snapshots.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[Dispatchers.cs](Dispatchers.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`class CommandDispatcher`</span>
2. <span dir="ltr">[Contracts.cs](Contracts.cs)</span>
3. <span dir="ltr">[RequestPipeline.cs](RequestPipeline.cs)</span>
4. <span dir="ltr">[Screenings.cs](../../../Modules/Scheduling/Scheduling.Application/Screenings.cs)</span>
5. <span dir="ltr">[CQRS-Dispatcher.md](../../../../docs/CQRS-Dispatcher.md)</span>

## سازوکار و دلیل انتخاب

<span dir="ltr">CQRS</span> در <span dir="ltr">CinemaTicket</span> برای خواندن و تغییر دادن وضعیت دو نوع درخواست تعریف می‌کند. <span dir="ltr">Dispatcher</span> بر اساس نوع درخواست، رسیدگی‌کنندهٔ آن را در محدودهٔ جاری پیدا می‌کند. رابط‌های نوع‌دار کمک می‌کنند نوع نتیجه از پیش معلوم باشد. این جداسازی با همان پایگاه داده هم قابل استفاده است.

<span dir="ltr">`RequestPipeline`</span> ابتدا بررسی می‌کند که دقیقاً یک رسیدگی‌کننده ثبت شده باشد و سپس رفتارهای مشترک را دور اجرای آن می‌چیند. نبودن یا چندبار ثبت شدن رسیدگی‌کننده، خطای پیکربندی است. در <span dir="ltr">`CreateScreeningHandler`</span> ببین گرفتن چیدمان، ساخت سانس و ذخیرهٔ آن چگونه بدون وابستگی به جزئیات <span dir="ltr">HTTP</span> کنار هم قرار گرفته‌اند.

فراخوانی مستقیم یک سرویس از مسیر <span dir="ltr">HTTP</span> می‌تواند برای بخش کوچکی با رفتار مشترک کم ساده‌تر باشد. مزیت <span dir="ltr">Dispatcher</span> در این پروژه آن است که اعتبارسنجی، ثبت رویدادهای اجرایی و الگوی فراخوانی در چندین درخواست تکرار نمی‌شوند. هنگام خواندن مسیر، مسئولیت هدایت درخواست را از مسئولیت اجرای عملیات جدا نگه دار.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[Dispatchers.cs](Dispatchers.cs)</span> در نسخهٔ پایه است (خط‌های ۸–۱۹). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

یک درخواست خواندنی موجود را از مسیر <span dir="ltr">HTTP</span> تا <span dir="ltr">Dispatcher</span>، رسیدگی‌کننده و لایهٔ داده دنبال کن. سپس در یک تست آموزشی همان رسیدگی‌کننده را دوبار ثبت کن و پیش از اجرا بگو خطا در کدام مرحله رخ می‌دهد.

**نتیجهٔ مورد انتظار**

در حالت معتبر، نوع نتیجه باید با قرارداد درخواست سازگار باشد. در ثبت تکراری، خطای پیکربندی باید پیش از اجرای عملیات رخ دهد.

### تست‌های مرتبط

- <span dir="ltr">[CqrsDispatcherTests.cs](../../../../tests/CinemaTicket.UnitTests/Application/CqrsDispatcherTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~CqrsDispatcherTests"
```

</div>

## پرسش برای سنجش فهم

آیا برای پیاده‌سازی <span dir="ltr">CQRS</span> به پایگاه دادهٔ جدا برای خواندن نیاز داریم؟

<details>
<summary>پاسخ پیشنهادی</summary>

راه خواندن و راه تغییر وضعیت می‌توانند قراردادها و رسیدگی‌کننده‌های جدا داشته باشند و همچنان از یک پایگاه داده استفاده کنند. جداکردن محل ذخیره‌سازی یک تصمیم دیگر است که به نیاز مقیاس و سازگاری وابسته است.

</details>

## حدود این مثال

تراکنش هر عملیات را در لایهٔ ذخیره‌سازی بررسی کن. عبور یک فرمان از <span dir="ltr">Dispatcher</span> به‌خودی‌خود برای آن تراکنش ایجاد نمی‌کند.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
