namespace CinemaTicket.Application.Results;

public sealed class Result<T> : IResult<Result<T>>
{
    private readonly T? _value;
    private readonly Error? _error;
    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public Error? Error => _error;
    public T Value => IsSuccess ? _value! : throw new InvalidOperationException("A failed result has no value.");

    private Result(T? value, Error? error, bool isSuccess)
    {
        if (isSuccess == (error is not null) || (isSuccess && value is null)) throw new ArgumentException("Success requires a non-null value and no error; failure requires an error.");
        _value = value;
        _error = error;
        IsSuccess = isSuccess;
    }

    public static Result<T> Success(T value) => value is null
        ? throw new ArgumentNullException(nameof(value), "Successful generic results require a non-null value.")
        : new(value, null, true);
    public static Result<T> Failure(Error error) => new(default, error ?? throw new ArgumentNullException(nameof(error)), false);
    static Result<T> IResult<Result<T>>.Failure(Error error) => Failure(error);
}
