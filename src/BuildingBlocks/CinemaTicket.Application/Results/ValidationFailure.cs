namespace CinemaTicket.Application.Results;

public sealed record ValidationFailure(string Field, string Code, string Description);
