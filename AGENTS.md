# Engineering guidance

- Keep modules as ownership boundaries; domain has no framework or infrastructure dependencies.
- Application depends on its domain/contracts and suitable building blocks; infrastructure depends inward; presentation depends on application/contracts. Host is the composition root.
- Use file-scoped namespaces, nullable references, implicit usings, constructor injection, and sealed implementations where appropriate.
- Add tests for behavior and architecture boundaries. Verify with `dotnet restore`, `dotnet build`, and `dotnet test`.
- Do not make unapproved architectural changes. Preserve business invariants and avoid unnecessary abstractions.
- Use stable, compatible, non-vulnerable dependencies; manage versions centrally and keep NuGet Audit enabled.
- Return `Result` for expected application outcomes; reserve exceptions for unexpected/programming/infrastructure failures. Keep HTTP status and ProblemDetails mapping in Presentation/Host, never Domain or Application.
- Do not expose exception messages or sensitive request data in client responses; preserve cancellation semantics and log unexpected exceptions once with structured context.
- Verify acceptance criteria individually; passing tests alone do not prove complete coverage. Report unimplemented requirements explicitly and do not silently omit security or correctness work.
- Keep test-only code out of production assemblies. Expected application failures must not accidentally become exceptions. Critical changes require regression tests.
- Architecture tests must describe their actual coverage; performance claims require measurements. Completion reports must provide concrete evidence.
- Use stable module-owned dotted codes with WithErrorCode. Missing and nonconforming codes use the generic public fallback with the original code retained for application diagnostics.
- Register one scoped handler per request contract and keep constructors free of business side effects. Resolve dispatchers inside an HTTP or worker scope.
- When a module implements durable request replay, commit the request claim, business writes, and replay result together. Keep the replay result separate from mutable read state. Resolve an uncertain commit through the original request identity before attempting the write again.

## Project objective and current priorities

CinemaTicket is an advanced .NET engineering laboratory, not a commercial cinema platform. Prioritize Booking, Payments, Outbox, Inbox, Saga, Ticketing, concurrency, distributed consistency, and failure recovery. Keep Catalog work intentionally small: maintain its existing persistence foundations and avoid expanding it into a complete CRUD product. Near-term work should focus on one representative vertical slice, minimal screening inventory, and advanced Booking. Preserve the existing module boundaries and require explicit authorization before changing or resetting the local development database.
