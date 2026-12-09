# ADR-0003: Expected errors and HTTP exception handling

**Status:** Accepted

## Decision

Keep immutable `Result`, `Error`, and `ErrorType` in the Application building block. Map failures to RFC 9457 Problem Details in Catalog Presentation. Handle unanticipated exceptions once at the API boundary through `IExceptionHandler` and `IProblemDetailsService`.

## Consequences

Application use cases stay independent of ASP.NET Core. Endpoints choose success status codes explicitly; shared mapping handles only failed results. Error codes remain stable application identifiers, while status codes and descriptions can evolve independently. Expected errors are not logged as operational exceptions. Exceptions use safe 500 responses and structured host logging.
