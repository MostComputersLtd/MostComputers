using System.Text;
using Microsoft.AspNetCore.Mvc;
using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.UI.Web.Blazor.Endpoints.Images;
using static MOSTComputers.UI.Web.Common.Utils.UrlUtils;

namespace MOSTComputers.UI.Web.Blazor.Endpoints.Html;

public static class GroupPromotionHtmlEndpoints
{
    internal const string EndpointGroupRoute = EndpointRoutingCommonElements.ApiEndpointPathPrefix + "groupPromotion/" + "html";

    public static IEndpointConventionBuilder MapGroupPromotionHtmlEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupRoute);

        endpointGroup.MapGet("/{promotionId:int}", GetHtmlForGroupPromotionAsync)
            .AllowAnonymous();

        return endpointGroup;
    }

    private static async Task<IResult> GetHtmlForGroupPromotionAsync(
        HttpContext httpContext,
        [FromRoute] int promotionId,
        [FromServices] IGroupPromotionReadService groupPromotionReadService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService)
    {
        HttpRequest httpRequest = httpContext.Request;

        GroupPromotionContent? groupPromotion = await groupPromotionReadService.GetByIdAsync(promotionId);

        if (groupPromotion == null || string.IsNullOrEmpty(groupPromotion.HtmlContent))
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        string baseUrl = $"{httpRequest.Scheme}://{httpRequest.Host}{httpRequest.PathBase}/";

        List<GroupPromotionImageFileData> groupPromotionImages = await groupPromotionImageFileDataService.GetAllInPromotionAsync(promotionId);

        string? modifiedPromotionHtml = groupPromotionReadService.ChangeLegacyUrlsToNewOnes(
            groupPromotion.HtmlContent,
            groupPromotionImages,
            promotionImageFile =>
            {
                return JoinUrlPath(
                    baseUrl,
                    GroupPromotionImageFileEndpoints.EndpointGroupRoute,
                    promotionImageFile.Id.ToString());
            });

        if (modifiedPromotionHtml == null)
        {
            return Results.NoContent();
        }

        httpContext.Response.Headers.TryAdd("Content-Disposition", "inline; filename=data.html");

        return Results.Content(
            modifiedPromotionHtml,
            "text/html",
            Encoding.UTF8,
            StatusCodes.Status200OK);
    }
}
