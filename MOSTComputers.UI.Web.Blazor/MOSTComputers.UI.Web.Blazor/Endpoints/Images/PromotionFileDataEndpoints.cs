using Microsoft.AspNetCore.Mvc;
using MOSTComputers.Services.PromotionFileManagement.Services.Contracts;
using static MOSTComputers.Utils.Files.ContentTypeUtils;
using MOSTComputers.Services.PromotionFileManagement.Configuration;
using MOSTComputers.Services.ProductRegister.Services.Promotions.PromotionFiles.Contracts;
using MOSTComputers.Models.Product.Models.Promotions.Files;

namespace MOSTComputers.UI.Web.Blazor.Endpoints.Images;

public static class PromotionFileDataEndpoints
{
    internal const string EndpointGroupRoute = EndpointRoutingCommonElements.ApiEndpointPathPrefix + "images/" + "promotionFileData";

    public static IEndpointConventionBuilder MapPromotionFileDataEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupRoute);

        // endpointGroup.MapGet("/{fullFileName}", GetPromotionFile);
        endpointGroup.MapGet("/{id}", GetPromotionFileAsync);

        return endpointGroup;
    }

    // private static IResult GetPromotionFile(
    //     [FromRoute] string fullFileName,
    //     [FromKeyedServices(ConfigureServices.PromotionFileManagerKey)] ILocalFileManagementService promotionFileManagementService)
    // {
    //     if (string.IsNullOrWhiteSpace(fullFileName))
    //     {
    //         return Results.Problem(
    //             statusCode: StatusCodes.Status400BadRequest,
    //             detail: "The file name cannot be null or empty.");
    //     }
    //
    //     fullFileName = Path.GetFileName(fullFileName);
    //
    //     string? contentType = GetContentTypeFromExtension(fullFileName);
    //
    //     if (string.IsNullOrWhiteSpace(contentType))
    //     {
    //         contentType = "application/octet-stream";
    //     }
    //
    //     Stream? fileStream = promotionFileManagementService.GetFileStream(fullFileName);
    //
    //     if (fileStream is null)
    //     {
    //         return Results.Problem(
    //             statusCode: StatusCodes.Status404NotFound,
    //             detail: $"The file was not found: {fullFileName}.");
    //     }
    //
    //     return Results.File(fileStream, contentType);
    // }

    private static async Task<IResult> GetPromotionFileAsync(
        [FromRoute(Name = "id")] int id,
        [FromServices] IPromotionFileService promotionFileService)
    {
        PromotionFileInfo? promotionFileInfo = await promotionFileService.GetByIdAsync(id);

        if (promotionFileInfo == null) return Results.Problem(
            statusCode: StatusCodes.Status404NotFound,
            detail: $"The file (ID: {id}) was not found.");

        Stream? fileStream = await promotionFileService.GetFileDataByIdAsync(id);

        if (fileStream == null) return Results.Problem(statusCode: StatusCodes.Status500InternalServerError);

        return Results.File(fileStream, promotionFileInfo.ContentType);
    }
}
