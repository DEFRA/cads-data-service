namespace Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;

public class CreateGenerationRequest
{
    public required string Scenario { get; set; }

    /// <summary>Rows to generate with newly allocated keys (bulk: every row; delta: the "I" rows).</summary>
    public int? RowCount { get; set; }

    public int BatchId { get; set; }

    /// <summary>Delta only: keys to emit as "U" rows.</summary>
    public IEnumerable<decimal>? UpdateBusinessKeys { get; set; }

    /// <summary>Delta only: keys to emit as "D" rows.</summary>
    public IEnumerable<decimal>? DeleteBusinessKeys { get; set; }
};