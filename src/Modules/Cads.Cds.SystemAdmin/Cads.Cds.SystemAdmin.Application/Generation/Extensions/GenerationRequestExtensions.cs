using Cads.Cds.SystemAdmin.Core.DTOs.Generation;

namespace Cads.Cds.SystemAdmin.Application.Generation.Extensions;

public static class GenerationRequestExtensions
{
    public static string ResolveAudType(this CreateGenerationRequestDto request, decimal key) =>
        request.UpdateBusinessKeys?.Contains(key) == true ? "U"
      : request.DeleteBusinessKeys?.Contains(key) == true ? "D"
      : "I";
}
