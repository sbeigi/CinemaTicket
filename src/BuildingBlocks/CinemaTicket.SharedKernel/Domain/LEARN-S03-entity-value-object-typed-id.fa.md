# S03 | Entity، Value Object و Typed ID

> دوره CinemaTicket — جلسه 03 از ۳۲ | هفته 1 — معماری و DDD | ۴۵–۶۰ دقیقه | سطح Senior / Tech Lead

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md) · [جلسه بعد](LEARN-S04-domain-events-snapshots.fa.md)

## هدف و پیش‌نیاز

پس از این جلسه باید بتوانی «Entity، Value Object و Typed ID» را در سورس توضیح بدهی، رفتار آن را در یک سناریوی شکست پیش‌بینی کنی و انتخاب طراحی را در برابر جایگزین‌ها توجیه کنی. پیش‌نیاز ترتیبی: [S02](../../../Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md).

## مسیر مطالعه سورس

1. **نقطه شروع:** [Entity.cs](Entity.cs) — عبارت جست‌وجو: `public bool Equals`
2. [SeatNumber.cs](../../../Modules/Catalog/Catalog.Domain/ValueObjects/SeatNumber.cs)
3. [CinemaId.cs](../../../Modules/Catalog/Catalog.Domain/Identifiers/CinemaId.cs)
4. [SeatId.cs](../../../Modules/Catalog/Catalog.Domain/Identifiers/SeatId.cs)
5. [Address.cs](../../../Modules/Catalog/Catalog.Domain/ValueObjects/Address.cs)
6. [ADR-0002-domain-identity.md](../../../../docs/adr/ADR-0002-domain-identity.md)

## تحلیل پیاده‌سازی و Trade-off

Entity با هویت شناخته می‌شود، نه برابری تمام فیلدها. در SharedKernel برابری نوع runtime و شناسه مقداردهی‌شده را بررسی می‌کند. شناسه بعد از مقداردهی نباید تغییر کند؛ Entity موقت بدون هویت معتبر نباید با Entity موقت دیگری صرفاً به دلیل default بودن برابر شود.

`SeatNumber` یک record با factory است؛ مقدار را trim و uppercase می‌کند و طول و whitespace را می‌سنجد. Value Object با مقدار برابر است. Typed ID مانند `CinemaId` از جابه‌جایی اشتباه شناسه‌های مختلف در signature جلوگیری می‌کند؛ UUIDv7 برای تولید شناسه مستقل از دیتابیس استفاده می‌شود، ولی default struct هنوز نیازمند اعتبارسنجی در مرزهاست.

در EF converterها تبدیل نوع دامنه به ستون uuid یا string را انجام می‌دهند؛ این جداسازی نباید قوانین دامنه را به ORM وابسته کند.

## قطعه‌ای از سورس

گزیده واقعی از [Entity.cs](Entity.cs) در ZIP مبنا؛ شماره خطوط 24–33 مربوط به همان نسخه است. این قطعه ناقص و صرفاً برای مطالعه است؛ فایل کامل را باز کن.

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

## آزمایش و تمرین عملی

دو SeatNumber با ورودی `a1` و ` A1 ` بساز و برابری را پیش‌بینی کن. سپس تست Entity با شناسه مشابه ولی نوع متفاوت را بررسی کن. یک نمونه کد بنویس که Typed ID جلوی ارسال MovieId به جای CinemaId را بگیرد.

**معیار مشاهده/پذیرش تمرین:** برابری Value Object نرمال‌شده true باشد؛ Typed ID اشتباه در signature در زمان compile رد شود.

### تست‌های مرجع

- [EntityTests.cs](../../../../tests/CinemaTicket.UnitTests/SharedKernel/EntityTests.cs)
- [DomainValueTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/DomainValueTests.cs)
- [PersistenceConverterTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/PersistenceConverterTests.cs)

از ریشه Repository (پس از restore/build و آماده‌سازی زیرساخت لازم طبق [Development-Database.md](../../../../docs/Development-Database.md)):

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~EntityTests|FullyQualifiedName~DomainValueTests|FullyQualifiedName~PersistenceConverterTests"
```

برای تست‌های Database/Messaging ابتدا `CINEMATICKET_TEST_CONNECTION_STRING` و در صورت نیاز `Messaging__Uri` را فقط به سرویس‌های disposable اختصاص بده. در صورت نبود زیرساخت، نتیجه را «اجرا نشده» ثبت کن، نه موفق.

## سؤال مصاحبه

**سؤال:** آیا UUIDv7 تضمین می‌کند همه insertها دقیقاً به ترتیب زمانی باشند؟

<details>
<summary>پاسخ پیشنهادی — پس از پاسخ مستقل باز کن</summary>

خیر؛ ساختار زمان‌محور به locality کمک می‌کند ولی ترتیب سراسری قطعی بین میزبان‌ها یا تراکنش‌ها نیست.

</details>

**سؤال تکمیلی:** اگر یکی از فرضیات این طراحی تغییر کند، کدام invariant یا تست باید تغییر کند؟ پاسخ را با نام کلاس/متد و یک سناریوی شکست توضیح بده.

## محدودیت و نکته احتیاط

تغییر هویت یا hash یک Entity در حالی که در HashSet است می‌تواند lookup را خراب کند؛ هویت را پیش از استفاده پایدار کن.

## معیار پایان جلسه

- [ ] مسیر کد را بدون مراجعه به توضیح دنبال کرده‌ام.
- [ ] قبل از اجرا نتیجه تمرین را پیش‌بینی و بعد با شواهد مقایسه کرده‌ام.
- [ ] دلیل انتخاب و یک جایگزین را توضیح داده‌ام.
- [ ] محدودیت یا failure mode را می‌شناسم.

یادداشت شخصی: نتیجه، خطا، سؤال باز و اقدام بعدی را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.
