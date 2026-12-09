namespace CinemaTicket.Application.Results;

public sealed class Result : IResult<Result>
{
    private readonly Error? _error;
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error? Error => _error;

    private Result(bool isSuccess, Error? error)
    {
        if (isSuccess == (error is not null)) throw new ArgumentException("Success must have no error; failure must have an error.");
        IsSuccess = isSuccess;
        _error = error;
    }

    public static Result Success() => new(true, null);
    public static Result Failure(Error error) => new(false, error ?? throw new ArgumentNullException(nameof(error)));
    static Result IResult<Result>.Failure(Error error) => Failure(error);
    public static Result<T> Success<T>(T value) => Result<T>.Success(value);
    public static Result<T> Failure<T>(Error error) => Result<T>.Failure(error);
}
