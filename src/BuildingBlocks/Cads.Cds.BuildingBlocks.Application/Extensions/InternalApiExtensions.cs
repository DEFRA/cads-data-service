using Cads.Cds.BuildingBlocks.Application.Attributes;
using Microsoft.AspNetCore.Builder;

namespace Cads.Cds.BuildingBlocks.Application.Extensions;

public static class InternalApiExtensions
{
    public static TBuilder MarkInternal<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new InternalApiAttribute());
}