namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public class CreateGenerationRequestDto
{
    public required string Scenario { get; set; }
    public int? RowCount { get; set; }
    public int BatchId { get; set; }

    public IEnumerable<decimal>? UpdateBusinessKeys { get; set; }
    public IEnumerable<decimal>? DeleteBusinessKeys { get; set; }
}