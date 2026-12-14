# S32 | مصاحبه نهایی و دفاع از کل معماری

> دوره CinemaTicket — جلسه 32 از ۳۲ | هفته 8 — System Design و مصاحبه | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S31-capacity-risk.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «مصاحبه نهایی و دفاع از کل معماری» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S31](LEARN-S31-capacity-risk.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [INTERVIEW-GUIDE.fa.md](INTERVIEW-GUIDE.fa.md)
2. [STUDY-ROADMAP.fa.md](STUDY-ROADMAP.fa.md)
3. [ARCHITECTURE.md](../ARCHITECTURE.md)
4. [PHASE-07-FINAL-AUDIT.md](../phases/PHASE-07-FINAL-AUDIT.md)
5. [KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md)

## تحلیل پیاده‌سازی و Trade-off

مصاحبه نهایی باید توان تحلیل سیستم را بسنجد، نه حفظ اصطلاحات. در ۵ دقیقه مسیر خرید را رسم کن و مالک state و commit هر ماژول را مشخص کن. سپس سه invariant را با نام کلاس، SQL constraint یا test واقعی دفاع کن. مثال failure را از نقطه دقیق شکست تا recovery شرح بده.

سه سطح پاسخ: Senior باید کد و failure را توضیح دهد؛ Tech Lead باید trade-off، test strategy و راه تکامل را مشخص کند؛ Architect باید consistency و operational limitations و هزینه تغییر مرزها را تحلیل کند. اگر پاسخ قطعی نیست، فرضیات و evidence لازم را صریح بیان کن.

ساختار پاسخ تمرینی: مسئله → invariant → تصمیم → دلیل رد گزینه‌ها → failure → recovery → evidence → limitation. پاسخ ۲ تا ۳ دقیقه‌ای بهتر از فهرست طولانی نام فناوری‌هاست.

## آزمایش و تمرین عملی

بدون کمک AI، جریان capture دیرهنگام و refund، رقابت صندلی، replay پس از timeout و broker outage را توضیح بده. یک diagram و یک ADR بنویس. بعد از پاسخ، راهنمای مصاحبه موجود را باز کن و شکاف‌های دانش را ثبت کن.

**معیار مشاهده/پذیرش تمرین:** برای هر invariant یک محل کد یا تست و یک failure/recovery واقعی معرفی شود.

### تست‌های مرجع

- [BookingPostgresConcurrencyTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)
- [OutboxDeliveryRecoveryTests.cs](../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)
- [FulfillmentBrokerTests.cs](../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~FulfillmentBrokerTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر مجبور به حذف یک abstraction باشی چه می‌کنی؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

ابتدا invariant و هزینه را مشخص می‌کنم؛ مثلاً Dispatcher را تنها در صورت حفظ رفتار validation/logging و کاهش پیچیدگی جایگزین می‌کنم و regression می‌گیرم.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

پایان دوره زمانی است که بتوانی مستقل توضیح، تغییر و آزمایش کنی؛ نه فقط همه فایل‌ها را خوانده باشی.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.
