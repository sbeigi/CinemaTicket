<div dir="rtl" lang="fa">

# مدل دامنه <span dir="ltr">Catalog</span>

<span dir="ltr">Catalog</span> در <span dir="ltr">Strategic DDD</span> یک <span dir="ltr">Bounded Context</span> برای سینما، سالن، چیدمان فیزیکی و فیلم است. <span dir="ltr">Scheduling</span> زمان نمایش، <span dir="ltr">Booking</span> رزرو و موجودی نمایش، <span dir="ltr">Pricing</span> قیمت، و <span dir="ltr">Payments</span> پرداخت را مالک هستند. <span dir="ltr">Seat</span> فیزیکی وضعیت رزرو ندارد.

<div dir="ltr" align="left">

```mermaid
classDiagram
  Cinema --> CinemaId
  Auditorium --> CinemaId : references
  Auditorium *-- Seat : owns
  Movie --> MovieId
```

</div>

<div dir="ltr" align="left">

```mermaid
flowchart LR
  C[Cinema aggregate] -. CinemaId .-> A[Auditorium aggregate]
  A --> S[Seat entities]
  M[Movie aggregate]
```

</div>

هر <span dir="ltr">aggregate</span> مرز <span dir="ltr">transaction</span> و <span dir="ltr">consistency</span> مستقل دارد. <span dir="ltr">Cinema</span> مجموعه قابل تغییر سالن‌ها را نگه نمی‌دارد. <span dir="ltr">Seat</span> به علت هویت پایدار برای ارجاع به صندلی فیزیکی <span dir="ltr">entity</span> است. تغییر <span dir="ltr">layout</span> عملیاتی کم‌تکرار است و رقابت بالای رزرو به <span dir="ltr">inventory</span> مستقل هر <span dir="ltr">screening</span> تعلق دارد. مدل غنی رفتار و <span dir="ltr">invariant</span> را داخل <span dir="ltr">aggregate</span> نگه می‌دارد؛ مدل <span dir="ltr">anemic</span> منطق را پراکنده می‌کند.

## <span dir="ltr">Lifecycle</span> و <span dir="ltr">invariant</span>

<div dir="ltr" align="left">

```mermaid
stateDiagram-v2
  [*] --> Inactive
  Inactive --> Active: Activate
  Active --> Inactive: Deactivate
```

</div>

نمودار بالا برای <span dir="ltr">Cinema</span> و <span dir="ltr">Auditorium</span> است. عملیات تکراری <span dir="ltr">Cinema</span> و <span dir="ltr">Deactivate</span> سالن <span dir="ltr">idempotent</span> است. فعال‌سازی سالن تنها با حداقل یک <span dir="ltr">Seat</span> فعال موفق است. تغییر <span dir="ltr">layout</span> سالن فعال با <span dir="ltr">`ActiveLayoutCannotChange`</span> رد می‌شود.

<div dir="ltr" align="left">

```mermaid
stateDiagram-v2
  [*] --> Inactive
  Inactive --> Active: Activate
  Inactive --> Archived: Archive
  Active --> Archived: Archive
```

</div>

<span dir="ltr">Movie</span> آرشیوشده دوباره فعال نمی‌شود. ورودی نامعتبر با <span dir="ltr">argument exception</span> رد می‌شود. در عملیات <span dir="ltr">layout</span> و <span dir="ltr">lifecycle</span> مقدار <span dir="ltr">outcome</span> تغییر، عدم تغییر و رد را مشخص می‌کند. <span dir="ltr">application handler</span> آینده <span dir="ltr">outcome</span> رد را به <span dir="ltr">Result</span> با خطای متعلق به <span dir="ltr">Catalog</span> تبدیل می‌کند.

| <span dir="ltr">Invariant</span> | مالک |
|---|---|
| شناسه معتبر، شماره، <span dir="ltr">ID</span> و موقعیت یکتای صندلی | <span dir="ltr">Auditorium</span> |
| مدت فیلم مثبت و <span dir="ltr">classification</span> غیرخالی | <span dir="ltr">Movie</span> |
| وجود <span dir="ltr">Cinema</span> هنگام ساخت <span dir="ltr">Auditorium</span> | <span dir="ltr">Application</span> و <span dir="ltr">persistence</span> |
| نام سالن یکتا در <span dir="ltr">Cinema</span> | سیاست <span dir="ltr">Application</span> و <span dir="ltr">constraint</span> دیتابیس |
| نداشتن <span dir="ltr">screening</span> فعال یا آینده هنگام تغییر <span dir="ltr">layout</span> | هماهنگی آینده <span dir="ltr">Scheduling</span> |
| نداشتن <span dir="ltr">booking</span> فعال هنگام لغو <span dir="ltr">screening</span> | هماهنگی <span dir="ltr">Scheduling</span> و <span dir="ltr">Booking</span> |

