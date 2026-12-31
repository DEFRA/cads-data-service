using Cads.Cds.BuildingBlocks.Infrastructure.Messaging.Consumers;
using Cads.Cds.BuildingBlocks.Infrastructure.Messaging.Dispatchers;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.BuildingBlocks.Testing.Support.Utilities.Authorization;
using Cads.Cds.MiBff.Application.Messaging.Clients;
using Cads.Cds.MiBff.Infrastructure.Messaging.Consumers;
using Cads.Cds.MiBff.Infrastructure.Messaging.Dispatchers;
using Cads.Cds.MiBff.Infrastructure.Reports.Jobs.Services;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Health;
using Cads.Cds.MiBff.Infrastructure.Storage.Setup;
using Cads.Cds.MiBff.Reports.Conventions;
using Cads.Cds.MiBff.Setup;
using Cads.Cds.MiBff.Testing.Support.Constants.Reports;
using Cads.Cds.MiBff.Tests.Component.TestFixtures;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using System.Net;

namespace Cads.Cds.MiBff.Tests.Component.Endpoints.Reports;

public class ReportingFeatureTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ModuleRegistersReportingInfrastructureOnlyWhenEnabled(bool enabled)
    {
        var settings = new Dictionary<string, string?>
        {
            ["Modules:MiBff:EnableReporting"] = enabled.ToString(),
            ["Modules:MiBff:Queues:CadsMiReports:Name"] = "MiBffFifoQueueClient",
            ["Modules:MiBff:Queues:CadsMiReports:HealthcheckEnabled"] = "true",
            ["Modules:MiBff:Storage:CadsMiReports:HealthcheckEnabled"] = "true"
        };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();

        new MiBffModule().AddServices(services, configuration);

        services.Any(s => s.ServiceType == typeof(IConfigureS3Clients) && s.ImplementationType == typeof(MiBffS3Configurator))
            .Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IEnableS3HealthCheck) && s.ImplementationType == typeof(CadsMiReportsExternalHealthCheckMarker))
            .Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IQueuePoller<MiBffFifoQueueClient>)).Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IOutboxDispatcher<MiBffFifoQueueClient>)).Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(MiBffReportFifoQueueListener))
            .Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(ReportJobOutboxDispatcherListener))
            .Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(ReportJobBackgroundService))
            .Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(ReportCleanupBackgroundService))
            .Should().Be(enabled);
        services.Any(s => s.ServiceType == typeof(ReportCleanupService)).Should().Be(enabled);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IOptions<MvcOptions>>().Value.Conventions
            .Any(c => c is DisableReportJobsConvention).Should().Be(!enabled);
        provider.GetRequiredService<IOptions<HealthCheckServiceOptions>>().Value.Registrations
            .Any(registration => registration.Name == "MiBffFifoQueueClient").Should().Be(enabled);
    }

    [Fact]
    public void ReportingDefaultsToEnabled()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Modules:MiBff:Storage:CadsMiReports:HealthcheckEnabled"] = "true"
        }).Build();
        var services = new ServiceCollection();

        new MiBffModule().AddServices(services, configuration);

        services.Any(s => s.ServiceType == typeof(IConfigureS3Clients) && s.ImplementationType == typeof(MiBffS3Configurator))
            .Should().BeTrue();
        services.Any(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType == typeof(ReportJobOutboxDispatcherListener))
            .Should().BeTrue();
    }

    [Fact]
    public void DisabledReportingDoesNotRequireStorageOrQueueConfiguration()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Modules:MiBff:EnableReporting"] = "false"
        }).Build();

        var services = new ServiceCollection();
        var addServices = () => new MiBffModule().AddServices(services, configuration);

        addServices.Should().NotThrow();

        using var provider = services.BuildServiceProvider();
        var resolveStorage = () => provider.GetRequiredService<MiBffStorageConfiguration>();
        resolveStorage.Should().Throw<InvalidOperationException>().WithMessage("MiBff reporting storage is disabled.");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisabledReportJobRoutesReturnNotFoundBeforeAuthorization(bool authenticated)
    {
        await using var factory = new MiBffWebApplicationFactory(
            new Dictionary<string, string?> { ["Modules:MiBff:EnableReporting"] = "false" },
            useFakeAuth: true);
        factory.OverrideService(services =>
            services.Configure<MvcOptions>(options => options.Conventions.Add(new DisableReportJobsConvention())));
        using var client = factory.CreateClient();
        if (authenticated)
            client.AddJwt();

        var root = $"{TestReportEndpointConstants.MiBffReportsRoot}/{TestReportKeyConstants.GbCattleDeathsReportKey}";
        var jobId = Guid.NewGuid();

        using var requestResponse = await client.PostAsync($"{root}/jobs", new StringContent("invalid"), TestContext.Current.CancellationToken);
        using var statusResponse = await client.GetAsync($"{root}/jobs/{jobId}", TestContext.Current.CancellationToken);
        using var fileResponse = await client.GetAsync($"{root}/job/{jobId}?fileType=invalid", TestContext.Current.CancellationToken);

        requestResponse.StatusCode.Should().Be(HttpStatusCode.NotFound,
            await requestResponse.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        statusResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
        fileResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DisabledReportJobsLeaveOtherReportEndpointsAvailable()
    {
        await using var factory = new MiBffWebApplicationFactory(
            new Dictionary<string, string?> { ["Modules:MiBff:EnableReporting"] = "false" },
            useFakeAuth: true);
        factory.OverrideService(services =>
            services.Configure<MvcOptions>(options => options.Conventions.Add(new DisableReportJobsConvention())));
        using var client = factory.CreateClient();
        client.AddJwt();

        var root = $"{TestReportEndpointConstants.MiBffReportsRoot}/{TestReportKeyConstants.GbCattleDeathsReportKey}";
        using var listResponse = await client.GetAsync(TestReportEndpointConstants.MiBffReportsRoot, TestContext.Current.CancellationToken);
        using var permissionsResponse = await client.GetAsync($"{root}/permissions", TestContext.Current.CancellationToken);

        listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        permissionsResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}