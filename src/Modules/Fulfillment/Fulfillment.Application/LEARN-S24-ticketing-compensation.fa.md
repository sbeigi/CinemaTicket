<div dir="rtl" lang="fa">

# صدور بلیت، جبران پرداخت و بازیابی پس از ثبت اثر · <span dir="ltr">S24</span>

> جلسهٔ ۲۴ از ۳۲ · هفتهٔ ۶، پرداخت و هماهنگی خرید · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) · [جلسه بعد](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md)

## مسئلهٔ این جلسه

ممکن است <span dir="ltr">Ticketing</span> بلیت‌ها را ثبت کند و پردازش‌گر پیش از ثبت پایان کار از کار بیفتد. وقتی همان کار دوباره از صف برداشته می‌شود، چگونه می‌توان اثر قبلی را شناخت و بلیت تازه نساخت؟

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[FulfillmentCommands.cs](FulfillmentCommands.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`var outcome = claim.Effect switch`</span>
2. <span dir="ltr">[TicketIssuer.cs](../../Ticketing/Ticketing.Application/TicketIssuer.cs)</span>
3. <span dir="ltr">[TicketingStore.cs](../../Ticketing/Ticketing.Infrastructure/TicketingStore.cs)</span>
4. <span dir="ltr">[TicketIssuance.cs](../../Ticketing/Ticketing.Domain/TicketIssuance.cs)</span>
5. <span dir="ltr">[PaymentRefunds.cs](../../Payments/Payments.Infrastructure/PaymentRefunds.cs)</span>
6. <span dir="ltr">[FulfillmentStore.cs](../Fulfillment.Infrastructure/FulfillmentStore.cs)</span>

## سازوکار و دلیل انتخاب

رسیدگی‌کننده ابتدا کار را می‌گیرد، بیرون از تراکنش دریافت کار به مقصد می‌رود و سپس پایان را ثبت می‌کند. <span dir="ltr">Ticketing</span> تأیید رزروی را می‌خواند که به همان پرداخت تعلق دارد. صدور و بلیت‌ها در یک تراکنش ذخیره می‌شوند و تکرار با شناسهٔ ثابت، تنها در صورت سازگاری اطلاعات رزرو و مجموعهٔ صندلی‌ها پذیرفته می‌شود.

بازپرداخت یک عملیات جبرانی مستقل است. در این مسیر، شناسهٔ پایدار بازپرداخت و رسید شبیه‌ساز کمک می‌کنند اثر ثبت‌شده پس از قطع پاسخ پیدا شود. شمارهٔ نسل از ثبت پایان توسط مالک قدیمی جلوگیری می‌کند، ولی تشخیص درخواست تکراری در مقصد با هویت عملیات انجام می‌شود.

در تست مبتنی بر <span dir="ltr">RabbitMQ</span> پس از ثبت بلیت، خطایی در ثبت وضعیت نهایی تزریق می‌شود. مشاهدهٔ مهم این است که پس از راه‌اندازی دوباره، رکورد وضعیت به پایان برسد و تعداد بلیت‌ها همان تعداد مورد انتظار بماند.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[FulfillmentCommands.cs](FulfillmentCommands.cs)</span> در نسخهٔ پایه است (خط‌های ۴۱–۵۲). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

<div dir="ltr" align="left">

```csharp
    var outcome = claim.Effect switch
    {
        FulfillmentEffect.IssueTickets => await IssueAsync(claim, cancellationToken),
        FulfillmentEffect.RefundPayment => await RefundAsync(claim, cancellationToken),
        _ => throw new InvalidOperationException("The claimed fulfillment operation is unsupported.")
    };
    await store.FinishAsync(claim, outcome, cancellationToken);
    return Result<Guid>.Success(claim.OperationId);
}

private async Task<FulfillmentWorkOutcome> IssueAsync(FulfillmentClaim claim, CancellationToken token) =>
    (await tickets.IssueAsync(claim.OperationId, claim.ReservationId, claim.PaymentId, token)) switch
```

</div>

## تمرین و روش سنجش

تست <span dir="ltr">`Fulfillment_issues_tickets_or_recovers_late_refund_after_restart`</span> را دنبال کن. برای مسیر موفق، محل تزریق شکست، تغییر شمارهٔ نسل و تعداد بلیت‌ها را یادداشت کن. برای برداشت دیرهنگام، رسید بازپرداخت و تعداد اثرهای شبیه‌ساز را مقایسه کن.

**نتیجهٔ مورد انتظار**

مجموعهٔ صندلی‌های بلیت باید دقیقاً برابر مجموعهٔ رزرو باشد و فقط یک اثر بازپرداخت در شبیه‌ساز ثبت شود. ثابت‌ماندن شناسهٔ عملیات را هم بررسی کن.

### تست‌های مرتبط

- <span dir="ltr">[TicketingPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/TicketingPostgresTests.cs)</span>
- <span dir="ltr">[PaymentRefundPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentRefundPostgresTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~TicketingPostgresTests|FullyQualifiedName~PaymentRefundPostgresTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

اگر صدور بلیت ثبت شود و پردازش‌گر پیش از ثبت پایان کار متوقف شود، چه می‌شود؟

<details>
<summary>پاسخ پیشنهادی</summary>

کار پس از انقضای اجاره دوباره گرفته می‌شود. شناسهٔ عملیات ثابت می‌ماند و <span dir="ltr">Ticketing</span> صدور قبلی را برای همان اطلاعات پیدا می‌کند. سپس پردازش‌گر جدید می‌تواند پایان کار را ثبت کند.

</details>

## حدود این مثال

این سناریو شکست ثبت وضعیت پس از انجام اثر را بررسی می‌کند. تعمیم آن به دیگر اختلال‌های شبکه یا درگاه واقعی به آزمایش جدا نیاز دارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
