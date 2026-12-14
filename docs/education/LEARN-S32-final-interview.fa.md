<div dir="rtl" lang="fa">

# <span dir="ltr">S32</span> | مصاحبه نهایی و دفاع از کل معماری

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 32 از ۳۲ | هفته 8 — <span dir="ltr">System Design</span> و مصاحبه | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S31-capacity-risk.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «مصاحبه نهایی و دفاع از کل معماری» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S31](LEARN-S31-capacity-risk.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[INTERVIEW-GUIDE.fa.md](INTERVIEW-GUIDE.fa.md)</span>
2. <span dir="ltr">[STUDY-ROADMAP.fa.md](STUDY-ROADMAP.fa.md)</span>
3. <span dir="ltr">[ARCHITECTURE.md](../ARCHITECTURE.md)</span>
4. <span dir="ltr">[PHASE-07-FINAL-AUDIT.md](../phases/PHASE-07-FINAL-AUDIT.md)</span>
5. <span dir="ltr">[KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

مصاحبه نهایی باید توان تحلیل سیستم را بسنجد، نه حفظ اصطلاحات. در ۵ دقیقه مسیر خرید را رسم کن و مالک <span dir="ltr">state</span> و <span dir="ltr">commit</span> هر ماژول را مشخص کن. سپس سه <span dir="ltr">invariant</span> را با نام کلاس، <span dir="ltr">SQL constraint</span> یا <span dir="ltr">test</span> واقعی دفاع کن. مثال <span dir="ltr">failure</span> را از نقطه دقیق شکست تا <span dir="ltr">recovery</span> شرح بده.

سه سطح پاسخ: <span dir="ltr">Senior</span> باید کد و <span dir="ltr">failure</span> را توضیح دهد؛ <span dir="ltr">Tech Lead</span> باید <span dir="ltr">trade-off</span>، <span dir="ltr">test strategy</span> و راه تکامل را مشخص کند؛ <span dir="ltr">Architect</span> باید <span dir="ltr">consistency</span> و <span dir="ltr">operational limitations</span> و هزینه تغییر مرزها را تحلیل کند. اگر پاسخ قطعی نیست، فرضیات و <span dir="ltr">evidence</span> لازم را صریح بیان کن.

ساختار پاسخ تمرینی: مسئله → <span dir="ltr">invariant</span> → تصمیم → دلیل رد گزینه‌ها → <span dir="ltr">failure → recovery → evidence → limitation</span>. پاسخ ۲ تا ۳ دقیقه‌ای بهتر از فهرست طولانی نام فناوری‌هاست.

## آزمایش و تمرین عملی

بدون کمک <span dir="ltr">AI</span>، جریان <span dir="ltr">capture</span> دیرهنگام و <span dir="ltr">refund</span>، رقابت صندلی، <span dir="ltr">replay</span> پس از <span dir="ltr">timeout</span> و <span dir="ltr">broker outage</span> را توضیح بده. یک <span dir="ltr">diagram</span> و یک <span dir="ltr">ADR</span> بنویس. بعد از پاسخ، راهنمای مصاحبه موجود را باز کن و شکاف‌های دانش را ثبت کن.

**معیار مشاهده/پذیرش تمرین:** برای هر <span dir="ltr">invariant</span> یک محل کد یا تست و یک <span dir="ltr">failure/recovery</span> واقعی معرفی شود.

### تست‌های مرجع

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** اگر مجبور به حذف یک <span dir="ltr">abstraction</span> باشی چه می‌کنی؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

ابتدا <span dir="ltr">invariant</span> و هزینه را مشخص می‌کنم؛ مثلاً <span dir="ltr">Dispatcher</span> را تنها در صورت حفظ رفتار <span dir="ltr">validation/logging</span> و کاهش پیچیدگی جایگزین می‌کنم و <span dir="ltr">regression</span> می‌گیرم.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

پایان دوره زمانی است که بتوانی مستقل توضیح، تغییر و آزمایش کنی؛ نه فقط همه فایل‌ها را خوانده باشی.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
