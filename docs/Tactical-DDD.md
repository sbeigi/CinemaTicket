# Tactical DDD در CinemaTicket

این سند تصمیم‌های اجرایی این مرحله را توضیح می‌دهد؛ مرزهای معماری عمومی در `docs/ARCHITECTURE.md` نگهداری می‌شوند.

## Entity و Identity-based equality

**مسئله:** تغییر نام یا وضعیت نباید هویت یک موجودیت را عوض کند. `Entity<TId>` در `src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/Entity.cs` برابری را بر اساس نوع واقعی و شناسه مقداردهی‌شده تعریف می‌کند؛ شناسه setter عمومی ندارد. شناسه پیش‌فرض فقط برای همان reference برابر است. تغییر شناسه پس از قرار گرفتن در Dictionary/HashSet کلید را غیرقابل‌یافتن می‌کند، بنابراین شناسه پس از ایجاد باید ثابت بماند.

جایگزین‌ها شامل برابری reference-only یا مقایسه همه propertyهاست. اولی بازسازی همان موجودیت را تشخیص نمی‌دهد؛ دومی با تغییر وضعیت hash را عوض می‌کند. دو پرسش Senior: اگر ORM دو instance با یک شناسه بسازد، کجا برابری آن‌ها مفید است؟ پاسخ: در مدل دامنه و تست؛ ولی tracking identity map همچنان مسئول یک instance در هر DbContext است. آیا شناسه باید در hash بماند اگر قابل تغییر است؟ خیر؛ شناسه قابل‌تغییر در entity با hash collection ناسازگار است.

## Aggregate Root و consistency boundary

**مسئله:** تغییرات یک invariant باید به شکل کنترل‌شده اعمال شوند. `AggregateRoot<TId>` در `src/BuildingBlocks/CinemaTicket.SharedKernel/Domain/AggregateRoot.cs` بر پایه Entity است، چون هر aggregate root یک entity است و identity semantics مشترک دارد. root تنها دروازه تغییرات داخل aggregate است. هر entity را root نمی‌کنیم؛ دسترسی مستقیم، مرز invariant را بی‌معنا می‌کند. مرزها کوچک می‌مانند تا قفل‌گذاری، رقابت همزمان و بارگذاری داده محدود باشد. ارجاع بین aggregateها عموماً با ID است. عملیات تجاری چند aggregate ممکن است به transaction دیتابیس نیاز داشته باشد؛ transaction orchestration و consistency سیاست لایه کاربرد/زیرساخت است، نه SharedKernel.

جایگزین، base class غیرارث‌بری یا collection event عمومی بود؛ اولی رفتار مشترک را تکرار می‌کرد، دومی encapsulation را می‌شکست. دو پرسش: آیا transaction اتمیک بین چند aggregate همیشه درست است؟ خیر؛ فقط وقتی invariant تجاری واقعاً به atomicity نیاز دارد. چه زمانی boundary را جدا کنیم؟ وقتی invariants مستقل و بارگذاری/رقابت مستقل دارند.

## Value Object و Structural equality

**مسئله:** مقادیر معتبر و immutable باشند و بر اساس ساختارشان برابر شوند. `CinemaName`, `AuditoriumName`, `SeatNumber` در `src/Modules/Catalog/Catalog.Domain/ValueObjects/` sealed record class با factory اعتبارسنجی هستند؛ نام trim می‌شود و شماره صندلی trim و uppercase می‌شود. از record struct/readonly record struct استفاده نشد چون مقدار پیش‌فرض می‌تواند invariant را دور بزند. immutable class allocation دارد اما default نامعتبر ندارد. base class سنتی حذف شد چون زبان equality را فراهم می‌کند.

جایگزین record struct برای مقادیر کوچک است؛ ولی باید default invalid را در همه مسیرها تحمل کرد. پرسش: آیا `init` setter validation را کافی می‌کند؟ نه اگر deserialize یا `with` مسیر نامعتبر بسازد. چرا نه کلاس abstract ValueObject؟ boilerplate و قرارداد equality غیرضروری.

## Strongly Typed ID و UUIDv7

**مسئله:** جلوگیری از جابه‌جایی تصادفی CinemaId و MovieId. `src/Modules/Catalog/Catalog.Domain/Identifiers/` سه readonly record struct مستقل با `New`, `From`, `IsValid` و string representation دارد. UUIDv7 انتخاب شده تا locality ایندکس از UUIDv4 معمولاً بهتر باشد؛ تضمین ترتیب سراسری یا monotonic زیر concurrency نمی‌دهد. sequential integer کوچک‌تر است اما تخصیص متمرکز/قابل حدس دارد. تولید app-side امکان ساخت entity پیش از ذخیره را می‌دهد؛ DB-generated برای legacy/داده‌محوری ممکن است مناسب باشد. default struct نامعتبر است و باید بررسی شود.

Generic ID interface حذف شد تا abstraction غیرضروری و boxing ناخواسته ایجاد نشود. آینده: converterهای EF Core در Infrastructure و JSON converters در مرز API؛ این task آن‌ها را اضافه نمی‌کند. دو پرسش: چرا UUIDv7 و نه v4؟ locality بهتر با مزیت تولید توزیع‌شده؛ نه امنیت/ترتیب مطلق. چه وقت sequential ID؟ وقتی اندازه و locality مهم‌تر از تولید مستقل/عدم افشای شمارنده باشد.

## Domain Event

**مسئله:** ثبت fact حاصل از تغییر موفق دامنه. `IDomainEvent` فقط `OccurredAtUtc` دارد؛ eventهای immutable در زمان ثبت ساخته می‌شوند. aggregate collection private است و wrapper واقعاً read-only می‌دهد؛ ثبت و clear کنترل‌شده‌اند. ساعت به رفتار داده می‌شود تا تست قطعی باشد. `TimeProvider` برای application نیازمند زمان جاری مناسب است؛ رفتار pure بهتر است زمان را مستقیم بگیرد. زمان reservation در سامانه توزیع‌شده ممکن است در نهایت به ساعت دیتابیس معتبر نیاز داشته باشد.

Domain Event داخل مدل است؛ Integration Event قرارداد انتقال بین processهاست؛ Event Notification پیام برای handlerهاست؛ Event Sourcing ذخیره eventها به عنوان منبع حقیقت است. شناسه، aggregate ID، correlation و causation در همه domain eventها اجباری نیستند و metadata انتقالی را تحمیل می‌کنند. دو پرسش: آیا event زمان وقوع یا زمان ثبت دارد؟ این قرارداد زمان وقوع را با UTC ثبت می‌کند؛ زمان persistence جداست. آیا domain event باید مستقیم publish شود؟ خیر، dispatch در مراحل بعدی و خارج از aggregate انجام می‌شود.

## Business Invariant و Encapsulation

مقدار نامعتبر در factory با `ArgumentException` رد می‌شود؛ وضعیت نامعتبر entity در مثال تست با `InvalidOperationException` نمایش داده شده است. این foundation hierarchy اختصاصی `DomainException` اضافه نمی‌کند. exception برای ورودی/حالت واقعاً غیرمجاز است؛ رد قابل انتظار کسب‌وکار معمولاً با نتیجه صریح use case بهتر است. خطای زیرساخت هرگز به business rejection تبدیل نمی‌شود. دو پرسش: کدام لایه ورودی نامعتبر را می‌سنجد؟ مرز application برای شکل ورودی و domain برای invariant. آیا هر عدم موفقیت exception است؟ خیر، expected rejection معمولاً result صریح می‌خواهد.