<span dir="ltr">LayoutVersion</span> فقط با تغییر واقعی <span dir="ltr">layout</span> افزایش می‌یابد. ورودی قبل از جایگزینی کامل بررسی و بر اساس <span dir="ltr">row</span> و <span dir="ltr">position</span> مرتب می‌شود. <span dir="ltr">caller</span> باید <span dir="ltr">SeatId</span> موجود را برای صندلی حفظ‌شده ارسال کند. قواعد محلی اثبات نمی‌کنند که <span dir="ltr">screening</span> به <span dir="ltr">layout</span> ارجاع ندارد. <span dir="ltr">Screening</span> آینده باید <span dir="ltr">snapshot</span> غیرقابل تغییر از <span dir="ltr">layout</span> در زمان ایجاد <span dir="ltr">inventory</span> نگه دارد تا تغییر بعدی، بلیت تاریخی را عوض نکند.

## <span dir="ltr">Value Object</span> و <span dir="ltr">Domain Event</span>

<span dir="ltr">Address</span> کشور، شهر و خیابان <span dir="ltr">trim</span> شده دارد و <span dir="ltr">postal code</span> اختیاری و غیرعددی را می‌پذیرد. <span dir="ltr">CinemaName</span>، <span dir="ltr">AuditoriumName</span> و <span dir="ltr">SeatNumber</span> موجود استفاده می‌شوند. <span dir="ltr">classification</span> رشته‌ای قابل توسعه است و به نظام یک کشور وابسته نیست. <span dir="ltr">Domain event</span>های <span dir="ltr">Created</span>، <span dir="ltr">LayoutChanged</span>، <span dir="ltr">Deactivated</span> و <span dir="ltr">Archived</span> با زمان صریح <span dir="ltr">UTC</span> و <span dir="ltr">payload</span> شناسه ساخته می‌شوند. رخدادهای <span dir="ltr">layout</span> و <span dir="ltr">lifecycle</span> ممکن است بعداً به <span dir="ltr">integration event</span> تبدیل شوند؛ <span dir="ltr">dispatch</span> و <span dir="ltr">publication</span> اینجا وجود ندارد.

## <span dir="ltr">Persistence ignorance</span>

فایل‌های اصلی در <span dir="ltr">`src/Modules/Catalog/Catalog.Domain/Cinemas/Cinema.cs`</span>، <span dir="ltr">`Auditoriums/Auditorium.cs`</span> و <span dir="ltr">`Movies/Movie.cs`</span> هستند. <span dir="ltr">Domain</span> به <span dir="ltr">EF</span> یا <span dir="ltr">HTTP</span> وابسته نیست. در <span dir="ltr">Task 006</span> باید <span dir="ltr">mapping</span> شناسه‌های قوی، <span dir="ltr">value object</span>ها و <span dir="ltr">backing field</span> مجموعه <span dir="ltr">Seat</span> و <span dir="ltr">materialization</span> واقعی سازنده‌ها و <span dir="ltr">setter</span>ها آزمایش شود.

| <span dir="ltr">Constraint</span> آینده | محدوده |
|---|---|
| <span dir="ltr">FK</span> سالن به سینما | <span dir="ltr">Catalog</span> |
| نام سالن یکتا در سینما | <span dir="ltr">Catalog</span> |
| <span dir="ltr">SeatId</span> و شماره و موقعیت یکتا در سالن | <span dir="ltr">Catalog</span> |
| شناسه تجاری سینما در صورت تعریف قانون | <span dir="ltr">Catalog</span> |

## پرسش‌های <span dir="ltr">Senior</span>

**چرا همه سالن‌ها داخل <span dir="ltr">Cinema</span> نیستند؟** حجم <span dir="ltr">layout</span> و نرخ تغییر سالن مستقل است و قفل کردن کل سینما برای ویرایش یک سالن مرز <span dir="ltr">consistency</span> را بزرگ می‌کند.

**آیا غیرفعال بودن سالن برای تغییر <span dir="ltr">layout</span> کافی است؟** برای <span dir="ltr">invariant</span> محلی بله؛ وجود نمایش‌های آینده باید از طریق هماهنگی <span dir="ltr">Scheduling</span> بررسی شود.

**چرا <span dir="ltr">SeatId</span> را دوباره تولید نکنیم؟** ارجاع تاریخی به هویت فیزیکی نیاز دارد و <span dir="ltr">caller</span> باید شناسه صندلی حفظ‌شده را ارسال کند.

**چرا <span dir="ltr">UUIDv7</span> ترتیب کامل تضمین نمی‌کند؟** همزمانی و ساعت چند <span dir="ltr">instance</span> می‌تواند ترتیب دقیق ایجاد را متفاوت کند.

