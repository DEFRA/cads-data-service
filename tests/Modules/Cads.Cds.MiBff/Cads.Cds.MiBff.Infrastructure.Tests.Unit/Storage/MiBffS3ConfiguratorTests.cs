using Amazon;
using Amazon.S3;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Factories;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Cads.Cds.MiBff.Infrastructure.Storage.Setup;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Infrastructure.Tests.Unit.Storage;

public class MiBffS3ConfiguratorTests : IDisposable
{
    private const string InternalUrl = "http://cads-localstack:4566";
    private const string PublicUrl = "http://localhost:4566";
    private const string KeyVar = "MIBFF_TEST_REPORT_ACCESS_KEY";
    private const string SecretVar = "MIBFF_TEST_REPORT_ACCESS_SECRET";
    private const string ReportsBucket = "cads-reports-bucket";

    private readonly S3ClientFactory _factory = new();
    private readonly Dictionary<string, string?> _originalEnv = [];

    public MiBffS3ConfiguratorTests()
    {
        SetEnv(KeyVar, "test");
        SetEnv(SecretVar, "test");
    }

    public void Dispose()
    {
        foreach (var (name, value) in _originalEnv)
        {
            Environment.SetEnvironmentVariable(name, value);
        }

        GC.SuppressFinalize(this);
    }

    private void SetEnv(string name, string value)
    {
        _originalEnv.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    private static MiBffStorageConfiguration CreateConfig(string? publicServiceUrl, bool useIam = false) => new()
    {
        CadsInternal = new() { BucketName = "cads-internal-bucket" },
        CadsMiReports = new CadsMiReportsConfigurationDetails
        {
            BucketName = ReportsBucket,
            HealthcheckEnabled = true,
            UseIamAuthentication = useIam,
            AccessKeySecretName = KeyVar,
            SecretKeySecretName = SecretVar,
            PublicServiceUrl = publicServiceUrl
        }
    };

    private void Configure(MiBffStorageConfiguration config, AmazonS3Config? amazonConfig = null)
    {
        var provider = new ServiceCollection()
            .AddSingleton<IS3ClientFactory>(_factory)
            .AddSingleton(amazonConfig ?? new AmazonS3Config { ServiceURL = InternalUrl, ForcePathStyle = true })
            .BuildServiceProvider();

        new MiBffS3Configurator(config).Configure(provider);
    }

    [Fact]
    public void Configure_RegistersInternalAndReportClients()
    {
        Configure(CreateConfig(publicServiceUrl: null));

        _factory.HasStorageClient(nameof(MiBffInternalStorageClient)).Should().BeTrue();
        _factory.HasStorageClient(nameof(CadsMiReportStorageClient)).Should().BeTrue();
        _factory.GetClientInfo<CadsMiReportStorageClient>().BucketName.Should().Be(ReportsBucket);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Configure_WhenPublicServiceUrlNotSet_DoesNotRegisterPresignClient(string? publicUrl)
    {
        Configure(CreateConfig(publicUrl));

        _factory.HasStorageClient(nameof(CadsMiReportPresignStorageClient)).Should().BeFalse();
    }

    [Fact]
    public void Configure_WhenPublicServiceUrlSet_RegistersPresignClientAgainstPublicUrl()
    {
        Configure(CreateConfig(PublicUrl));

        _factory.HasStorageClient(nameof(CadsMiReportPresignStorageClient)).Should().BeTrue();

        var presign = _factory.GetClientInfo<CadsMiReportPresignStorageClient>();
        presign.Client.Config.ServiceURL.Should().StartWith(PublicUrl);
        ((AmazonS3Config)presign.Client.Config).ForcePathStyle.Should().BeTrue();
        presign.BucketName.Should().Be(ReportsBucket);
        presign.HealthCheckEnabled.Should().BeFalse();
    }

    [Fact]
    public void Configure_WhenPublicServiceUrlSet_LeavesReportClientOnInternalUrl()
    {
        Configure(CreateConfig(PublicUrl));

        var reports = _factory.GetClientInfo<CadsMiReportStorageClient>();
        reports.Client.Config.ServiceURL.Should().StartWith(InternalUrl);
        reports.HealthCheckEnabled.Should().BeTrue();
    }

    [Fact]
    public void Configure_WhenPublicServiceUrlSet_UsesRegionEndpointAsSigningRegion()
    {
        var amazonConfig = new AmazonS3Config { RegionEndpoint = RegionEndpoint.EUWest2 };

        Configure(CreateConfig(PublicUrl), amazonConfig);

        _factory.GetClient<CadsMiReportPresignStorageClient>()
            .Config.AuthenticationRegion.Should().Be("eu-west-2");
    }

    [Fact]
    public void Configure_WhenPublicServiceUrlSet_PrefersAuthenticationRegionOverRegionEndpoint()
    {
        var amazonConfig = new AmazonS3Config
        {
            RegionEndpoint = RegionEndpoint.EUWest2,
            AuthenticationRegion = "eu-west-1"
        };

        Configure(CreateConfig(PublicUrl), amazonConfig);

        _factory.GetClient<CadsMiReportPresignStorageClient>()
            .Config.AuthenticationRegion.Should().Be("eu-west-1");
    }

    [Fact]
    public void Configure_WhenPublicServiceUrlSetWithoutRegion_LeavesSigningRegionUnset()
    {
        Configure(CreateConfig(PublicUrl));

        _factory.GetClient<CadsMiReportPresignStorageClient>()
            .Config.AuthenticationRegion.Should().BeNullOrEmpty();
    }

    [Fact]
    public void Configure_WhenUsingIamAuthentication_RegistersPresignClientWithoutNamedCredentials()
    {
        // The default credential chain is resolved when the client is created, so provide one.
        SetEnv("AWS_ACCESS_KEY_ID", "test");
        SetEnv("AWS_SECRET_ACCESS_KEY", "test");

        Configure(CreateConfig(PublicUrl, useIam: true));

        _factory.HasStorageClient(nameof(CadsMiReportStorageClient)).Should().BeTrue();
        _factory.GetClient<CadsMiReportPresignStorageClient>()
            .Config.ServiceURL.Should().StartWith(PublicUrl);
    }

    [Fact]
    public void Configure_WhenPublicServiceUrlSetWithoutCredentials_Throws()
    {
        var config = CreateConfig(PublicUrl);

        Environment.SetEnvironmentVariable(KeyVar, null);

        var act = () => Configure(config);

        act.Should().Throw<InvalidOperationException>().WithMessage("*credentials*");
    }
}