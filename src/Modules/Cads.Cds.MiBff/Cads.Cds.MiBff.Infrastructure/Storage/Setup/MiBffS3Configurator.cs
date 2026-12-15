using Amazon.S3;
using Cads.Cds.BuildingBlocks.Infrastructure.Storage.Abstractions;
using Cads.Cds.MiBff.Infrastructure.Storage.Clients;
using Cads.Cds.MiBff.Infrastructure.Storage.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Cads.Cds.MiBff.Infrastructure.Storage.Setup;

public class MiBffS3Configurator(MiBffStorageConfiguration config) : IConfigureS3Clients
{
    public void Configure(IServiceProvider sp)
    {
        var factory = sp.GetRequiredService<IS3ClientFactory>();
        var amazonConfig = sp.GetRequiredService<AmazonS3Config>();

        factory.AddClient<MiBffInternalStorageClient>(
            config.CadsInternal.BucketName,
            config.CadsInternal.HealthcheckEnabled,
            amazonConfig);

        if (config.CadsMiReports.UseIamAuthentication)
        {
            factory.AddClient<CadsMiReportStorageClient>(
                config.CadsMiReports.BucketName,
                config.CadsMiReports.HealthcheckEnabled,
                amazonConfig);
        }
        else
        {
            factory.AddClientWithCredentials<CadsMiReportStorageClient>(
                config.CadsMiReports.BucketName,
                config.CadsMiReports.HealthcheckEnabled,
                config.CadsMiReports.AccessKeySecretName,
                config.CadsMiReports.SecretKeySecretName,
                amazonConfig);
        }

        ConfigureForDevelopment(factory, amazonConfig, config);
    }

    private static void ConfigureForDevelopment(IS3ClientFactory factory, AmazonS3Config amazonConfig, MiBffStorageConfiguration storageConfiguration)
    {
        if (!string.IsNullOrWhiteSpace(storageConfiguration.CadsMiReports.PublicServiceUrl))
        {
            // Same credentials and bucket, but signed against the URL the browser can reach.
            // Signing is local, so this client never makes a network call.
            var presignConfig = new AmazonS3Config
            {
                ForcePathStyle = true,
                AuthenticationRegion = amazonConfig.AuthenticationRegion
                               ?? amazonConfig.RegionEndpoint?.SystemName,
                ServiceURL = storageConfiguration.CadsMiReports.PublicServiceUrl
            };

            if (storageConfiguration.CadsMiReports.UseIamAuthentication)
            {
                factory.AddClient<CadsMiReportPresignStorageClient>(
                    storageConfiguration.CadsMiReports.BucketName,
                    healthCheckEnabled: false,
                    presignConfig);
            }
            else
            {
                factory.AddClientWithCredentials<CadsMiReportPresignStorageClient>(
                    storageConfiguration.CadsMiReports.BucketName,
                    healthCheckEnabled: false,
                    storageConfiguration.CadsMiReports.AccessKeySecretName,
                    storageConfiguration.CadsMiReports.SecretKeySecretName,
                    presignConfig);
            }
        }
    }
}