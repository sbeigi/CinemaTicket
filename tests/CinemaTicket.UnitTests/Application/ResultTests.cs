using CinemaTicket.Application.Results;
using Xunit;

namespace CinemaTicket.UnitTests.Application;

public sealed class ResultTests
{
    private static Error NotFound => new("Catalog.Cinema.NotFound", "Cinema was not found.", ErrorType.NotFound);

    [Fact]
    public void Non_generic_result_has_unambiguous_success_and_failure_states()
    {
        var success = Result.Success();
        Assert.True(success.IsSuccess); Assert.False(success.IsFailure); Assert.Null(success.Error);
        var failure = Result.Failure(NotFound);
        Assert.True(failure.IsFailure); Assert.False(failure.IsSuccess); Assert.Equal(NotFound, failure.Error);
    }

    [Fact]
    public void Generic_result_protects_value_and_success_rejects_null()
    {
        var success = Result.Success("value"); Assert.True(success.IsSuccess); Assert.Equal("value", success.Value); Assert.Null(success.Error);
        var failure = Result.Failure<string>(NotFound); Assert.True(failure.IsFailure); Assert.Equal(NotFound, failure.Error);
        Assert.Throws<InvalidOperationException>(() => _ = failure.Value);
        Assert.Throws<ArgumentNullException>(() => Result.Success<string?>(null));
    }

    [Fact]
    public void Constructors_reject_invalid_errors_and_error_is_immutable()
    {
        Assert.Throws<ArgumentNullException>(() => Result.Failure(null!));
        Assert.Throws<ArgumentException>(() => new Error("bad code", "Description", ErrorType.Failure));
        Assert.Throws<ArgumentException>(() => new Error("Catalog.Error.Bad", " ", ErrorType.Failure));
        var details = new List<ValidationFailure> { new("name", "Catalog.Name.Required", "Required") };
        var validation = Error.Validation("Catalog.Name.Invalid", "Invalid name.", details.ToArray());
        details.Add(new("other", "Catalog.Other.Invalid", "Invalid"));
        Assert.Single(validation.ValidationErrors);
        var exposed = Assert.IsAssignableFrom<IList<ValidationFailure>>(validation.ValidationErrors);
        Assert.Throws<NotSupportedException>(() => exposed.Clear());
        Assert.Equal(validation, Error.Validation("Catalog.Name.Invalid", "Invalid name.", new ValidationFailure("name", "Catalog.Name.Required", "Required")));
    }

    [Fact]
    public void Validation_error_supports_multiple_field_failures()
    {
        var error = Error.Validation("Catalog.Cinema.Invalid", "Cinema is invalid.",
            new("name", "Catalog.Cinema.Name.Required", "Name is required."),
            new("name", "Catalog.Cinema.Name.Length", "Name is too long."));
        Assert.Equal(2, error.ValidationErrors.Count);
        Assert.All(error.ValidationErrors, detail => Assert.Equal("name", detail.Field));
    }
}
