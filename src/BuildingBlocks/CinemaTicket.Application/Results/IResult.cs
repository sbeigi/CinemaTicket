namespace CinemaTicket.Application.Results;

public interface IResult<out TSelf> where TSelf : IResult<TSelf>
{
    bool IsSuccess { get; }
    Error? Error { get; }
    static abstract TSelf Failure(Error error);
}
