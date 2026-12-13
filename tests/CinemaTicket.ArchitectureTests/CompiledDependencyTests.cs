using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Xunit;

namespace CinemaTicket.ArchitectureTests;

public sealed class CompiledDependencyTests
{
    // These are permitted assembly references, including intentional transitive compile references.
    private static readonly Dictionary<string, string[]> Allowed = new(StringComparer.Ordinal)
    {
        ["CinemaTicket.SharedKernel"] = [],
        ["CinemaTicket.Application"] = ["CinemaTicket.SharedKernel"],
        ["CinemaTicket.Infrastructure"] = ["CinemaTicket.Application", "CinemaTicket.SharedKernel"],
        ["Catalog.Domain"] = ["CinemaTicket.SharedKernel"],
        ["Catalog.Contracts"] = [],
        ["Catalog.Application"] = ["Catalog.Domain", "Catalog.Contracts", "CinemaTicket.Application", "CinemaTicket.SharedKernel"],
        ["Catalog.Infrastructure"] = ["Catalog.Application", "Catalog.Domain", "Catalog.Contracts", "CinemaTicket.Application", "CinemaTicket.Infrastructure", "CinemaTicket.SharedKernel"],
        ["Catalog.Presentation"] = ["Catalog.Application", "Catalog.Contracts", "CinemaTicket.Application"],
        ["Scheduling.Contracts"] = [],
        ["Scheduling.Domain"] = ["CinemaTicket.SharedKernel"],
        ["Scheduling.Application"] = ["Scheduling.Domain", "Catalog.Contracts", "CinemaTicket.Application", "CinemaTicket.SharedKernel"],
        ["Scheduling.Infrastructure"] = ["Scheduling.Application", "Scheduling.Domain", "Scheduling.Contracts", "Catalog.Contracts", "CinemaTicket.Application", "CinemaTicket.Infrastructure", "CinemaTicket.SharedKernel"],
        ["Scheduling.Presentation"] = ["Scheduling.Application", "CinemaTicket.Application"],
        ["Booking.Domain"] = [],
        ["Booking.Contracts"] = [],
        ["Booking.Application"] = ["Booking.Domain", "Booking.Contracts", "Scheduling.Contracts", "CinemaTicket.Application"],
        ["Booking.Infrastructure"] = ["Booking.Application", "Booking.Domain", "Booking.Contracts", "Scheduling.Contracts", "CinemaTicket.Application", "CinemaTicket.Infrastructure"],
        ["Booking.Presentation"] = ["Booking.Application", "Booking.Contracts", "CinemaTicket.Application"],
        ["Payments.Domain"] = [],
        ["Payments.Contracts"] = [],
        ["Payments.Application"] = ["Payments.Domain", "Payments.Contracts", "Booking.Contracts", "CinemaTicket.Application"],
        ["Payments.Infrastructure"] = ["Payments.Application", "Payments.Domain", "Payments.Contracts", "CinemaTicket.Application", "CinemaTicket.Infrastructure"],
        ["Payments.Presentation"] = ["Payments.Application", "CinemaTicket.Application"],
        ["Ticketing.Contracts"] = [],
        ["Ticketing.Domain"] = [],
        ["Ticketing.Application"] = ["Ticketing.Contracts", "Ticketing.Domain", "Booking.Contracts"],
        ["Ticketing.Infrastructure"] = ["Ticketing.Application", "Ticketing.Contracts", "Ticketing.Domain"],
        ["Fulfillment.Domain"] = [],
        ["Fulfillment.Application"] = ["Fulfillment.Domain", "Payments.Contracts", "Ticketing.Contracts", "CinemaTicket.Application"],
        ["Fulfillment.Infrastructure"] = ["Fulfillment.Application", "Fulfillment.Domain", "Booking.Contracts",
            "Payments.Contracts", "CinemaTicket.Application", "CinemaTicket.Infrastructure"],
        ["CinemaTicket.Api"] = ["Catalog.Presentation", "Catalog.Infrastructure", "CinemaTicket.Application", "CinemaTicket.Infrastructure", "Scheduling.Application",
            "Scheduling.Infrastructure", "Scheduling.Presentation", "Booking.Application", "Booking.Infrastructure", "Booking.Presentation",
            "Payments.Application", "Payments.Contracts", "Payments.Infrastructure", "Payments.Presentation",
            "Ticketing.Infrastructure", "Fulfillment.Application", "Fulfillment.Infrastructure"]
    };

