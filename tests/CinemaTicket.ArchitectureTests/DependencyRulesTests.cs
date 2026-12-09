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

        Assert.Subset(allowed, edges);
    }

    [Theory]
    [InlineData("Modules/Catalog/Catalog.Domain/Catalog.Domain.csproj")]
    [InlineData("BuildingBlocks/CinemaTicket.SharedKernel/CinemaTicket.SharedKernel.csproj")]
    public void Domain_and_shared_kernel_have_no_framework_or_package_references(string project)
    {
        var file = Path.Combine(FindRoot(), "src", project);
        var xml = XDocument.Load(file);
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
