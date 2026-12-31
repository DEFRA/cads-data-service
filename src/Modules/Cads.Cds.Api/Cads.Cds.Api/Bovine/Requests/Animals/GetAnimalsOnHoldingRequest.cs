using Microsoft.AspNetCore.Mvc;

namespace Cads.Cds.Api.Bovine.Requests.Animals;

public class GetAnimalsOnHoldingRequest
{
    [FromQuery(Name = "CPH")]
    public required string Cph { get; init; }
}