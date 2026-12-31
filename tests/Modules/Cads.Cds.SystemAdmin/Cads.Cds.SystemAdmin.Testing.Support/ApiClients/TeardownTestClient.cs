using Cads.Cds.SystemAdmin.Endpoints.Teardown.Requests;
using Cads.Cds.SystemAdmin.Testing.Support.Constants;
using System.Net.Http.Json;

namespace Cads.Cds.SystemAdmin.Testing.Support.ApiClients;

public static class TeardownTestClient
{
    public static async Task<HttpResponseMessage> TeardownAsync(
        HttpClient client,
        string groupKey,
        CancellationToken cancellationToken)
    {
        return await client.PostAsJsonAsync(
            TestEndpointConstants.SystemAdminTeardownEndpoint,
            new TeardownRequest(groupKey),
            cancellationToken);
    }
}