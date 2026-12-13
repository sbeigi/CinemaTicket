using System.Xml.Linq;
using Xunit;

namespace CinemaTicket.ArchitectureTests;

public sealed class DependencyRulesTests
{
    [Fact]
    public void Project_references_follow_the_approved_dependency_direction()
    {
        var root = FindRoot();
        var projects = Directory.GetFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories);
        var edges = projects.SelectMany(project => ProjectReferences(project).Select(reference =>
                (From: RelativeProjectPath(root, project), To: RelativeProjectPath(root, Path.GetFullPath(Path.Combine(Path.GetDirectoryName(project)!, reference))))))
            .ToHashSet();

        var allowed = new HashSet<(string From, string To)>
        {
            ("Modules/Ticketing/Ticketing.Application/Ticketing.Application.csproj", "Modules/Ticketing/Ticketing.Domain/Ticketing.Domain.csproj"),
            ("Modules/Ticketing/Ticketing.Application/Ticketing.Application.csproj", "Modules/Ticketing/Ticketing.Contracts/Ticketing.Contracts.csproj"),
            ("Modules/Ticketing/Ticketing.Application/Ticketing.Application.csproj", "Modules/Booking/Booking.Contracts/Booking.Contracts.csproj"),
            ("Modules/Ticketing/Ticketing.Infrastructure/Ticketing.Infrastructure.csproj", "Modules/Ticketing/Ticketing.Application/Ticketing.Application.csproj"),
            ("Modules/Ticketing/Ticketing.Infrastructure/Ticketing.Infrastructure.csproj", "Modules/Ticketing/Ticketing.Domain/Ticketing.Domain.csproj"),
            ("Modules/Ticketing/Ticketing.Infrastructure/Ticketing.Infrastructure.csproj", "Modules/Ticketing/Ticketing.Contracts/Ticketing.Contracts.csproj"),
            ("Modules/Fulfillment/Fulfillment.Application/Fulfillment.Application.csproj", "Modules/Fulfillment/Fulfillment.Domain/Fulfillment.Domain.csproj"),
            ("Modules/Fulfillment/Fulfillment.Application/Fulfillment.Application.csproj", "Modules/Payments/Payments.Contracts/Payments.Contracts.csproj"),
            ("Modules/Fulfillment/Fulfillment.Application/Fulfillment.Application.csproj", "Modules/Ticketing/Ticketing.Contracts/Ticketing.Contracts.csproj"),
            ("Modules/Fulfillment/Fulfillment.Application/Fulfillment.Application.csproj", "BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"),
            ("Modules/Fulfillment/Fulfillment.Infrastructure/Fulfillment.Infrastructure.csproj", "Modules/Fulfillment/Fulfillment.Application/Fulfillment.Application.csproj"),
            ("Modules/Fulfillment/Fulfillment.Infrastructure/Fulfillment.Infrastructure.csproj", "Modules/Fulfillment/Fulfillment.Domain/Fulfillment.Domain.csproj"),
            ("Modules/Fulfillment/Fulfillment.Infrastructure/Fulfillment.Infrastructure.csproj", "Modules/Booking/Booking.Contracts/Booking.Contracts.csproj"),
            ("Modules/Fulfillment/Fulfillment.Infrastructure/Fulfillment.Infrastructure.csproj", "BuildingBlocks/CinemaTicket.Infrastructure/CinemaTicket.Infrastructure.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Ticketing/Ticketing.Infrastructure/Ticketing.Infrastructure.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Fulfillment/Fulfillment.Infrastructure/Fulfillment.Infrastructure.csproj"),
            ("Modules/Payments/Payments.Application/Payments.Application.csproj", "Modules/Payments/Payments.Domain/Payments.Domain.csproj"),
            ("Modules/Payments/Payments.Application/Payments.Application.csproj", "Modules/Payments/Payments.Contracts/Payments.Contracts.csproj"),
            ("Modules/Payments/Payments.Application/Payments.Application.csproj", "Modules/Booking/Booking.Contracts/Booking.Contracts.csproj"),
            ("Modules/Payments/Payments.Application/Payments.Application.csproj", "BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"),
            ("Modules/Payments/Payments.Infrastructure/Payments.Infrastructure.csproj", "Modules/Payments/Payments.Application/Payments.Application.csproj"),
            ("Modules/Payments/Payments.Infrastructure/Payments.Infrastructure.csproj", "Modules/Payments/Payments.Domain/Payments.Domain.csproj"),
            ("Modules/Payments/Payments.Infrastructure/Payments.Infrastructure.csproj", "Modules/Payments/Payments.Contracts/Payments.Contracts.csproj"),
            ("Modules/Payments/Payments.Infrastructure/Payments.Infrastructure.csproj", "BuildingBlocks/CinemaTicket.Infrastructure/CinemaTicket.Infrastructure.csproj"),
            ("Modules/Payments/Payments.Presentation/Payments.Presentation.csproj", "Modules/Payments/Payments.Application/Payments.Application.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Payments/Payments.Infrastructure/Payments.Infrastructure.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Payments/Payments.Presentation/Payments.Presentation.csproj"),
            ("Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj", "Modules/Catalog/Catalog.Contracts/Catalog.Contracts.csproj"),
            ("Modules/Scheduling/Scheduling.Domain/Scheduling.Domain.csproj", "BuildingBlocks/CinemaTicket.SharedKernel/CinemaTicket.SharedKernel.csproj"),
            ("Modules/Scheduling/Scheduling.Application/Scheduling.Application.csproj", "Modules/Scheduling/Scheduling.Domain/Scheduling.Domain.csproj"),
            ("Modules/Scheduling/Scheduling.Application/Scheduling.Application.csproj", "Modules/Catalog/Catalog.Contracts/Catalog.Contracts.csproj"),
            ("Modules/Scheduling/Scheduling.Application/Scheduling.Application.csproj", "BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"),
            ("Modules/Scheduling/Scheduling.Infrastructure/Scheduling.Infrastructure.csproj", "Modules/Scheduling/Scheduling.Application/Scheduling.Application.csproj"),
            ("Modules/Scheduling/Scheduling.Infrastructure/Scheduling.Infrastructure.csproj", "Modules/Scheduling/Scheduling.Contracts/Scheduling.Contracts.csproj"),
            ("Modules/Scheduling/Scheduling.Infrastructure/Scheduling.Infrastructure.csproj", "BuildingBlocks/CinemaTicket.Infrastructure/CinemaTicket.Infrastructure.csproj"),
            ("Modules/Scheduling/Scheduling.Presentation/Scheduling.Presentation.csproj", "Modules/Scheduling/Scheduling.Application/Scheduling.Application.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Scheduling/Scheduling.Infrastructure/Scheduling.Infrastructure.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Scheduling/Scheduling.Presentation/Scheduling.Presentation.csproj"),
            ("Modules/Booking/Booking.Application/Booking.Application.csproj", "Modules/Booking/Booking.Domain/Booking.Domain.csproj"),
            ("Modules/Booking/Booking.Application/Booking.Application.csproj", "Modules/Booking/Booking.Contracts/Booking.Contracts.csproj"),
            ("Modules/Booking/Booking.Application/Booking.Application.csproj", "Modules/Scheduling/Scheduling.Contracts/Scheduling.Contracts.csproj"),
            ("Modules/Booking/Booking.Application/Booking.Application.csproj", "BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"),
            ("Modules/Booking/Booking.Infrastructure/Booking.Infrastructure.csproj", "Modules/Booking/Booking.Application/Booking.Application.csproj"),
            ("Modules/Booking/Booking.Infrastructure/Booking.Infrastructure.csproj", "Modules/Booking/Booking.Domain/Booking.Domain.csproj"),
            ("Modules/Booking/Booking.Infrastructure/Booking.Infrastructure.csproj", "Modules/Scheduling/Scheduling.Contracts/Scheduling.Contracts.csproj"),
            ("Modules/Booking/Booking.Infrastructure/Booking.Infrastructure.csproj", "BuildingBlocks/CinemaTicket.Infrastructure/CinemaTicket.Infrastructure.csproj"),
            ("Modules/Booking/Booking.Presentation/Booking.Presentation.csproj", "Modules/Booking/Booking.Application/Booking.Application.csproj"),
            ("Modules/Booking/Booking.Presentation/Booking.Presentation.csproj", "Modules/Booking/Booking.Contracts/Booking.Contracts.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Booking/Booking.Infrastructure/Booking.Infrastructure.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Booking/Booking.Presentation/Booking.Presentation.csproj"),
            ("Modules/Catalog/Catalog.Domain/Catalog.Domain.csproj", "BuildingBlocks/CinemaTicket.SharedKernel/CinemaTicket.SharedKernel.csproj"),
            ("BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj", "BuildingBlocks/CinemaTicket.SharedKernel/CinemaTicket.SharedKernel.csproj"),
            ("BuildingBlocks/CinemaTicket.Infrastructure/CinemaTicket.Infrastructure.csproj", "BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"),
            ("Modules/Catalog/Catalog.Application/Catalog.Application.csproj", "Modules/Catalog/Catalog.Domain/Catalog.Domain.csproj"),
            ("Modules/Catalog/Catalog.Application/Catalog.Application.csproj", "Modules/Catalog/Catalog.Contracts/Catalog.Contracts.csproj"),
            ("Modules/Catalog/Catalog.Application/Catalog.Application.csproj", "BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"),
            ("Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj", "Modules/Catalog/Catalog.Application/Catalog.Application.csproj"),
            ("Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj", "Modules/Catalog/Catalog.Domain/Catalog.Domain.csproj"),
            ("Modules/Catalog/Catalog.Presentation/Catalog.Presentation.csproj", "Modules/Catalog/Catalog.Application/Catalog.Application.csproj"),
            ("Modules/Catalog/Catalog.Presentation/Catalog.Presentation.csproj", "Modules/Catalog/Catalog.Contracts/Catalog.Contracts.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Catalog/Catalog.Presentation/Catalog.Presentation.csproj"),
            ("Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj", "Modules/Catalog/Catalog.Infrastructure/Catalog.Infrastructure.csproj"),
            ("tests/CinemaTicket.IntegrationTests/CinemaTicket.IntegrationTests.csproj", "Hosts/CinemaTicket.Api/CinemaTicket.Api.csproj")
        };

