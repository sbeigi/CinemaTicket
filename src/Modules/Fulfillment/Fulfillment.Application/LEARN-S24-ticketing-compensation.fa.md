<div dir="rtl" lang="fa">

# <span dir="ltr">S24</span> | <span dir="ltr">Ticketing</span>، <span dir="ltr">Refund</span> و بازیابی بعد از اثر خارجی

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 24 از ۳۲ | هفته 6 — <span dir="ltr">Payments</span> و <span dir="ltr">Saga</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) · [جلسه بعد](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Ticketing</span>، <span dir="ltr">Refund</span> و بازیابی بعد از اثر خارجی» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S23](../Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[FulfillmentCommands.cs](FulfillmentCommands.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`var outcome = claim.Effect switch`</span>
2. <span dir="ltr">[TicketIssuer.cs](../../Ticketing/Ticketing.Application/TicketIssuer.cs)</span>
3. <span dir="ltr">[TicketingStore.cs](../../Ticketing/Ticketing.Infrastructure/TicketingStore.cs)</span>
4. <span dir="ltr">[TicketIssuance.cs](../../Ticketing/Ticketing.Domain/TicketIssuance.cs)</span>
5. <span dir="ltr">[PaymentRefunds.cs](../../Payments/Payments.Infrastructure/PaymentRefunds.cs)</span>
6. <span dir="ltr">[FulfillmentStore.cs](../Fulfillment.Infrastructure/FulfillmentStore.cs)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Handler</span> ابتدا <span dir="ltr">job</span> را <span dir="ltr">claim</span> می‌کند، سپس <span dir="ltr">Ticketing</span> یا <span dir="ltr">Refund</span> را خارج از تراکنش <span dir="ltr">claim</span> فراخوانی می‌کند و در آخر <span dir="ltr">Finish</span> را ثبت می‌کند. اگر مقصد <span dir="ltr">commit</span> کند ولی <span dir="ltr">Finish</span> شکست بخورد، <span dir="ltr">replay</span> با همان <span dir="ltr">OperationId</span> باید اثر قبلی را بشناسد. <span dir="ltr">Ticketing</span> ابتدا <span dir="ltr">confirmation</span> متعلق به همان <span dir="ltr">payment</span> را از <span dir="ltr">Booking</span> می‌خواند و <span dir="ltr">issuance</span> و <span dir="ltr">ticket</span>ها را در یک <span dir="ltr">transaction</span> ثبت می‌کند؛ <span dir="ltr">replay</span> تنها با <span dir="ltr">tuple</span> و مجموعه <span dir="ltr">seat</span> یکسان پذیرفته می‌شود.

<span dir="ltr">Refund</span> خودش یک اثر جدید جبرانی است نه <span dir="ltr">rollback</span> تراکنش <span dir="ltr">capture</span>. <span dir="ltr">PaymentRefunds claim</span> با <span dir="ltr">RefundId</span> پایدار را ذخیره، <span dir="ltr">receipt</span> شبیه‌ساز را بررسی و سپس <span dir="ltr">completion</span> را ثبت می‌کند. <span dir="ltr">Timeout-after-effects</span> باید همان <span dir="ltr">receipt</span> را بازیابی کند. <span dir="ltr">Fence</span> تنها <span dir="ltr">Finish</span> قدیمی را رد می‌کند؛ <span dir="ltr">identity</span> مقصد مانع <span dir="ltr">duplication</span> اثر می‌شود.

این الگو در تست <span dir="ltr">broker</span> با <span dir="ltr">trigger</span> شکست ثبت <span dir="ltr">terminal state</span> پس از <span dir="ltr">ticket commit</span> بررسی شده است.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[FulfillmentCommands.cs](FulfillmentCommands.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 41–52 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

سناریوی <span dir="ltr">`Fulfillment_issues_tickets_or_recovers_late_refund_after_restart`</span> را بخوان. مسیر <span dir="ltr">trigger</span>، <span dir="ltr">restart</span> و افزایش <span dir="ltr">fence</span> را دنبال کن؛ تعداد <span dir="ltr">issuance</span> و <span dir="ltr">ticket</span> و <span dir="ltr">seat IDs</span> را بررسی کن. در سناریوی <span dir="ltr">late capture</span> تعداد <span dir="ltr">refund</span> و <span dir="ltr">simulator effect</span> را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** <span dir="ltr">seat set</span> بلیت‌ها دقیقاً برابر رزرو و تعداد اثر <span dir="ltr">refund</span> در شبیه‌ساز یک باشد؛ <span dir="ltr">operation identity</span> ثابت بماند.

### تست‌های مرجع

- <span dir="ltr">[TicketingPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/TicketingPostgresTests.cs)</span>
- <span dir="ltr">[PaymentRefundPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentRefundPostgresTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~TicketingPostgresTests|FullyQualifiedName~PaymentRefundPostgresTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر <span dir="ltr">Ticketing</span> موفق شود و <span dir="ltr">Saga crash</span> کند چه می‌شود؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

<span dir="ltr">lease</span> منقضی و <span dir="ltr">job</span> با همان <span dir="ltr">operation claim</span> می‌شود؛ <span dir="ltr">Ticketing AlreadyIssued</span> برمی‌گرداند و <span dir="ltr">Saga</span> می‌تواند <span dir="ltr">terminal</span> شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

این تست تزریق خطای ثبت <span dir="ltr">state</span> است، نه ادعای همه <span dir="ltr">failure</span>های شبکه یا <span dir="ltr">gateway</span> واقعی.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
