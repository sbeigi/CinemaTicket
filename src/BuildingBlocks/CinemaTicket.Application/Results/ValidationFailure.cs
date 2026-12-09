namespace CinemaTicket.Application.Results;

public sealed record ValidationFailure(string Field, string Code, string Description)
{
    // Diagnostic only. The public application code remains Code.
    public string? OriginalValidatorCode { get; init; }
}
