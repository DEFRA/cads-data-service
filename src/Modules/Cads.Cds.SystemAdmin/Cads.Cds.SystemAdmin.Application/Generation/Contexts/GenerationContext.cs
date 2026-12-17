namespace Cads.Cds.SystemAdmin.Application.Generation.Contexts;

public sealed record GenerationRowContext(
    decimal BusinessKey,
    IReadOnlyDictionary<string, decimal> ForeignKeys,
    string AudType = "I");

public class GenerationContext
{
    public static GenerationContext Empty { get; } = new GenerationContext();
    public IReadOnlyList<GenerationRowContext> Rows { get; init; } = [];
    public GenerationContext() { }

    public GenerationContext(IReadOnlyList<GenerationRowContext> rows)
    {
        Rows = rows;
    }
}