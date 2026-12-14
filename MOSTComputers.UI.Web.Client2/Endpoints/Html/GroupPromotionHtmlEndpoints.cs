using System.Text;
using Microsoft.AspNetCore.Mvc;
using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.UI.Web.Client2.Endpoints.Images;
using static MOSTComputers.UI.Web.Common.Utils.UrlUtils;

namespace MOSTComputers.UI.Web.Client2.Endpoints.Html;

public static class GroupPromotionHtmlEndpoints
{
    internal const string EndpointGroupUniqueRoute = "groupPromotion/" + "html";

    public static IEndpointConventionBuilder MapGroupPromotionHtmlEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupUniqueRoute);

        endpointGroup.MapGet("/{promotionId:int}", GetHtmlForGroupPromotionAsync);

        return endpointGroup;
    }

    private static async Task<IResult> GetHtmlForGroupPromotionAsync(
        HttpContext httpContext,
        [FromRoute] int promotionId,
        [FromServices] IGroupPromotionReadService groupPromotionReadService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService)
    {
        HttpRequest request = httpContext.Request;

        GroupPromotionContent? groupPromotion = await groupPromotionReadService.GetByIdAsync(promotionId);

        if (groupPromotion == null || string.IsNullOrEmpty(groupPromotion.HtmlContent))
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        List<GroupPromotionImageFileData> groupPromotionImages = await groupPromotionImageFileDataService.GetAllInPromotionAsync(promotionId);

        string? modifiedPromotionHtml = groupPromotionReadService.ChangeLegacyUrlsToNewOnes(
            groupPromotion.HtmlContent,
            groupPromotionImages,
            promotionImageFile =>
            {
                return '/' + JoinUrlPath(
                    EndpointRoutingCommonElements.ApiEndpointPathPrefix,
                    GroupPromotionImageFileEndpoints.EndpointGroupUniqueRoute,
                    promotionImageFile.Id.ToString());
            });

        if (modifiedPromotionHtml == null)
        {
            return Results.NoContent();
        }

        httpContext.Response.Headers.TryAdd("Content-Disposition", "inline; filename=data.xml");

        return Results.Content(
            modifiedPromotionHtml,
            "text/html",
            Encoding.UTF8,
            StatusCodes.Status200OK);
    }
}
