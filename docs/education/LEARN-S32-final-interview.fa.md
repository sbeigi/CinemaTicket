<div dir="rtl" lang="fa">

# جمع‌بندی و دفاع از تصمیم‌های معماری · <span dir="ltr">S32</span>

> جلسهٔ ۳۲ از ۳۲ · هفتهٔ ۸، طراحی سیستم و مصاحبه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../LEARNING.fa.md) · [جلسه قبل](LEARN-S31-capacity-risk.fa.md)

## مسئلهٔ این جلسه

در پایان دوره باید بتوانی مسیر یک خرید را برای کسی که پروژه را ندیده توضیح بدهی. از لحظهٔ رزرو شروع کن و یک بار مسیر موفق و یک بار مسیر برداشت وجه دیرهنگام را تا پایان روایت کن.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](LEARN-S31-capacity-risk.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[INTERVIEW-GUIDE.fa.md](INTERVIEW-GUIDE.fa.md)</span>
2. <span dir="ltr">[STUDY-ROADMAP.fa.md](STUDY-ROADMAP.fa.md)</span>
3. <span dir="ltr">[ARCHITECTURE.md](../ARCHITECTURE.md)</span>
4. <span dir="ltr">[PHASE-07-FINAL-AUDIT.md](../phases/PHASE-07-FINAL-AUDIT.md)</span>
5. <span dir="ltr">[KNOWN-LIMITATIONS.md](../KNOWN-LIMITATIONS.md)</span>

## سازوکار و دلیل انتخاب

برای هر مرحله سه نکته را مشخص کن. مالک داده کیست، تغییر کجا قطعی می‌شود و ماژول بعدی چگونه باخبر می‌شود؟ سپس برای قواعد اصلی، مانند رزرو یکتای صندلی یا بازپرداخت بدون اثر تکراری، یک محل مشخص در کد یا یک تست بیاور. این کار تفاوت میان پاسخ کلی و توضیح قابل بررسی را نشان می‌دهد.

در سطح مهندسی ارشد، نقطهٔ شکست و رفتار کد را توضیح بده. در سطح راهبری فنی، بگو کدام آزمون و کدام گزینهٔ ساده‌تر را بررسی می‌کنی. در سطح معماری، هزینهٔ تغییر مرزها و محدودیت‌های بهره‌برداری را به بحث اضافه کن. وقتی شواهد کافی نیست، فرض خود را صریح بگو و اندازه‌گیری لازم را پیشنهاد بده.

ساختار پاسخ را کوتاه نگه دار. مسئله و قاعده را بگو، تصمیم و دلیلش را توضیح بده، سپس یک خطا، مسیر بازیابی، شاهد و محدودیت را اضافه کن. اصطلاح فنی زمانی ارزش دارد که در روایت نقشی داشته باشد.

## تمرین و روش سنجش

بدون کمک هوش مصنوعی، چهار سناریو را توضیح بده، پرداخت دیرهنگام، رقابت دو رزرو، تکرار پس از قطع پاسخ و قطعی <span dir="ltr">RabbitMQ</span>. یک نمودار و یک <span dir="ltr">ADR</span> کوتاه تهیه کن. بعد پاسخ‌ها را با راهنمای مصاحبه مقایسه و نقاط مبهم را ثبت کن.

**نتیجهٔ مورد انتظار**

برای هر قاعده باید بتوانی یک شاهد قابل بررسی و برای هر سناریوی شکست، نقطهٔ شروع بازیابی را نشان بدهی.

### تست‌های مرتبط

- <span dir="ltr">[BookingPostgresConcurrencyTests.cs](../../tests/CinemaTicket.IntegrationTests/BookingPostgresConcurrencyTests.cs)</span>
- <span dir="ltr">[OutboxDeliveryRecoveryTests.cs](../../tests/CinemaTicket.IntegrationTests/OutboxDeliveryRecoveryTests.cs)</span>
- <span dir="ltr">[FulfillmentBrokerTests.cs](../../tests/CinemaTicket.IntegrationTests/FulfillmentBrokerTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.IntegrationTests -c Release --filter "FullyQualifiedName~BookingPostgresConcurrencyTests|FullyQualifiedName~OutboxDeliveryRecoveryTests|FullyQualifiedName~FulfillmentBrokerTests"
```

</div>

اگر تست به <span dir="ltr">PostgreSQL</span> یا <span dir="ltr">RabbitMQ</span> نیاز دارد، مقدار <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> یا <span dir="ltr">`Messaging__Uri`</span> را به سرویس آزمایشی مربوط اختصاص بده. اگر زیرساخت در دسترس نبود، نتیجه را «اجرا نشده» ثبت کن.

## پرسش برای سنجش فهم

اگر بخواهی یک لایهٔ انتزاع را ساده کنی، از کجا شروع می‌کنی؟

<details>
<summary>پاسخ پیشنهادی</summary>

مصرف‌کننده‌ها، قواعدی که آن لایه محافظت می‌کند و تست‌های فعلی را پیدا کن. سپس یک مسیر کوچک را با گزینهٔ ساده‌تر بسنج و برای رفتار در زمان خطا، کارایی و هزینهٔ نگهداری شاهد جمع کن.

</details>

## حدود این مثال

دوره را وقتی جمع‌بندی کن که بتوانی یکی از مسیرها را توضیح بدهی، تغییری کوچک پیشنهاد کنی و روش سنجش درست‌بودن آن را بنویسی.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](LEARNING-STATE.fa.md) ثبت کن.

</div>
