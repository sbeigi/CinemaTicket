using Catalog.Contracts;
using CinemaTicket.Application.Cqrs;
using CinemaTicket.Application.Results;
using FluentValidation;
using Scheduling.Domain;

namespace Scheduling.Application;
public sealed record SeatDto(Guid SeatId, string Number, int Row, int Position, string Category);
public sealed record ScreeningDto(Guid Id, Guid CinemaId, Guid AuditoriumId, Guid MovieId, DateTimeOffset StartsAtUtc, int LayoutVersion, IReadOnlyList<SeatDto> Seats)
{
    public static ScreeningDto From(Screening s) => new(s.Id.Value, s.CinemaId, s.AuditoriumId, s.MovieId, s.StartsAtUtc, s.LayoutVersion,
        s.Seats.OrderBy(x => x.Row).ThenBy(x => x.Position).Select(x => new SeatDto(x.SeatId, x.Number, x.Row, x.Position, x.Category)).ToArray());
}
public interface IScreeningStore
{
    Task AddAsync(Screening screening, CancellationToken cancellationToken);
    Task<Screening?> FindAsync(ScreeningId id, CancellationToken cancellationToken);
}
public sealed record CreateScreeningCommand(Guid CinemaId, Guid AuditoriumId, Guid MovieId, DateTimeOffset StartsAtUtc) : ICommand<ScreeningDto>;
public sealed class CreateScreeningValidator : AbstractValidator<CreateScreeningCommand>
{
    public CreateScreeningValidator()
    {
        RuleFor(x => x.CinemaId).NotEmpty().WithErrorCode("Scheduling.CinemaId.Required");
        RuleFor(x => x.AuditoriumId).NotEmpty().WithErrorCode("Scheduling.AuditoriumId.Required");
        RuleFor(x => x.MovieId).NotEmpty().WithErrorCode("Scheduling.MovieId.Required");
        RuleFor(x => x.StartsAtUtc).Must(x => x != default && x.Offset == TimeSpan.Zero).WithMessage("A UTC start time is required.").WithErrorCode("Scheduling.StartTime.Invalid");
    }
}
public sealed class CreateScreeningHandler(ISchedulingCatalog catalog, IScreeningStore store) : ICommandHandler<CreateScreeningCommand, ScreeningDto>
{
    public async Task<Result<ScreeningDto>> HandleAsync(CreateScreeningCommand command, CancellationToken cancellationToken)
    {
        var result = await catalog.GetLayoutAsync(command.CinemaId, command.AuditoriumId, command.MovieId, cancellationToken);
        if (result.Status != SchedulingCatalogStatus.Eligible)
        {
            var missing = result.Status is SchedulingCatalogStatus.CinemaMissing or SchedulingCatalogStatus.AuditoriumMissing or SchedulingCatalogStatus.MovieMissing;
            return Result<ScreeningDto>.Failure(new Error($"Scheduling.Catalog.{result.Status}", "Catalog references are missing or ineligible for scheduling.", missing ? ErrorType.NotFound : ErrorType.BusinessRuleViolation));
        }
        var layout = result.Layout!;
        var screening = new Screening(ScreeningId.New(), command.CinemaId, command.AuditoriumId, command.MovieId, command.StartsAtUtc, layout.LayoutVersion,
            layout.Seats.Select(x => new ScreeningSeat(x.SeatId, x.Number, x.Row, x.Position, x.Category)));
        await store.AddAsync(screening, cancellationToken);
        return Result<ScreeningDto>.Success(ScreeningDto.From(screening));
    }
}
public sealed record GetScreeningQuery(Guid Id) : IQuery<ScreeningDto>;
public sealed class GetScreeningHandler(IScreeningStore store) : IQueryHandler<GetScreeningQuery, ScreeningDto>
{
    public async Task<Result<ScreeningDto>> HandleAsync(GetScreeningQuery query, CancellationToken cancellationToken)
    {
        if (query.Id == Guid.Empty) return Result<ScreeningDto>.Failure(new Error("Scheduling.Screening.NotFound", "Screening was not found.", ErrorType.NotFound));
        var screening = await store.FindAsync(ScreeningId.From(query.Id), cancellationToken);
        return screening is null ? Result<ScreeningDto>.Failure(new Error("Scheduling.Screening.NotFound", "Screening was not found.", ErrorType.NotFound)) : Result<ScreeningDto>.Success(ScreeningDto.From(screening));
    }
}