<span dir="ltr">SeatId</span> برای تغییر شماره، موقعیت، نوع و وضعیت فعال حفظ می‌شود. صندلی جدید <span dir="ltr">ID</span> جدید دارد و حذف با حذف از <span dir="ltr">layout</span> انجام می‌شود. تغییر <span dir="ltr">ID</span> صندلی با همان شماره، موقعیت، نوع و وضعیت رد می‌شود. جایگزینی عمدی صندلی فیزیکی با حذف و افزودن قابل بیان است. اگر <span dir="ltr">caller</span> شناسه و یک ویژگی را همزمان تغییر دهد، سیستم آن را حذف و افزودن تلقی می‌کند؛ از برچسب یا موقعیت قابل تغییر نمی‌توان هویت واقعی را با قطعیت استنتاج کرد. این قانون اثبات مالکیت تاریخی یا یکتایی سراسری <span dir="ltr">ID</span> نیست؛ <span dir="ltr">persistence</span> و <span dir="ltr">Scheduling</span> باید آن را بررسی کنند.

برای <span dir="ltr">EF Core</span>، <span dir="ltr">Cinema</span> و <span dir="ltr">Movie</span> سازنده خصوصی با پارامتر دارند و <span dir="ltr">Auditorium</span> علاوه بر <span dir="ltr">ID</span> و نام، <span dir="ltr">view</span> فقط خواندنی مجموعه دارد. <span dir="ltr">Seat</span> سازنده داخلی با <span dir="ltr">specification</span> و <span dir="ltr">property</span>های فقط خواندنی دارد. انتخاب <span dir="ltr">constructor binding</span>، <span dir="ltr">value converter</span> شناسه‌ها و <span dir="ltr">mapping Address</span> و <span dir="ltr">backing field</span> باید در <span dir="ltr">Task 006</span> با <span dir="ltr">materialization</span> واقعی اثبات شود. <span dir="ltr">PendingEvents</span> باید از <span dir="ltr">persistence</span> حذف شود.

## <span dir="ltr">Auditorium persistence concurrency</span>

<span dir="ltr">`LayoutVersion`</span> <span dir="ltr">is the business version of the seat arrangement</span>. <span dir="ltr">It changes only when</span> <span dir="ltr">`ConfigureLayout`</span> <span dir="ltr">makes a meaningful layout change</span>. <span dir="ltr">`Revision`</span> <span dir="ltr">is an application-managed aggregate concurrency token</span>. <span dir="ltr">It starts at zero and increases once for each meaningful rename, layout change, activation, or deactivation, including lifecycle changes that do not alter the layout</span>. <span dir="ltr">No-op and rejected operations leave both values unchanged</span>. <span dir="ltr">Both counters use checked arithmetic before domain state is changed</span>.

<span dir="ltr">Catalog persistence maps</span> <span dir="ltr">`Revision`</span> <span dir="ltr">to required PostgreSQL</span> <span dir="ltr">`bigint`</span> <span dir="ltr">and marks it as an EF concurrency token</span>. <span dir="ltr">EF includes the previously loaded revision in the root</span> <span dir="ltr">`UPDATE`</span> <span dir="ltr">predicate and writes the new revision</span>. <span dir="ltr">`LayoutVersion`</span> <span dir="ltr">is not a concurrency token</span>. <span dir="ltr">Layout changes always update the aggregate root revision even if only child Seat properties changed</span>. <span dir="ltr">A stale write raises</span> <span dir="ltr">`DbUpdateConcurrencyException`</span>; <span dir="ltr">the persistence layer does not retry automatically</span>.

<span dir="ltr">A failed concurrency operation must not be blindly retried using the same mutated aggregate or DbContext</span>. <span dir="ltr">A future application handler must reload current state, re-evaluate business rules, then reject or deliberately retry the command</span>. <span dir="ltr">No-op operations issue no SQL through</span> <span dir="ltr">`SaveChanges`</span>, <span dir="ltr">so they do not check for a concurrent revision change</span>. <span dir="ltr">Direct child mutations</span>, <span dir="ltr">`ExecuteUpdate`</span>, <span dir="ltr">and raw SQL can bypass aggregate revision protection</span>; <span dir="ltr">future workflows must not use them without equivalent safeguards</span>.

<span dir="ltr">Cinema and Movie concurrency policies must be decided before exposing their mutable application endpoints</span>. <span dir="ltr">HTTP conflict mapping, client expected-revision contracts, and application retry orchestration are deferred</span>. <span dir="ltr">Complete Auditorium aggregate loading is also still required before layout mutation workflows</span>.


<span dir="ltr">Persisted enum values are explicit and stable: CinemaStatus is Inactive=0, Active=1</span>; <span dir="ltr">AuditoriumStatus is Inactive=0, Active=1</span>; <span dir="ltr">SeatType is Standard=0, VIP=1, Accessible=2</span>; <span dir="ltr">and MovieStatus is Inactive=0, Active=1, Archived=2</span>. <span dir="ltr">PostgreSQL check constraints reject values outside these sets</span>.

</div>
