namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public interface ICreateGenerationRequest
{
    string Scenario { get; set; }
    int? RowCount { get; set; }
    int BatchId { get; set; }

    IEnumerable<decimal>? UpdateBusinessKeys { get; set; }
    IEnumerable<decimal>? DeleteBusinessKeys { get; set; }

    // Resolved by the scenario; not part of the endpoint contract.
    IEnumerable<decimal>? BusinessKeys { get; set; }
    IEnumerable<decimal>? InsertBusinessKeys { get; set; }
}

public class CreateGenerationRequestDto : ICreateGenerationRequest
{
    public required string Scenario { get; set; }
    public int? RowCount { get; set; }
    public int BatchId { get; set; }

    public IEnumerable<decimal>? UpdateBusinessKeys { get; set; }
    public IEnumerable<decimal>? DeleteBusinessKeys { get; set; }

    // Resolved by the scenario; not part of the endpoint contract.
    public IEnumerable<decimal>? BusinessKeys { get; set; }
    public IEnumerable<decimal>? InsertBusinessKeys { get; set; }
}

public static class GenerationRequestExtensions
{
    public static string ResolveAudType(this ICreateGenerationRequest request, decimal key) =>
        request.UpdateBusinessKeys?.Contains(key) == true ? "U"
      : request.DeleteBusinessKeys?.Contains(key) == true ? "D"
      : "I";
}