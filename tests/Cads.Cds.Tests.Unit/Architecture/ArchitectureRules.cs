using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Cads.Cds.Tests.Unit.Architecture;

/// <summary>
/// Structural rules for the modular monolith, read from project files and source text.
/// Each rule returns one stable key per violation. See architecture-review/SKILL.md.
/// <para>
/// A key identifies a breach so it can be listed in <see cref="KnownExceptions"/>. The format is
/// "Project:Type" or "Project/path/File.cs" depending on the rule, and is stated on each constant.
/// Test-support projects (names ending ".Testing.Support") are not scanned.
/// </para>
/// </summary>
public static partial class ArchitectureRules
{
    /// <summary>
    /// Checks: a project may only reference the projects its layer allows.
    /// Core references only BuildingBlocks.Core. Application references its own Core, BuildingBlocks.Core,
    /// BuildingBlocks.Application and ApiSurface. Infrastructure references its own Core and Application and any shared project.
    /// The module web project may reference its own layers and any shared project. ApiSurface references nothing.
    /// Key: "Project -> Reference".
    /// Fix: remove the reference. Put the shared type in a shared project, or depend on an interface in Core
    /// that the outer layer implements.
    /// </summary>
    public const string ProjectReferences = "project-references";
    /// <summary>
    /// Checks: no using directive in an inner layer for an outer layer's namespace. Core must not use Application,
    /// Infrastructure or ApiSurface namespaces. Application must not use Infrastructure namespaces.
    /// Catches types that reach an outer layer through a transitive reference, which ProjectReferences cannot see.
    /// Overlaps with ConventionTests.InnerLayerDependencies, which checks compiled types.
    /// Key: "Project/path/File.cs".
    /// Fix: move the code to the layer that owns it, or depend on an interface declared in the inner layer.
    /// </summary>
    public const string InnerLayerUsings = "inner-layer-usings";
    /// <summary>
    /// Checks: files in a module's Controllers or Endpoints folders do not mention data access types
    /// (a DbContext, IRepository, IAmazon clients or Npgsql types). Endpoints map HTTP to a command or query and nothing else.
    /// Key: "Project/path/File.cs".
    /// Fix: move the data access into a command or query handler in the Application layer and send it with MediatR.
    /// </summary>
    public const string ThinEndpoints = "thin-endpoints";
    /// <summary>
    /// Checks: type names in a module are specific. A name is vague when it is one or two words ending in
    /// Service, Manager, Helper, Factory, Processor, Client, Util or Utils (a leading "I" is ignored).
    /// "S3ToPostgresCopyService" passes; "StorageService", "IStorageService" and "Helper" fail.
    /// Key: "Project:TypeName".
    /// Fix: rename the type to say what it does, for example by naming the source, the target and the action.
    /// </summary>
    public const string ModuleTypeNames = "module-type-names";
    /// <summary>
    /// Checks: a module does not declare a type with the same name as a type in a shared BuildingBlocks project.
    /// Extension classes are ignored, because every module has its own ServiceCollectionExtensions.
    /// Key: "Project:TypeName".
    /// Fix: use the shared type. If the module really needs its own, rename it so it is clearly module-specific.
    /// If both are the same, move one copy into the shared project.
    /// </summary>
    public const string SharedNameClashes = "shared-name-clashes";
    /// <summary>
    /// Checks: models do not live with services. A type ending in Dto, Model, Request, Response, Result, Options
    /// or Settings must not sit in a Services folder or in the same file as a type ending in Service.
    /// Key: "Project/path/File.cs".
    /// Fix: move the model to its own file in a models or DTO folder.
    /// </summary>
    public const string ModelsInServices = "models-in-services";
    /// <summary>
    /// Checks: a module does not write its own EF configuration (IEntityTypeConfiguration) for an entity that lives in
    /// BuildingBlocks.Core.Domain. Shared entities are mapped once, in shared Infrastructure.
    /// Key: "Project:EntityName".
    /// Fix: delete the module's configuration and use the shared one. See docs/solution-structure/shared-and-module-db.md.
    /// </summary>
    public const string SharedEntityConfiguration = "shared-entity-configuration";
    /// <summary>
    /// Checks: a DbContext declared in a module sits in that module's Infrastructure project, not in Core, Application or the web project.
    /// Key: "Project:TypeName".
    /// Fix: move the DbContext into the module's Infrastructure project.
    /// </summary>
    public const string DbContextLocation = "dbcontext-location";
    /// <summary>
    /// Checks: no folder is named "Persistance". The correct spelling is "Persistence".
    /// Key: "Project:Persistance".
    /// Fix: rename the folder and update the namespaces that use it.
    /// </summary>
    public const string FolderSpelling = "folder-spelling";

    private const string Prefix = "Cads.Cds.";

    // Walks up from the test output folder until it finds the solution file.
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

    // Reads every project under src once, runs all rules and returns the sorted violation keys for each rule.
    // Add new rules to the dictionary below.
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

    // Rule: project-references. Compares each .csproj ProjectReference with the allowed list in IsAllowed.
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

    // The allowed reference table, by layer (the last part of the project name: Core, Application, Infrastructure or the web project).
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

    // Rule: inner-layer-usings. Catches types that reach an outer layer through a transitive reference.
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

    // Rule: thin-endpoints. Only module files in Controllers or Endpoints folders are checked.
    private static IEnumerable<string> CheckThinEndpoints(List<SourceFile> files) =>
        files.Where(file => file.Project.Module is not null
                && (file.IsIn("Controllers") || file.IsIn("Endpoints"))
                && DataAccessType().IsMatch(file.Text))
            .Select(file => file.Key);

    // Rule: module-type-names. Applies to module projects only; shared projects are not checked.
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

    // Rule: shared-name-clashes. Compares module type names with every type declared in a BuildingBlocks project.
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

    // Rule: models-in-services. A file is flagged if it holds a model type and is in a Services folder or also declares a Service.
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

    // Rule: shared-entity-configuration. Shared entities are the types declared under BuildingBlocks.Core/Domain.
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

    // Rule: dbcontext-location. Any module type ending in DbContext outside an Infrastructure project is flagged.
    private static IEnumerable<string> CheckDbContextLocation(List<SourceFile> files) =>
        from file in files
        where file.Project.Module is not null && file.Project.Layer != "Infrastructure"
        from name in DeclaredTypes(file)
        where name.EndsWith("DbContext", StringComparison.Ordinal)
        select $"{file.Project.Name}:{name}";

    // Rule: folder-spelling. Flags files under a folder called Persistance (one key per project).
    private static IEnumerable<string> CheckFolderSpelling(List<SourceFile> files) =>
        files.Where(file => file.IsIn("Persistance"))
            .Select(file => $"{file.Project.Name}:Persistance");

    // Finds class, interface, record and struct declarations by text, so no compiled code is needed.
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