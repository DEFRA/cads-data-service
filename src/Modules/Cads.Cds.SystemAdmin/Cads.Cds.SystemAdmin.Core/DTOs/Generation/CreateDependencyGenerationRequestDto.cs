namespace Cads.Cds.SystemAdmin.Core.DTOs.Generation;

public class CreateDependencyGenerationRequestDto : CreateGenerationRequestDto
{
    public Dictionary<string, CreateGenerationRequestDto>? DependencyOverrides { get; set; }
}