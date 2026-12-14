# S24 | Ticketing، Refund و بازیابی بعد از اثر خارجی

> دوره CinemaTicket — جلسه 24 از ۳۲ | هفته 6 — Payments و Saga | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md) · [جلسه بعد](../../../../perf/k6/LEARN-S25-k6-methodology.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Ticketing، Refund و بازیابی بعد از اثر خارجی» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S23](../Fulfillment.Domain/LEARN-S23-saga-state-machine.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [FulfillmentCommands.cs](FulfillmentCommands.cs) — عبارت جست‌وجو: `var outcome = claim.Effect switch`
2. [TicketIssuer.cs](../../Ticketing/Ticketing.Application/TicketIssuer.cs)
3. [TicketingStore.cs](../../Ticketing/Ticketing.Infrastructure/TicketingStore.cs)
4. [TicketIssuance.cs](../../Ticketing/Ticketing.Domain/TicketIssuance.cs)
5. [PaymentRefunds.cs](../../Payments/Payments.Infrastructure/PaymentRefunds.cs)
6. [FulfillmentStore.cs](../Fulfillment.Infrastructure/FulfillmentStore.cs)

## تحلیل پیاده‌سازی و Trade-off

Handler ابتدا job را claim می‌کند، سپس Ticketing یا Refund را خارج از تراکنش claim فراخوانی می‌کند و در آخر Finish را ثبت می‌کند. اگر مقصد commit کند ولی Finish شکست بخورد، replay با همان OperationId باید اثر قبلی را بشناسد. Ticketing ابتدا confirmation متعلق به همان payment را از Booking می‌خواند و issuance و ticketها را در یک transaction ثبت می‌کند؛ replay تنها با tuple و مجموعه seat یکسان پذیرفته می‌شود.

Refund خودش یک اثر جدید جبرانی است نه rollback تراکنش capture. PaymentRefunds claim با RefundId پایدار را ذخیره، receipt شبیه‌ساز را بررسی و سپس completion را ثبت می‌کند. Timeout-after-effects باید همان receipt را بازیابی کند. Fence تنها Finish قدیمی را رد می‌کند؛ identity مقصد مانع duplication اثر می‌شود.

این الگو در تست broker با trigger شکست ثبت terminal state پس از ticket commit بررسی شده است.

## قطعه‌ای از سورس

گزیده واقعی از [FulfillmentCommands.cs](FulfillmentCommands.cs) در ZIP مبنا؛ شماره خطوط 41–52 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

سناریوی `Fulfillment_issues_tickets_or_recovers_late_refund_after_restart` را بخوان. مسیر trigger، restart و افزایش fence را دنبال کن؛ تعداد issuance و ticket و seat IDs را بررسی کن. در سناریوی late capture تعداد refund و simulator effect را مقایسه کن.

**معیار مشاهده/پذیرش تمرین:** seat set بلیت‌ها دقیقاً برابر رزرو و تعداد اثر refund در شبیه‌ساز یک باشد؛ operation identity ثابت بماند.

### تست‌های مرجع

- [TicketingPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/TicketingPostgresTests.cs)
- [PaymentRefundPostgresTests.cs](../../../../tests/CinemaTicket.IntegrationTests/PaymentRefundPostgresTests.cs)
- [FulfillmentBrokerTests.cs](../../../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~TicketingPostgresTests|FullyQualifiedName~PaymentRefundPostgresTests|FullyQualifiedName~FulfillmentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر Ticketing موفق شود و Saga crash کند چه می‌شود؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

lease منقضی و job با همان operation claim می‌شود؛ Ticketing AlreadyIssued برمی‌گرداند و Saga می‌تواند terminal شود.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

این تست تزریق خطای ثبت state است، نه ادعای همه failureهای شبکه یا gateway واقعی.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
