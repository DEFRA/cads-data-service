using System.Text.Json.Serialization;

namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public class CreateGenerationResponseDto
{
    [JsonPropertyName("fileName")]
    public required string FileName { get; set; }

    [JsonPropertyName("groupKey")]
    public required string GroupKey { get; set; }

    [JsonPropertyName("content")]
    public required string Content { get; set; }

    [JsonPropertyName("businessKeys")]
    public required IEnumerable<decimal> BusinessKeys { get; set; }

    [JsonPropertyName("insertedBusinessKeys")]
    public IEnumerable<decimal>? InsertedBusinessKeys { get; set; }
}