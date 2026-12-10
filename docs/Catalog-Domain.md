# مدل دامنه Catalog

Catalog در Strategic DDD یک Bounded Context برای سینما، سالن، چیدمان فیزیکی و فیلم است. Scheduling زمان نمایش، Booking رزرو و موجودی نمایش، Pricing قیمت، و Payments پرداخت را مالک هستند. Seat فیزیکی وضعیت رزرو ندارد.

```mermaid
classDiagram
  Cinema --> CinemaId
  Auditorium --> CinemaId : references
  Auditorium *-- Seat : owns
  Movie --> MovieId
```

```mermaid
flowchart LR
  C[Cinema aggregate] -. CinemaId .-> A[Auditorium aggregate]
  A --> S[Seat entities]
  M[Movie aggregate]
```

هر aggregate مرز transaction و consistency مستقل دارد. Cinema مجموعه قابل تغییر سالن‌ها را نگه نمی‌دارد. Seat به علت هویت پایدار برای ارجاع به صندلی فیزیکی entity است. تغییر layout عملیاتی کم‌تکرار است و رقابت بالای رزرو به inventory مستقل هر screening تعلق دارد. مدل غنی رفتار و invariant را داخل aggregate نگه می‌دارد؛ مدل anemic منطق را پراکنده می‌کند.

## Lifecycle و invariant

```mermaid
stateDiagram-v2
  [*] --> Inactive
  Inactive --> Active: Activate
  Active --> Inactive: Deactivate
```

نمودار بالا برای Cinema و Auditorium است. عملیات تکراری Cinema و Deactivate سالن idempotent است. فعال‌سازی سالن تنها با حداقل یک Seat فعال موفق است. تغییر layout سالن فعال با `ActiveLayoutCannotChange` رد می‌شود.

```mermaid
stateDiagram-v2
  [*] --> Inactive
  Inactive --> Active: Activate
  Inactive --> Archived: Archive
  Active --> Archived: Archive
```

Movie آرشیوشده دوباره فعال نمی‌شود. ورودی نامعتبر با argument exception رد می‌شود. در عملیات layout و lifecycle مقدار outcome تغییر، عدم تغییر و رد را مشخص می‌کند. application handler آینده outcome رد را به Result با خطای متعلق به Catalog تبدیل می‌کند.

| Invariant | مالک |
|---|---|
| شناسه معتبر، شماره، ID و موقعیت یکتای صندلی | Auditorium |
| مدت فیلم مثبت و classification غیرخالی | Movie |
| وجود Cinema هنگام ساخت Auditorium | Application و persistence |
| نام سالن یکتا در Cinema | سیاست Application و constraint دیتابیس |
| نداشتن screening فعال یا آینده هنگام تغییر layout | هماهنگی آینده Scheduling |
| نداشتن booking فعال هنگام لغو screening | هماهنگی Scheduling و Booking |

LayoutVersion فقط با تغییر واقعی layout افزایش می‌یابد. ورودی قبل از جایگزینی کامل بررسی و بر اساس row و position مرتب می‌شود. caller باید SeatId موجود را برای صندلی حفظ‌شده ارسال کند. قواعد محلی اثبات نمی‌کنند که screening به layout ارجاع ندارد. Screening آینده باید snapshot غیرقابل تغییر از layout در زمان ایجاد inventory نگه دارد تا تغییر بعدی، بلیت تاریخی را عوض نکند.

## Value Object و Domain Event

Address کشور، شهر و خیابان trim شده دارد و postal code اختیاری و غیرعددی را می‌پذیرد. CinemaName، AuditoriumName و SeatNumber موجود استفاده می‌شوند. classification رشته‌ای قابل توسعه است و به نظام یک کشور وابسته نیست. Domain eventهای Created، LayoutChanged، Deactivated و Archived با زمان صریح UTC و payload شناسه ساخته می‌شوند. رخدادهای layout و lifecycle ممکن است بعداً به integration event تبدیل شوند؛ dispatch و publication اینجا وجود ندارد.

## Persistence ignorance

فایل‌های اصلی در `src/Modules/Catalog/Catalog.Domain/Cinemas/Cinema.cs`، `Auditoriums/Auditorium.cs` و `Movies/Movie.cs` هستند. Domain به EF یا HTTP وابسته نیست. در Task 006 باید mapping شناسه‌های قوی، value objectها و backing field مجموعه Seat و materialization واقعی سازنده‌ها و setterها آزمایش شود.

