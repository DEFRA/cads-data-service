using System.Text.Json.Serialization;

namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public class CreateDependencyGenerationResponseDto
{
    [JsonPropertyName("results")]
    public required IEnumerable<CreateGenerationResponseDto> Results { get; set; }
}