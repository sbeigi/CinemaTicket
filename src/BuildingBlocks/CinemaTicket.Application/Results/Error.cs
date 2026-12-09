using System.Collections.ObjectModel;
using System.Text.RegularExpressions;

namespace CinemaTicket.Application.Results;

public sealed class Error : IEquatable<Error>
{
    private static readonly Regex CodePattern = new("\\A[A-Za-z0-9]+(?:\\.[A-Za-z0-9]+)+\\z", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    internal static bool IsApplicationCode(string? code) => code is not null && CodePattern.IsMatch(code);

    private readonly ReadOnlyCollection<ValidationFailure> _validationErrors;

    public string Code { get; }
    public string Description { get; }
    public ErrorType Type { get; }
    public IReadOnlyList<ValidationFailure> ValidationErrors => _validationErrors;

    public Error(string code, string description, ErrorType type, IEnumerable<ValidationFailure>? validationErrors = null)
    {
        if (!IsApplicationCode(code)) throw new ArgumentException("Error code must be a stable dotted identifier.", nameof(code));
        if (string.IsNullOrWhiteSpace(description)) throw new ArgumentException("Description is required.", nameof(description));
        if (!Enum.IsDefined(type)) throw new ArgumentOutOfRangeException(nameof(type));
        Code = code;
        Description = description;
        Type = type;
        var details = validationErrors?.ToArray() ?? [];
        if (type != ErrorType.Validation && details.Length > 0) throw new ArgumentException("Field errors are valid only for validation errors.", nameof(validationErrors));
        if (details.Any(item => string.IsNullOrWhiteSpace(item.Field) || !IsApplicationCode(item.Code) || string.IsNullOrWhiteSpace(item.Description)))
            throw new ArgumentException("Validation details must have a field, dotted code, and description.", nameof(validationErrors));
        _validationErrors = Array.AsReadOnly(details);
    }

    public bool Equals(Error? other) => other is not null && Code == other.Code && Description == other.Description && Type == other.Type && ValidationErrors.SequenceEqual(other.ValidationErrors);
    public override bool Equals(object? obj) => obj is Error other && Equals(other);
    public override int GetHashCode()
    {
        var hash = new HashCode(); hash.Add(Code); hash.Add(Description); hash.Add(Type);
        foreach (var detail in ValidationErrors) hash.Add(detail);
        return hash.ToHashCode();
    }

    public static Error Validation(string code, string description, params ValidationFailure[] details) => new(code, description, ErrorType.Validation, details);
}
