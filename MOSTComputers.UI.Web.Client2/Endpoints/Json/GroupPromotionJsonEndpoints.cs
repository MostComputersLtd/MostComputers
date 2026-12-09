using Microsoft.AspNetCore.Mvc;
using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;

namespace MOSTComputers.UI.Web.Client2.Endpoints.Json;

internal static class GroupPromotionJsonEndpoints
{
    internal const string EndpointGroupUniqueRoute = "promotionGroup/" + "json";

    public static IEndpointConventionBuilder MapGroupPromotionJsonDataEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupUniqueRoute);

        endpointGroup.MapGet("/relatedProducts/{promotionId}", GetGroupPromotionRelatedProductsAsync);

        return endpointGroup;
    }

    private static async Task<IResult> GetGroupPromotionRelatedProductsAsync(
        HttpContext httpContext,
        [FromRoute(Name = "promotionId")] int promotionId,
        [FromServices] IGroupPromotionReadService groupPromotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService)
    {
        GroupPromotionContent? promotion = await groupPromotionService.GetByIdAsync(promotionId);

        if (promotion == null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

        List<int> relatedProductIds = await groupPromotionProductBindingsService.GetAllProductIdsBoundToPromotionAsync(promotionId);

        return Results.Json(relatedProductIds, statusCode: 200);
    }
}