| Constraint آینده | محدوده |
|---|---|
| FK سالن به سینما | Catalog |
| نام سالن یکتا در سینما | Catalog |
| SeatId و شماره و موقعیت یکتا در سالن | Catalog |
| شناسه تجاری سینما در صورت تعریف قانون | Catalog |

## پرسش‌های Senior

**چرا همه سالن‌ها داخل Cinema نیستند؟** حجم layout و نرخ تغییر سالن مستقل است و قفل کردن کل سینما برای ویرایش یک سالن مرز consistency را بزرگ می‌کند.

**آیا غیرفعال بودن سالن برای تغییر layout کافی است؟** برای invariant محلی بله؛ وجود نمایش‌های آینده باید از طریق هماهنگی Scheduling بررسی شود.

**چرا SeatId را دوباره تولید نکنیم؟** ارجاع تاریخی به هویت فیزیکی نیاز دارد و caller باید شناسه صندلی حفظ‌شده را ارسال کند.

**چرا UUIDv7 ترتیب کامل تضمین نمی‌کند؟** همزمانی و ساعت چند instance می‌تواند ترتیب دقیق ایجاد را متفاوت کند.

SeatId برای تغییر شماره، موقعیت، نوع و وضعیت فعال حفظ می‌شود. صندلی جدید ID جدید دارد و حذف با حذف از layout انجام می‌شود. تغییر ID صندلی با همان شماره، موقعیت، نوع و وضعیت رد می‌شود. جایگزینی عمدی صندلی فیزیکی با حذف و افزودن قابل بیان است. اگر caller شناسه و یک ویژگی را همزمان تغییر دهد، سیستم آن را حذف و افزودن تلقی می‌کند؛ از برچسب یا موقعیت قابل تغییر نمی‌توان هویت واقعی را با قطعیت استنتاج کرد. این قانون اثبات مالکیت تاریخی یا یکتایی سراسری ID نیست؛ persistence و Scheduling باید آن را بررسی کنند.

برای EF Core، Cinema و Movie سازنده خصوصی با پارامتر دارند و Auditorium علاوه بر ID و نام، view فقط خواندنی مجموعه دارد. Seat سازنده داخلی با specification و propertyهای فقط خواندنی دارد. انتخاب constructor binding، value converter شناسه‌ها و mapping Address و backing field باید در Task 006 با materialization واقعی اثبات شود. PendingEvents باید از persistence حذف شود.

## Auditorium persistence concurrency

`LayoutVersion` is the business version of the seat arrangement. It changes only when `ConfigureLayout` makes a meaningful layout change. `Revision` is an application-managed aggregate concurrency token. It starts at zero and increases once for each meaningful rename, layout change, activation, or deactivation, including lifecycle changes that do not alter the layout. No-op and rejected operations leave both values unchanged. Both counters use checked arithmetic before domain state is changed.

Catalog persistence maps `Revision` to required PostgreSQL `bigint` and marks it as an EF concurrency token. EF includes the previously loaded revision in the root `UPDATE` predicate and writes the new revision. `LayoutVersion` is not a concurrency token. Layout changes always update the aggregate root revision even if only child Seat properties changed. A stale write raises `DbUpdateConcurrencyException`; the persistence layer does not retry automatically.

A failed concurrency operation must not be blindly retried using the same mutated aggregate or DbContext. A future application handler must reload current state, re-evaluate business rules, then reject or deliberately retry the command. No-op operations issue no SQL through `SaveChanges`, so they do not check for a concurrent revision change. Direct child mutations, `ExecuteUpdate`, and raw SQL can bypass aggregate revision protection; future workflows must not use them without equivalent safeguards.

Cinema and Movie concurrency policies must be decided before exposing their mutable application endpoints. HTTP conflict mapping, client expected-revision contracts, and application retry orchestration are deferred. Complete Auditorium aggregate loading is also still required before layout mutation workflows.


Persisted enum values are explicit and stable: CinemaStatus is Inactive=0, Active=1; AuditoriumStatus is Inactive=0, Active=1; SeatType is Standard=0, VIP=1, Accessible=2; and MovieStatus is Inactive=0, Active=1, Archived=2. PostgreSQL check constraints reject values outside these sets.
