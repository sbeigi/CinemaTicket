# Error handling در CinemaTicket

این سند سیاست خطا و تصمیم‌های پیاده‌سازی را توضیح می‌دهد. خطاهای مورد انتظار application با `Result` بازمی‌گردند؛ خطاهای غیرمنتظره در مرز HTTP به Problem Details امن تبدیل می‌شوند.

## Result Pattern و expected failure

**مسئله:** شکست معمولی مثل نبود resource نباید exception و کنترل‌جریان پرهزینه باشد. `Result`, `Result<T>`, `Error`, `ErrorType` در `src/BuildingBlocks/CinemaTicket.Application/Results/` قرار دارند تا application مستقل از ASP.NET، EF و logging بماند. کلاس‌های sealed با سازنده خصوصی باعث می‌شوند default struct state مبهم ایجاد نشود. generic success مقدار null نمی‌پذیرد؛ دسترسی `Value` در failure exception برنامه‌نویسی می‌دهد. مجموعه validation کپی و فقط‌خواندنی است.

جایگزین struct allocation کمتر دارد ولی default value، nullable generics و invariants را پیچیده می‌کند. exception برای مسیرهای پرتکرار رد تجاری مناسب نیست؛ throw/catch هزینه‌ی ساخت stack و unwinding دارد اما اینجا benchmark ادعا نمی‌کنیم. سؤال: نتیجه‌ی failure بدون error چه معنایی دارد؟ قرارداد ناقص است؛ ساختار این حالت را نمی‌سازد. آیا Result خطای دیتابیس را می‌بلعد؟ خیر؛ خطای زیرساخت exceptional است و باید به boundary برسد.

## Typed Error و Business Invariant

`Error` کد dotted پایدار، توضیح امن، نوع و جزئیات اختیاری فیلد دارد. Catalog آینده errorهای خودش را در مالکیت ماژول تعریف می‌کند؛ کاتالوگ سراسری همه businessها ساخته نشده است. کد نباید status HTTP، نام exception، SQL یا متن ترجمه‌شده باشد. توضیح برای مصرف‌کننده است و نباید راز داشته باشد.

Validation حین ساخت object با exception آرگومان حفظ می‌شود چون object نامعتبر نباید ساخته شود؛ رد قابل انتظار یک use case با Result است. invariant شکسته یا خطای برنامه exception است. جایگزین، exception hierarchy یا Result جامع برای هر لایه بود؛ هر دو اکنون پیچیدگی اضافه می‌کنند. سؤال: عدم موجودیت Result است یا exception؟ نتیجه‌ی عادی جست‌وجو است، پس Result.NotFound. کجا ورودی را validate کنیم؟ transport shape در presentation، invariant در domain/application.

## ProblemDetails و HTTP

`src/Modules/Catalog/Catalog.Presentation/ResultHttpMapping.cs` نگاشت خطا را خارج از Application انجام می‌دهد؛ endpoint موفقیت را خودش به `TypedResults.Ok/Created/NoContent` نگاشت می‌کند. RFC 9457 response دارای `type`, `title`, `status`, `detail`, `instance` و extensionهای پایدار `code`, `traceId` است. Validation جزئیات فیلد را در ساختار validation response می‌دهد.

سیاست فعلی: Validation 400، NotFound 404، Conflict 409، Unauthorized 401 با WWW-Authenticate موقت Bearer، Forbidden 403، BusinessRuleViolation 422، Unavailable فقط برای dependency موقت شناخته‌شده 503، Failure/نوع ناشناخته 500. 401 واقعی باید در آینده challenge احراز هویت فعال را حفظ کند. همه‌ی failureهای دامنه 400 نیستند. سؤال: چرا business rule 422؟ درخواست از نظر شکل معتبر است ولی محتوایش قابل اجرا نیست؛ رقابت resource که conflict است 409 می‌ماند. چرا success mapper عمومی نداریم؟ endpoint باید معنا و status موفقیت را انتخاب کند.

## IExceptionHandler، IProblemDetailsService و امنیت

`src/Hosts/CinemaTicket.Api/GlobalExceptionHandler.cs` با `UseExceptionHandler`, `AddProblemDetails` و `IExceptionHandler` در boundary قرار دارد. فقط exception غیرمنتظره با قالب ثابت 500 برمی‌گردد؛ پیام exception، stack، مسیر فایل، SQL و secret به client نمی‌رود. logger داخلی exception، trace ID، method و path را با template ساختاریافته ثبت می‌کند؛ body درخواست ثبت نمی‌شود. خطای business در mapper لاگ خطای سیستم نمی‌شود.

در .NET 10 وقتی handler `true` برگرداند، diagnostics پیش‌فرض exception handled suppression می‌شوند؛ handler خودش باید log لازم را انجام دهد، و این implementation دقیقاً یک structured error log می‌نویسد. اطلاعات exception diagnostics framework را دوباره log نمی‌کنیم. اگر response شروع شده باشد قابل جایگزینی نیست و handler `false` می‌دهد.

جایگزین custom middleware بود؛ framework handler انتخاب شد تا lifecycle و ProblemDetails مشترک باشند. سؤال: اگر response streaming شروع شد چه کنیم؟ پاسخ جدید نمی‌نویسیم؛ connection ممکن است ناقص بماند. چگونه duplicate logging را کاهش می‌دهیم؟ یک مسئول logging داریم و با suppression پیش‌فرض .NET 10 همزمان framework logging تولید نمی‌شود.

## CancellationToken و زمان

اگر `OperationCanceledException` با `RequestAborted` رخ دهد، handler پاسخ نمی‌نویسد چون client قطع شده است. OCEهای دیگر خودکار client disconnect فرض نمی‌شوند و به‌عنوان وضعیت غیرمنتظره به error boundary می‌رسند؛ timeoutهای آینده باید token/منبع لغو خود را بشناسند. 499 قرارداد استاندارد HTTP نیست و client قطع‌شده آن را دریافت نمی‌کند. resilience و request timeout بعداً باید با token جدا و policy صریح integration شوند.

سؤال: آیا هر OCE را نادیده می‌گیریم؟ خیر؛ فقط token واقعی request abort را تشخیص می‌دهیم. آیا shutdown همان disconnect است؟ خیر؛ معنای token باید از منبع cancellation فهمیده شود.

## معماری و محدودیت‌ها

Presentation mapping در `src/Modules/Catalog/Catalog.Presentation/ResultHttpMapping.cs`، host handler در `src/Hosts/CinemaTicket.Api/GlobalExceptionHandler.cs`، و test-only routes در `src/Hosts/CinemaTicket.Api/ErrorHandlingTestEndpoints.cs` هستند. Result/Application به ASP.NET وابسته نیست. Authentication، authorization provider، business handlerها و timeout policy پیاده‌سازی نشده‌اند. سؤال: کد خطا چه زمانی تغییر کند؟ فقط با تغییر معنای قرارداد و migration سازگار؛ تغییر متن ترجمه‌شده کد را عوض نمی‌کند.
