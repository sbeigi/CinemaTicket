# Engineering guidance

- Keep modules as ownership boundaries; domain has no framework or infrastructure dependencies.
- Application depends on its domain/contracts and suitable building blocks; infrastructure depends inward; presentation depends on application/contracts. Host is the composition root.
- Use file-scoped namespaces, nullable references, implicit usings, constructor injection, and sealed implementations where appropriate.
- Add tests for behavior and architecture boundaries. Verify with `dotnet restore`, `dotnet build`, and `dotnet test`.
- Do not make unapproved architectural changes. Preserve business invariants and avoid unnecessary abstractions.
- Use stable, compatible, non-vulnerable dependencies; manage versions centrally and keep NuGet Audit enabled.
- Return `Result` for expected application outcomes; reserve exceptions for unexpected/programming/infrastructure failures. Keep HTTP status and ProblemDetails mapping in Presentation/Host, never Domain or Application.
- Do not expose exception messages or sensitive request data in client responses; preserve cancellation semantics and log unexpected exceptions once with structured context.
