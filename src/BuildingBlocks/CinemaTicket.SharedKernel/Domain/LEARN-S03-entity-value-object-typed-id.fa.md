<div dir="rtl" lang="fa">

# موجودیت، شیء مقداری و شناسهٔ نوع‌دار · <span dir="ltr">S03</span>

> جلسهٔ ۳ از ۳۲ · هفتهٔ ۱، معماری و مدل دامنه · ۴۵ تا ۶۰ دقیقه

[فهرست کامل دوره](../../../../LEARNING.fa.md) · [جلسه قبل](../../../Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md) · [جلسه بعد](LEARN-S04-domain-events-snapshots.fa.md)

## مسئلهٔ این جلسه

فرض کن نام یک سینما عوض شده است. از کجا می‌فهمیم هنوز همان سینماست؟ حالا دو شمارهٔ صندلی با حروف کوچک و بزرگ را مقایسه کن. تفاوت این دو پرسش، فرق میان هویت یک موجودیت و برابری یک مقدار را روشن می‌کند.

اگر با مطالب جلسهٔ قبل آشنا نیستی، ابتدا [درس پیش‌نیاز](../../../Modules/Catalog/Catalog.Domain/Auditoriums/LEARN-S02-aggregates-invariants.fa.md) را مرور کن.

## کد را از اینجا دنبال کن

1. <span dir="ltr">[Entity.cs](Entity.cs)</span> — عبارتِ جست‌وجو <span dir="ltr">`public bool Equals`</span>
2. <span dir="ltr">[SeatNumber.cs](../../../Modules/Catalog/Catalog.Domain/ValueObjects/SeatNumber.cs)</span>
3. <span dir="ltr">[CinemaId.cs](../../../Modules/Catalog/Catalog.Domain/Identifiers/CinemaId.cs)</span>
4. <span dir="ltr">[SeatId.cs](../../../Modules/Catalog/Catalog.Domain/Identifiers/SeatId.cs)</span>
5. <span dir="ltr">[Address.cs](../../../Modules/Catalog/Catalog.Domain/ValueObjects/Address.cs)</span>
6. <span dir="ltr">[ADR-0002-domain-identity.md](../../../../docs/adr/ADR-0002-domain-identity.md)</span>

## سازوکار و دلیل انتخاب

موجودیت <span dir="ltr">(Entity)</span> با هویتش شناخته می‌شود. <span dir="ltr">`Entity.cs`</span> برای برابری، نوع واقعی و شناسهٔ مقداردهی‌شده را بررسی می‌کند. بنابراین برابری همهٔ فیلدها شرط یکی‌بودن موجودیت نیست و دو نمونهٔ موقت با شناسهٔ پیش‌فرض صرفاً به دلیل مقدار پیش‌فرض برابر شناخته نمی‌شوند. اگر شناسه پس از ورود به یک مجموعهٔ مبتنی بر هش تغییر کند، جست‌وجوی همان شیء ممکن است شکست بخورد.

شیء مقداری <span dir="ltr">(Value Object)</span> از روی مقدار معتبرش مقایسه می‌شود. سازندهٔ <span dir="ltr">`SeatNumber`</span> فاصلهٔ اضافی را حذف و حروف را بزرگ می‌کند و سپس اعتبار قالب را می‌سنجد. شناسهٔ نوع‌دار نیز به کامپایلر اجازه می‌دهد <span dir="ltr">`CinemaId`</span> و <span dir="ltr">`MovieId`</span> را از هم تشخیص دهد، حتی اگر بازنمایی ذخیره‌شدهٔ هر دو از یک نوع باشد.

در مرز ذخیره‌سازی، مبدل <span dir="ltr">EF Core</span> مقدار دامنه را به ستون پایگاه داده و برعکس تبدیل می‌کند. کاربرد <span dir="ltr">UUIDv7</span> تولید شناسه را از پایگاه داده مستقل می‌کند. هنگام ورود داده از <span dir="ltr">HTTP</span> یا ذخیره‌سازی، معتبر بودن شناسه را بررسی کن، چون مقدار پیش‌فرض یک ساختار نوع‌دار همچنان ممکن است نامعتبر باشد.

## گزیده‌ای از کد

این گزیده از <span dir="ltr">[Entity.cs](Entity.cs)</span> در نسخهٔ پایه است (خط‌های ۲۴–۳۳). برای دیدن شرط‌ها و مسیر کامل اجرا، فایل جاری را باز کن.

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

## تمرین و روش سنجش

شمارهٔ صندلی را یک بار با ورودی <span dir="ltr">`a1`</span> و بار دیگر با <span dir="ltr">` A1 `</span> بساز و پیش از اجرا نتیجهٔ برابری را پیش‌بینی کن. سپس در یک نمونهٔ آموزشی، <span dir="ltr">`MovieId`</span> را به پارامتری از نوع <span dir="ltr">`CinemaId`</span> بده و پیام کامپایلر را ثبت کن.

**نتیجهٔ مورد انتظار**

دو شمارهٔ نرمال‌شده باید برابر باشند. کامپایلر نیز باید جابه‌جایی نوع شناسه را رد کند. نتیجهٔ برابری دو موجودیت با نوع متفاوت را جدا بررسی کن.

### تست‌های مرتبط

- <span dir="ltr">[EntityTests.cs](../../../../tests/CinemaTicket.UnitTests/SharedKernel/EntityTests.cs)</span>
- <span dir="ltr">[DomainValueTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/DomainValueTests.cs)</span>
- <span dir="ltr">[PersistenceConverterTests.cs](../../../../tests/CinemaTicket.UnitTests/Catalog/PersistenceConverterTests.cs)</span>

پس از آماده‌سازی زیرساخت طبق <span dir="ltr">[Development-Database.md](../../../../docs/Development-Database.md)</span>، فرمان‌های زیر را از ریشهٔ مخزن اجرا کن.

<div dir="ltr" align="left">

```bash
dotnet test tests/CinemaTicket.UnitTests -c Release --filter "FullyQualifiedName~EntityTests|FullyQualifiedName~DomainValueTests|FullyQualifiedName~PersistenceConverterTests"
```

</div>

## پرسش برای سنجش فهم

آیا <span dir="ltr">UUIDv7</span> ترتیب دقیق همهٔ درج‌ها را در چند میزبان تضمین می‌کند؟

<details>
<summary>پاسخ پیشنهادی</summary>

بخش زمانی شناسه می‌تواند به محلی‌بودن درج در ایندکس کمک کند. تولید هم‌زمان، اختلاف ساعت میزبان و زمان واقعی ثبت تراکنش اجازه نمی‌دهند آن را ترتیب قطعی درج‌ها بدانیم.

</details>

## حدود این مثال

پیش از استفاده از یک موجودیت به‌عنوان کلید یا عضو <span dir="ltr">`HashSet`</span>، مطمئن شو شناسهٔ معتبر و پایداری دارد.

## پیش از رفتن به جلسهٔ بعد

- [ ] می‌توانم مسئله و قاعدهٔ اصلی درس را با یک مثال توضیح دهم.
- [ ] محل اجرای قاعده را در کد نشان می‌دهم و می‌گویم در صورت شکست چه رخ می‌دهد.
- [ ] پیش‌بینی‌ام را با نتیجهٔ تمرین مقایسه کرده‌ام و می‌دانم شاهد من چه محدودیتی دارد.

نتیجهٔ تمرین، شواهد و پرسش باقی‌مانده را در [وضعیت یادگیری](../../../../docs/education/LEARNING-STATE.fa.md) ثبت کن.

</div>
