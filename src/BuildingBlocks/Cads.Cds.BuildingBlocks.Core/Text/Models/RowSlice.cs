namespace Cads.Cds.BuildingBlocks.Core.Text.Models;

public record RowSlice(IReadOnlyList<string> Rows, bool ReachedEnd);
