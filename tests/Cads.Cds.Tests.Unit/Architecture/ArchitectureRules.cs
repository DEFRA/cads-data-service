using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Cads.Cds.Tests.Unit.Architecture;

/// <summary>
/// Structural rules for the modular monolith, read from project files and source text.
/// Each rule returns one stable key per violation. See architecture-review/SKILL.md.
/// </summary>
public static partial class ArchitectureRules
{
    public const string ProjectReferences = "project-references";
    public const string InnerLayerUsings = "inner-layer-usings";
    public const string ThinEndpoints = "thin-endpoints";
    public const string ModuleTypeNames = "module-type-names";
    public const string SharedNameClashes = "shared-name-clashes";
    public const string ModelsInServices = "models-in-services";
    public const string SharedEntityConfiguration = "shared-entity-configuration";
    public const string DbContextLocation = "dbcontext-location";
    public const string FolderSpelling = "folder-spelling";

    private const string Prefix = "Cads.Cds.";

    public static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Cads.Cds.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Could not find Cads.Cds.sln above the test output folder.");
    }

    public static IReadOnlyDictionary<string, IReadOnlyList<string>> FindViolations(string repositoryRoot)
    {
        var sourceRoot = Path.Combine(repositoryRoot, "src");
        var projects = Directory.EnumerateFiles(sourceRoot, "*.csproj", SearchOption.AllDirectories)
            .Select(path => new Project(Path.GetFileNameWithoutExtension(path), path))
            .Where(project => !project.Name.EndsWith(".Testing.Support", StringComparison.Ordinal))
            .ToList();
        var files = projects.SelectMany(ReadSources).ToList();

        return new Dictionary<string, IReadOnlyList<string>>
        {
            [ProjectReferences] = Sorted(CheckProjectReferences(projects)),
            [InnerLayerUsings] = Sorted(CheckInnerLayerUsings(files)),
            [ThinEndpoints] = Sorted(CheckThinEndpoints(files)),
            [ModuleTypeNames] = Sorted(CheckModuleTypeNames(files)),
            [SharedNameClashes] = Sorted(CheckSharedNameClashes(files)),
            [ModelsInServices] = Sorted(CheckModelsInServices(files)),
            [SharedEntityConfiguration] = Sorted(CheckSharedEntityConfiguration(files)),
            [DbContextLocation] = Sorted(CheckDbContextLocation(files)),
            [FolderSpelling] = Sorted(CheckFolderSpelling(files))
        };
    }

    private static List<string> Sorted(IEnumerable<string> keys) =>
        [.. keys.Distinct().Order(StringComparer.Ordinal)];

    private static IEnumerable<SourceFile> ReadSources(Project project)
    {
        var folder = Path.GetDirectoryName(project.Path)!;

        foreach (var path in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(folder, path).Replace('\\', '/');

            if (relative.StartsWith("bin/", StringComparison.Ordinal) || relative.StartsWith("obj/", StringComparison.Ordinal))
            {
                continue;
            }

            yield return new SourceFile(project, relative, File.ReadAllText(path));
        }
    }

    private static IEnumerable<string> CheckProjectReferences(List<Project> projects)
    {
        foreach (var project in projects.Where(p => p.Name != "Cads.Cds"))
        {
            var references = XDocument.Load(project.Path)
                .Descendants("ProjectReference")
                .Select(reference => reference.Attribute("Include")!.Value.Replace('\\', '/'))
                .Select(path => Path.GetFileNameWithoutExtension(path));

            foreach (var reference in references.Where(reference => !IsAllowed(project, reference)))
            {
                yield return $"{project.Name} -> {reference}";
            }
        }
    }

    private static bool IsAllowed(Project project, string reference)
    {
        const string sharedCore = Prefix + "BuildingBlocks.Core";
        const string sharedApplication = Prefix + "BuildingBlocks.Application";
        const string apiSurface = Prefix + "ApiSurface";

        if (project.Name == apiSurface)
        {
            return false;
        }

        var isShared = project.Module is null;
        var ownCore = !isShared && reference == $"{Prefix}{project.Module}.Core";
        var ownApplication = !isShared && reference == $"{Prefix}{project.Module}.Application";
        var ownInfrastructure = !isShared && reference == $"{Prefix}{project.Module}.Infrastructure";
        var anyShared = reference.StartsWith(Prefix + "BuildingBlocks.", StringComparison.Ordinal);

        return project.Layer switch
        {
            "Core" => !isShared && reference == sharedCore,
            "Application" => ownCore || reference is sharedCore or apiSurface || (!isShared && reference == sharedApplication),
            "Infrastructure" => ownCore || ownApplication || anyShared || reference == apiSurface,
            _ => ownCore || ownApplication || ownInfrastructure || anyShared || reference == apiSurface
        };
    }

    // Catches types that reach an inner layer through a transitive reference.
    private static IEnumerable<string> CheckInnerLayerUsings(List<SourceFile> files)
    {
        foreach (var file in files)
        {
            var forbidden = file.Project.Layer switch
            {
                "Core" => CoreForbiddenUsing(),
                "Application" => ApplicationForbiddenUsing(),
                _ => null
            };

            if (forbidden is not null && forbidden.IsMatch(file.Text))
            {
                yield return file.Key;
            }
        }
    }

    private static IEnumerable<string> CheckThinEndpoints(List<SourceFile> files) =>
        files.Where(file => file.Project.Module is not null
                && (file.IsIn("Controllers") || file.IsIn("Endpoints"))
                && DataAccessType().IsMatch(file.Text))
            .Select(file => file.Key);

    private static IEnumerable<string> CheckModuleTypeNames(List<SourceFile> files) =>
        from file in files
        where file.Project.Module is not null
        from name in DeclaredTypes(file)
        where IsVagueName(name)
        select $"{file.Project.Name}:{name}";

    // "S3ToPostgresCopyService" passes; "StorageService", "IStorageService" and "Helper" do not.
    private static bool IsVagueName(string name)
    {
        var bare = InterfacePrefix().Replace(name, string.Empty);
        var words = PascalCaseWord().Matches(bare).Select(match => match.Value).ToList();

        return words.Count is 1 or 2 && GenericSuffix().IsMatch(words[^1]);
    }

    private static IEnumerable<string> CheckSharedNameClashes(List<SourceFile> files)
    {
        var shared = files.Where(file => file.Project.IsBuildingBlock)
            .SelectMany(DeclaredTypes)
            .ToHashSet(StringComparer.Ordinal);

        return from file in files
               where file.Project.Module is not null
               from name in DeclaredTypes(file)
               where shared.Contains(name) && !name.EndsWith("Extensions", StringComparison.Ordinal)
               select $"{file.Project.Name}:{name}";
    }

    private static IEnumerable<string> CheckModelsInServices(List<SourceFile> files)
    {
        foreach (var file in files)
        {
            var names = DeclaredTypes(file).ToList();
            var models = names.Where(name => ModelSuffix().IsMatch(name)).ToList();
            var mixedWithService = names.Exists(name => name.EndsWith("Service", StringComparison.Ordinal));

            if (models.Count > 0 && (file.IsIn("Services") || mixedWithService))
            {
                yield return file.Key;
            }
        }
    }

    private static IEnumerable<string> CheckSharedEntityConfiguration(List<SourceFile> files)
    {
        var sharedEntities = files.Where(file => file.Project.Name == Prefix + "BuildingBlocks.Core" && file.IsIn("Domain"))
            .SelectMany(DeclaredTypes)
            .ToHashSet(StringComparer.Ordinal);

        return from file in files
               where file.Project.Module is not null
               from Match match in EntityConfiguration().Matches(file.Text)
               let entity = match.Groups["entity"].Value
               where sharedEntities.Contains(entity)
               select $"{file.Project.Name}:{entity}";
    }

    private static IEnumerable<string> CheckDbContextLocation(List<SourceFile> files) =>
        from file in files
        where file.Project.Module is not null && file.Project.Layer != "Infrastructure"
        from name in DeclaredTypes(file)
        where name.EndsWith("DbContext", StringComparison.Ordinal)
        select $"{file.Project.Name}:{name}";

    private static IEnumerable<string> CheckFolderSpelling(List<SourceFile> files) =>
        files.Where(file => file.IsIn("Persistance"))
            .Select(file => $"{file.Project.Name}:Persistance");

    private static IEnumerable<string> DeclaredTypes(SourceFile file) =>
        TypeDeclaration().Matches(file.Text).Select(match => match.Groups["name"].Value);

    [GeneratedRegex(@"^[ \t]*(?:(?:public|internal|sealed|abstract|static|partial|readonly)[ \t]+)+(?:record[ \t]+(?:class|struct)|class|interface|record|struct)[ \t]+(?<name>\w+)", RegexOptions.Multiline)]
    private static partial Regex TypeDeclaration();

    [GeneratedRegex(@"^\s*(?:global\s+)?using\s+(?:static\s+)?(?:\w+\s*=\s*)?Cads\.Cds\.(?:ApiSurface|[\w.]*?(?:Application|Infrastructure))\b", RegexOptions.Multiline)]
    private static partial Regex CoreForbiddenUsing();

    [GeneratedRegex(@"^\s*(?:global\s+)?using\s+(?:static\s+)?(?:\w+\s*=\s*)?Cads\.Cds\.[\w.]*?Infrastructure\b", RegexOptions.Multiline)]
    private static partial Regex ApplicationForbiddenUsing();

    [GeneratedRegex(@"\b(?:\w*DbContext|IRepository|IAmazon\w+|Npgsql\w+)\b")]
    private static partial Regex DataAccessType();

    [GeneratedRegex(@"^I(?=[A-Z][a-z0-9])")]
    private static partial Regex InterfacePrefix();

    [GeneratedRegex(@"[A-Z]+[0-9]*(?![a-z])|[A-Z][a-z0-9]*")]
    private static partial Regex PascalCaseWord();

    [GeneratedRegex(@"^(?:Service|Manager|Helper|Factory|Processor|Client|Util|Utils)$")]
    private static partial Regex GenericSuffix();

    [GeneratedRegex(@"(?:Dto|Model|Request|Response|Result|Options|Settings)$")]
    private static partial Regex ModelSuffix();

    [GeneratedRegex(@"IEntityTypeConfiguration<(?:[\w.]+\.)?(?<entity>\w+)>")]
    private static partial Regex EntityConfiguration();

    private sealed record Project(string Name, string Path)
    {
        public bool IsBuildingBlock => Name.StartsWith(Prefix + "BuildingBlocks.", StringComparison.Ordinal);

        public string? Module =>
            IsBuildingBlock || Name is "Cads.Cds" or Prefix + "ApiSurface" ? null : Name[Prefix.Length..].Split('.')[0];

        public string Layer => Name.Split('.')[^1];
    }

    private sealed record SourceFile(Project Project, string RelativePath, string Text)
    {
        public string Key => $"{Project.Name}/{RelativePath}";

        public bool IsIn(string folder) => $"/{RelativePath}".Contains($"/{folder}/", StringComparison.Ordinal);
    }
}