    [Fact]
    public void Compiled_production_assemblies_obey_dependency_boundaries()
    {
        var graph = Allowed.Keys.ToDictionary(name => name, name =>
            References(Path.Combine(AppContext.BaseDirectory, $"{name}.dll")));

        foreach (var (name, references) in graph)
            Assert.DoesNotContain(references, reference => IsForbidden(name, reference));

        foreach (var name in graph.Keys)
            Assert.False(Reaches(name, name, graph, new HashSet<string>()), $"Circular assembly dependency at {name}.");
    }

    [Fact]
    public void Compiled_fixture_exposes_real_references_rejected_in_contracts()
    {
        // Force a real typed assembly reference in this fixture.
        var fixture = References(typeof(CompiledDependencyTests).Assembly.Location);
        Assert.Equal("CinemaTicket.Api", typeof(Program).Assembly.GetName().Name);
        Assert.Contains("CinemaTicket.Api", fixture);
        Assert.Contains("CinemaTicket.Api", fixture.Where(reference => IsForbidden("Catalog.Contracts", reference)));
    }

    [Theory]
    [InlineData("Catalog.Contracts", "Catalog.Domain")]
    [InlineData("Catalog.Contracts", "Npgsql")]
    [InlineData("Catalog.Domain", "Microsoft.EntityFrameworkCore")]
    [InlineData("CinemaTicket.SharedKernel", "Microsoft.AspNetCore.Http")]
    [InlineData("CinemaTicket.Application", "Catalog.Infrastructure")]
    [InlineData("Catalog.Application", "Microsoft.AspNetCore.Http")]
    [InlineData("Catalog.Presentation", "Booking.Infrastructure")]
    [InlineData("Scheduling.Contracts", "Scheduling.Domain")]
    [InlineData("Booking.Contracts", "Booking.Domain")]
    [InlineData("Booking.Domain", "Microsoft.EntityFrameworkCore")]
    [InlineData("Booking.Application", "Scheduling.Domain")]
    [InlineData("Booking.Infrastructure", "Scheduling.Infrastructure")]
    [InlineData("Booking.Infrastructure", "Catalog.Infrastructure")]
    [InlineData("Booking.Presentation", "Booking.Infrastructure")]
    [InlineData("CinemaTicket.Api", "CinemaTicket.IntegrationTests")]
    public void Forbidden_reference_examples_are_rejected(string source, string reference) =>
        Assert.True(IsForbidden(source, reference));

    private static bool IsForbidden(string source, string reference)
    {
        if (reference.EndsWith("Tests", StringComparison.Ordinal) || reference.StartsWith("xunit", StringComparison.OrdinalIgnoreCase))
            return true;

        if (Allowed.ContainsKey(reference) || reference.StartsWith("CinemaTicket.", StringComparison.Ordinal) ||
            reference.Split('.').Any(part => part is "Domain" or "Application" or "Infrastructure" or "Presentation" or "Contracts"))
            return !Allowed[source].Contains(reference);

        if (source.EndsWith(".Domain", StringComparison.Ordinal) || source.EndsWith(".Contracts", StringComparison.Ordinal) ||
            source == "CinemaTicket.SharedKernel")
            return reference != "netstandard" && reference != "System" && !reference.StartsWith("System.", StringComparison.Ordinal);

        return source.EndsWith(".Application", StringComparison.Ordinal) &&
            (reference.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) ||
             reference.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) ||
             reference.StartsWith("Npgsql", StringComparison.Ordinal));
    }

    private static string[] References(string path)
    {
        using var stream = File.OpenRead(path);
        using var pe = new PEReader(stream);
        var metadata = pe.GetMetadataReader();
        return metadata.AssemblyReferences.Select(handle =>
            metadata.GetString(metadata.GetAssemblyReference(handle).Name)).ToArray();
    }

    private static bool Reaches(string start, string current, Dictionary<string, string[]> graph, HashSet<string> visited) =>
        visited.Add(current) && graph[current].Where(graph.ContainsKey)
            .Any(next => next == start || Reaches(start, next, graph, visited));
}