        Assert.All(edges, edge => Assert.Contains(edge, allowed));
    }

    [Theory]
    [InlineData("Modules/Catalog/Catalog.Domain/Catalog.Domain.csproj")]
    [InlineData("Modules/Scheduling/Scheduling.Domain/Scheduling.Domain.csproj")]
    [InlineData("Modules/Booking/Booking.Domain/Booking.Domain.csproj")]
    [InlineData("Modules/Payments/Payments.Domain/Payments.Domain.csproj")]
    [InlineData("Modules/Ticketing/Ticketing.Domain/Ticketing.Domain.csproj")]
    [InlineData("Modules/Fulfillment/Fulfillment.Domain/Fulfillment.Domain.csproj")]
    [InlineData("BuildingBlocks/CinemaTicket.SharedKernel/CinemaTicket.SharedKernel.csproj")]
    public void Domain_and_shared_kernel_have_no_framework_or_package_references(string project)
    {
        var file = Path.Combine(FindRoot(), "src", project);
        var xml = XDocument.Load(file);
        if (project.StartsWith("BuildingBlocks/", StringComparison.Ordinal)) Assert.Empty(xml.Descendants("ProjectReference"));
        Assert.Empty(xml.Descendants("PackageReference"));
        Assert.Empty(xml.Descendants("FrameworkReference"));
    }

    [Theory]
    [InlineData("Modules/Scheduling/Scheduling.Contracts/Scheduling.Contracts.csproj")]
    [InlineData("Modules/Booking/Booking.Contracts/Booking.Contracts.csproj")]
    [InlineData("Modules/Payments/Payments.Contracts/Payments.Contracts.csproj")]
    [InlineData("Modules/Ticketing/Ticketing.Contracts/Ticketing.Contracts.csproj")]
    public void Module_contract_projects_only_use_the_base_library(string project)
    {
        var xml = XDocument.Load(Path.Combine(FindRoot(), "src", project));
        Assert.Empty(xml.Descendants("ProjectReference"));
        Assert.Empty(xml.Descendants("PackageReference"));
        Assert.Empty(xml.Descendants("FrameworkReference"));
    }

    [Fact]
    public void Presentation_uses_the_aspnet_core_shared_framework()
    {
        var xml = XDocument.Load(Path.Combine(FindRoot(), "src/Modules/Catalog/Catalog.Presentation/Catalog.Presentation.csproj"));
        Assert.Contains(xml.Descendants("FrameworkReference"), reference => (string?)reference.Attribute("Include") == "Microsoft.AspNetCore.App");
    }

    [Fact]
    public void Application_result_abstractions_are_http_and_persistence_independent()
    {
        var root = FindRoot();
        var project = XDocument.Load(Path.Combine(root, "src/BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"));
        Assert.Empty(project.Descendants("FrameworkReference"));
        var files = Directory.GetFiles(Path.Combine(root, "src/BuildingBlocks/CinemaTicket.Application/Results"), "*.cs");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var source = File.ReadAllText(file);
            Assert.DoesNotContain("Microsoft.AspNetCore", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.EntityFrameworkCore", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.Extensions.Logging", source, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Application_building_block_has_no_http_or_ef_dependencies()
    {
        var root = FindRoot();
        var project = XDocument.Load(Path.Combine(root, "src/BuildingBlocks/CinemaTicket.Application/CinemaTicket.Application.csproj"));
        Assert.DoesNotContain(project.Descendants("PackageReference"), reference => ((string?)reference.Attribute("Include"))?.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) == true);
        var files = Directory.GetFiles(Path.Combine(root, "src/BuildingBlocks/CinemaTicket.Application"), "*.cs", SearchOption.AllDirectories);
        foreach (var file in files)
        {
            var source = File.ReadAllText(file);
            Assert.DoesNotContain("Microsoft.AspNetCore", source, StringComparison.Ordinal);
            Assert.DoesNotContain("Microsoft.EntityFrameworkCore", source, StringComparison.Ordinal);
        }
    }

    private static IEnumerable<string> ProjectReferences(string project) =>
        XDocument.Load(project).Descendants("ProjectReference").Select(reference => (string)reference.Attribute("Include")!);

    private static string RelativeProjectPath(string root, string project) => Path.GetRelativePath(Path.Combine(root, "src"), project).Replace('\\', '/');

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CinemaTicket.slnx"))) directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root not found.");
    }
}
