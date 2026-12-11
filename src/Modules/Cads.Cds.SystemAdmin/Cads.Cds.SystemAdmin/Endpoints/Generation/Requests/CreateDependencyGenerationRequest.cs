namespace Cads.Cds.SystemAdmin.Endpoints.Generation.Requests;

public class CreateDependencyGenerationRequest : CreateGenerationRequest
{
    public Dictionary<string, CreateGenerationRequest>? DependencyOverrides { get; set; }
};