using Cads.Cds.Api.Application.Queries.Bovine.AnimalsOnHolding;
using Cads.Cds.Api.Bovine.Requests.Animals;
using Cads.Cds.Api.Common;
using Cads.Cds.BuildingBlocks.Application.Queries.Pagination;
using Cads.Cds.BuildingBlocks.Application.Queries.Sorting;

namespace Cads.Cds.Api.Bovine.Adapters;

public static class AnimalsOnHoldingRequestAdapter
{
    public static GetAnimalsOnHolding ToQuery(
        GetAnimalsOnHoldingRequest request,
        AnimalsOnHoldingFilters filters,
        PagingOptionsRequest paging,
        SortingOptionsRequest<AnimalsOnHoldingOrderBy> sorting)
    {
        return new GetAnimalsOnHolding
        {
            Cph = request.Cph,

            Filters = new AnimalsOnHoldingFilters
            {
                Sex = filters.Sex,
                BreedCode = filters.BreedCode,
            },

            Paging = new PagingOptions
            {
                Page = paging.Page,
                PageSize = paging.PageSize
            },

            Sorting = new SortingOptions<AnimalsOnHoldingOrderBy>
            {
                OrderBy = sorting.OrderBy,
                Direction = sorting.Direction
            }
        };
    }
}