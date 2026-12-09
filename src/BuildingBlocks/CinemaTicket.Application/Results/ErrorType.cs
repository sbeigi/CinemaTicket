namespace CinemaTicket.Application.Results;

public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,
    BusinessRuleViolation,
    Unavailable,
    Failure
}
