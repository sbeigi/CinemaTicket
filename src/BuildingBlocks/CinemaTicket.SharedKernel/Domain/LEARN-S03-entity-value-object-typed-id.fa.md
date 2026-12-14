<div dir="rtl" lang="fa">

# <span dir="ltr">S03</span> | <span dir="ltr">Entity</span>، <span dir="ltr">Value Object</span> و <span dir="ltr">Typed ID</span>

> دوره <span dir="ltr">CinemaTicket</span> — جلسه 03 از ۳۲ | هفته 1 — معماری و <span dir="ltr">DDD</span> | ۴۵–۶۰ دقیقه | سطح <span dir="ltr">Senior / Tech Lead</span>

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md) · [جلسه بعد](LEARN-S04-domain-events-snapshots.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «<span dir="ltr">Entity</span>، <span dir="ltr">Value Object</span> و <span dir="ltr">Typed ID</span>» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: <span dir="ltr">[S02](../../../Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md)</span>.

## مسیر مطالعه سورس

1. **نقطه شروع:** <span dir="ltr">[Entity.cs](Entity.cs)</span> — عبارت جست‌وجو: <span dir="ltr">`public bool Equals`</span>
2. <span dir="ltr">[SeatNumber.cs](../../../Modules/Catalog/Catalog.Domain/ValueObjects/SeatNumber.cs)</span>
3. <span dir="ltr">[CinemaId.cs](../../../Modules/Catalog/Catalog.Domain/Identifiers/CinemaId.cs)</span>
4. <span dir="ltr">[SeatId.cs](../../../Modules/Catalog/Catalog.Domain/Identifiers/SeatId.cs)</span>
5. <span dir="ltr">[Address.cs](../../../Modules/Catalog/Catalog.Domain/ValueObjects/Address.cs)</span>
6. <span dir="ltr">[ADR-0002-domain-identity.md](../../../../docs/adr/ADR-0002-domain-identity.md)</span>

## تحلیل پیاده‌سازی و <span dir="ltr">Trade-off</span>

<span dir="ltr">Entity</span> با هویت شناخته می‌شود، نه برابری تمام فیلدها. در <span dir="ltr">SharedKernel</span> برابری نوع <span dir="ltr">runtime</span> و شناسه مقداردهی‌شده را بررسی می‌کند. شناسه بعد از مقداردهی نباید تغییر کند؛ <span dir="ltr">Entity</span> موقت بدون هویت معتبر نباید با <span dir="ltr">Entity</span> موقت دیگری صرفاً به دلیل <span dir="ltr">default</span> بودن برابر شود.

<span dir="ltr">`SeatNumber`</span> یک <span dir="ltr">record</span> با <span dir="ltr">factory</span> است؛ مقدار را <span dir="ltr">trim</span> و <span dir="ltr">uppercase</span> می‌کند و طول و <span dir="ltr">whitespace</span> را می‌سنجد. <span dir="ltr">Value Object</span> با مقدار برابر است. <span dir="ltr">Typed ID</span> مانند <span dir="ltr">`CinemaId`</span> از جابه‌جایی اشتباه شناسه‌های مختلف در <span dir="ltr">signature</span> جلوگیری می‌کند؛ <span dir="ltr">UUIDv7</span> برای تولید شناسه مستقل از دیتابیس استفاده می‌شود، ولی <span dir="ltr">default struct</span> هنوز نیازمند اعتبارسنجی در مرزهاست.

در <span dir="ltr">EF converter</span>ها تبدیل نوع دامنه به ستون <span dir="ltr">uuid</span> یا <span dir="ltr">string</span> را انجام می‌دهند؛ این جداسازی نباید قوانین دامنه را به <span dir="ltr">ORM</span> وابسته کند.

## قطعه‌ای از سورس

گزیده واقعی از <span dir="ltr">[Entity.cs](Entity.cs)</span> در <span dir="ltr">ZIP</span> مبنا؛ شماره خطوط 24–33 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

<div dir="ltr" align="left">

```csharp
    public bool Equals(Entity<TId>? other) => other is not null &&
        (ReferenceEquals(this, other) || (GetType() == other.GetType() && IsInitialized(Id) && EqualityComparer<TId>.Default.Equals(Id, other.Id)));

    public override bool Equals(object? obj) => obj is Entity<TId> other && Equals(other);
    public override int GetHashCode() => IsInitialized(Id) ? HashCode.Combine(GetType(), Id) : RuntimeHelpers.GetHashCode(this);
    public static bool operator ==(Entity<TId>? left, Entity<TId>? right) => ReferenceEquals(left, right) || (left is not null && left.Equals(right));
    public static bool operator !=(Entity<TId>? left, Entity<TId>? right) => !(left == right);

    private static bool IsInitialized(TId id) => !EqualityComparer<TId>.Default.Equals(id, default!);
}
```

</div>

## آزمایش و تمرین عملی

دو <span dir="ltr">SeatNumber</span> با ورودی <span dir="ltr">`a1`</span> و <span dir="ltr">` A1 `</span> بساز و برابری را پیش‌بینی کن. سپس تست <span dir="ltr">Entity</span> با شناسه مشابه ولی نوع متفاوت را بررسی کن. یک نمونه کد بنویس که <span dir="ltr">Typed ID</span> جلوی ارسال <span dir="ltr">MovieId</span> به جای <span dir="ltr">CinemaId</span> را بگیرد.

**معیار مشاهده/پذیرش تمرین:** برابری <span dir="ltr">Value Object</span> نرمال‌شده <span dir="ltr">true</span> باشد؛ <span dir="ltr">Typed ID</span> اشتباه در <span dir="ltr">signature</span> در زمان <span dir="ltr">compile</span> رد شود.

### تست‌های مرجع

- <span dir="ltr">[EntityTests.cs](../../../../tests/CinemaTicket.UnitTests/SharedKernel/EntityTests.cs)</span>
- <span dir="ltr">[DomainValueTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/DomainValueTests.cs)</span>
- <span dir="ltr">[PersistenceConverterTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/PersistenceConverterTests.cs)</span>

از ریشه <span dir="ltr">Repository</span> (پس از <span dir="ltr">restore/build</span> و آماده‌سازی زیرساخت لازم طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>):

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~EntityTests|FullyQualifiedName~DomainValueTests|FullyQualifiedName~PersistenceConverterTests"
```

</div>

برای تست‌های <span dir="ltr">Database/Messaging</span> ابتدا <span dir="ltr">`CINEMATICKET_TEST_CONNECTION_STRING`</span> و در صورت نیاز <span dir="ltr">`Messaging__Uri`</span> را فقط به سرویس‌های <span dir="ltr">disposable</span> اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا <span dir="ltr">UUIDv7</span> تضمین می‌کند همه <span dir="ltr">insert</span>ها دقیقاً به ترتیب زمانی باشند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ ساختار زمان‌محور به <span dir="ltr">locality</span> کمک می‌کند ولی ترتیب سراسری قطعی بین میزبان‌ها یا تراکنش‌ها نیست.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام <span dir="ltr">invariant</span> یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

تغییر هویت یا <span dir="ltr">hash</span> یک <span dir="ltr">Entity</span> در حالی که در <span dir="ltr">HashSet</span> است می‌تواند <span dir="ltr">lookup</span> را خراب کند؛ هویت را پیش از استفاده پایدار کن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا <span dir="ltr">failure mode</span> را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
