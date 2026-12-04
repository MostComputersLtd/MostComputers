using System.Diagnostics;
using System.Text;
using System.Text.Json;
using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MOSTComputers.Models.FileManagement.Models;
using MOSTComputers.Models.Product.Models;
using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Models.Product.Models.Validation;
using MOSTComputers.Services.DataAccess.Products.Models.Responses.Promotions.GroupPromotionImages;
using MOSTComputers.Services.ProductRegister.Models.Requests.Product;
using MOSTComputers.Services.ProductRegister.Models.Requests.PromotionGroups;
using MOSTComputers.Services.ProductRegister.Models.Responses;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Products.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.UI.Web.Blazor.Components.Primitives;
using MOSTComputers.UI.Web.Blazor.Endpoints;
using MOSTComputers.UI.Web.Blazor.Endpoints.Images;
using OneOf;
using OneOf.Types;
using static MOSTComputers.UI.Web.Blazor.Components.PromotionGroups.GroupPromotionEditor;
using static MOSTComputers.UI.Web.Blazor.Components.PromotionGroups.GroupPromotionEditorImage;
using static MOSTComputers.UI.Web.Blazor.Utils.AuthenticationUtils;
using static MOSTComputers.Utils.Files.FilePathUtils;

namespace MOSTComputers.UI.Web.Blazor.Components.PromotionGroups;

public static class PromotionGroupsPageComponentEndpoints
{
    public sealed class GroupPromotionSearchData
    {
        public string? SearchData { get; set; }
        public int? PromotionGroupId { get; set; }
        public bool? ActiveOnly { get; set; }
    }

    public sealed class PromotionAddRelatedProductSearchData
    {
        public string? SearchData { get; set; }
        public int? ManufacturerId { get; set; }
        public bool? AvailableOnly { get; set; }
    }

    public sealed class GroupPromotionImageData
    {
        public int? Index { get; set; }
        public string? ImageUrl { get; set; }
        public string? ContentType { get; set; }
    }

    public sealed class GroupPromotionImageResizePopupData
    {
        public string? ImageIdentifierText { get; set; }
        public string? ImageUrl { get; set; }
        public int? CurrentWidth { get; set; }
        public int? CurrentHeight { get; set; }
        public int? PreferredResizeWidth { get; set; }
        public int? PreferredResizeHeight { get; set; }
		public string? OriginalFileName { get; set; }
		public string? OriginalContentType { get; set; }
        public MarginOptions? MarginOptions { get; set; }
    }

    public sealed class MarginOptions
    {
        public string Top { get; set; } = "0px";
        public string Right { get; set; } = "0px";
        public string Bottom { get; set; } = "0px";
        public string Left { get; set; } = "0px";
    }

    public sealed class PromotionGroupLogoImageData
    {
        public string? ImageUrl { get; set; }
        public string? ContentType { get; set; }
    }

    public sealed class GroupPromotionCreateRequest
    {
        public string? Name { get; set; }
        public int? GroupId { get; set; }
        public string? HtmlContent { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public int? DisplayOrder { get; set; }
        public bool? Disabled { get; set; }
        public bool? Restricted { get; set; }
        public bool? MemberOfDefaultGroup { get; set; }
        public int? DefaultGroupPriority { get; set; }
        public List<IFormFile>? PromotionImageCreateRequests { get; set; }
        public List<int>? RelatedProductIds { get; set; }
    }

    public sealed class GroupPromotionUpdateRequest
    {
        public int? Id { get; set; }
        public string? Name { get; set; }
        public int? GroupId { get; set; }
        public string? HtmlContent { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? ExpirationDate { get; set; }
        public int? DisplayOrder { get; set; }
        public bool? Disabled { get; set; }
        public bool? Restricted { get; set; }
        public bool? MemberOfDefaultGroup { get; set; }
        public int? DefaultGroupPriority { get; set; }
        public List<GroupPromotionImageKeepRequest>? ImageIdsToKeep { get; set; }
        public List<GroupPromotionImageCreateRequest>? PromotionImageCreateRequests { get; set; }
        public List<GroupPromotionImageChangeFileRequest>? PromotionImageChangeFileRequests { get; set; }
        public List<int>? RelatedProductIds { get; set; }
    }

    public sealed class GroupPromotionImageKeepRequest
    {
        public int? Id { get; set; }
        public int? ImageIndex { get; set; }
    }

    public sealed class GroupPromotionImageChangeFileRequest
    {
        public int? Id { get; set; }
        public int? ImageIndex { get; set; }
        public IFormFile? NewImageFile { get; set; }
    }

    public sealed class GroupPromotionImageCreateRequest
    {
        public IFormFile? ImageFile { get; set; }
        public int? ImageIndex { get; set; }
    }

    public sealed class PromotionGroupCreateRequest
    {
        public string? Name { get; init; }
        public int? DisplayOrder { get; init; }
        public int? RelatedManufacturerId { get; init; }
        public IFormFile? LogoImage { get; init; }
    }

    public sealed class PromotionGroupUpdateRequest
    {
        public int? Id { get; init; }
        public string? Name { get; init; }
        public int? DisplayOrder { get; init; }
        public int? RelatedManufacturerId { get; init; }
        public bool? PreserveOldImage { get; init; }
        public IFormFile? NewLogoImage { get; init; }
    }

    private readonly struct InvalidImageRequestResult { }

    internal const string EndpointGroupRoute = EndpointRoutingCommonElements.ApiEndpointPathPrefix + "components/" + "promotionGroups";

    private const string _blobUrlSchema = "blob:";

    private const string _serverImageRepresentationStart = "|/imageStart/%|";
    private const string _serverImageRepresentationEnd = "|/imageEnd/%|";

    private const string _serverImageIndexPrefix = "index=";
    private const int _maxPromotionImageSize = 10 * 1024 * 1024;
    private const int _maxPromotionGroupLogoImageSize = 10 * 1024 * 1024;

    private const string _promotionFileVersionQueryParameter = "v";

    private const string _invalidImageHtmlRepresentationsErrorDetail = "Invalid images in HTML Content";

    public static IEndpointConventionBuilder MapPromotionGroupPageComponentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupRoute)
            .RequireAuthorization(Policies.Cookie)
            .RequireAuthorization(x => x.RequireRole("PromotionEditor"))
            .DisableCookieRedirect();

        endpointGroup.MapGet("/editor/new", GetGroupPromotionEditorForNewItemAsync);
        endpointGroup.MapGet("/editor/{id:int?}", GetGroupPromotionEditorForExistingItemAsync);

        endpointGroup.MapGet("/groupEditorPopup/new", GetPromotionGroupEditorForNewItemAsync);
        endpointGroup.MapGet("/groupEditorPopup/{id:int?}", GetPromotionGroupEditorForExistingItemAsync);

        endpointGroup.MapGet("/relatedProduct/{productId:int?}", GetGroupPromotionRelatedProductComponentAsync);

        endpointGroup.MapGet("/addRelatedProductsPopup", GetAddRelatedProductsToPromotionPopupComponentAsync);

        endpointGroup.MapPost("/relatedProducts", GetGroupPromotionRelatedProductComponentsAsync);

        endpointGroup.MapPost("/search", GetGroupPromotionsListAsync);
        endpointGroup.MapPost("/searchRelatedProducts", GetAddRelatedProductsSearchResultsComponentAsync);

        endpointGroup.MapPost("/images", GetGroupPromotionImageComponent);
        endpointGroup.MapPost("/groupImages", GetPromotionGroupImageComponent);

        endpointGroup.MapPost("/imagesResizePopup", GetGroupPromotionImageResizePopup);

        endpointGroup.MapPost("/create", InsertNewPromotionAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        endpointGroup.MapPost("/createGroup", InsertNewPromotionGroupAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        endpointGroup.MapPut("/update", UpdatePromotionAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        endpointGroup.MapPut("/updateGroup", UpdatePromotionGroupAsync)
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        return endpointGroup;
    }

    private static async Task<IResult> GetGroupPromotionsListAsync(
        HttpContext httpContext,
        [FromServices] IPromotionGroupService promotionGroupService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromBody] GroupPromotionSearchData? searchData = null)
    {
        List<GroupPromotionContent> groupPromotions;
        List<PromotionGroup> promotionGroups;

        if (searchData?.PromotionGroupId != null)
        {
            int groupId = searchData.PromotionGroupId.Value;

            groupPromotions = await groupPromotionService.GetAllInGroupAsync(groupId);

            PromotionGroup? promotionGroup = await promotionGroupService.GetByIdAsync(groupId);

            promotionGroups = promotionGroup != null ? [promotionGroup] : [];
        }
        else
        {
            groupPromotions = await groupPromotionService.GetAllAsync();
            promotionGroups = await promotionGroupService.GetAllAsync();
        }

        if (searchData?.ActiveOnly == true)
        {
            groupPromotions = GetOnlyActivePromotions(groupPromotions);
        }

        if (searchData?.SearchData is not null)
        {
            GroupPromotionContent? promotionById = null;

            string searchDataTrimmed = searchData.SearchData.Trim();

            if (int.TryParse(searchDataTrimmed, out int idInSearch))
            {
                int contentWithIdIndex = groupPromotions.FindIndex(x => x.Id == idInSearch);

                if (contentWithIdIndex >= 0)
                {
                    GroupPromotionContent contentWithId = groupPromotions[contentWithIdIndex];

                    promotionById = contentWithId;

                    groupPromotions.RemoveAt(contentWithIdIndex);
                }
            }    

            List<GroupPromotionContent> filteredGroupPromotions = new();

            string[] searchTerms = searchData.SearchData.Split(' ');

            foreach (GroupPromotionContent groupPromotionContent in groupPromotions)
            {
                if (groupPromotionContent.Name is null) continue;

                bool containsAllSearchTerms = true;

                foreach (string searchTerm in searchTerms)
                {
                    if (!groupPromotionContent.Name.Contains(searchTerm))
                    {
                        containsAllSearchTerms = false;

                        break;
                    }
                }

                if (containsAllSearchTerms)
                {
                    filteredGroupPromotions.Add(groupPromotionContent);
                }
            }

            if (searchData.PromotionGroupId == null)
            {
                filteredGroupPromotions = filteredGroupPromotions
                    .OrderBy(x => x.DefaultGroupPriority ?? int.MaxValue)
                    .ToList();
            }

            if (promotionById != null)
            {
                filteredGroupPromotions.Insert(0, promotionById);
            }

            groupPromotions = filteredGroupPromotions;
        }

        List<GroupPromotionList.PromotionDisplayData> promotionDatas = [];

        foreach (GroupPromotionContent groupPromotion in groupPromotions)
        {
            GroupPromotionList.PromotionDisplayData promotionData = new()
            {
                Promotion = groupPromotion,
                PromotionGroup = promotionGroups.FirstOrDefault(x => x.Id == groupPromotion.GroupId),
            };

            promotionDatas.Add(promotionData);
        }

        return new RazorComponentResult<GroupPromotionList>(new
        {
            Promotions = promotionDatas,
        });
    }

    private static List<GroupPromotionContent> GetOnlyActivePromotions(List<GroupPromotionContent> groupPromotions)
    {
        List<GroupPromotionContent> output = new();

        foreach (GroupPromotionContent groupPromotion in groupPromotions)
        {
            if (groupPromotion.Disabled == true) continue;

            if (groupPromotion.ExpirationDate is not null
                && groupPromotion.ExpirationDate < DateTime.Now)
            {
                continue;
            }

            output.Add(groupPromotion);
        }

        return output;
    }

    private static async Task<IResult> GetGroupPromotionEditorForNewItemAsync(
        HttpContext httpContext,
        [FromServices] IPromotionGroupService promotionGroupService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IProductService productService,
        [FromServices] IGroupPromotionImageFileService groupPromotionImageFileService)
    {
        return await GetGroupPromotionEditorAsync(
            httpContext,
            promotionGroupService,
            groupPromotionService,
            groupPromotionImageFileService,
            groupPromotionProductBindingsService,
            productService,
            null);
    }

    private static async Task<IResult> GetGroupPromotionEditorForExistingItemAsync(
        HttpContext httpContext,
        [FromServices] IPromotionGroupService promotionGroupService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionImageFileService groupPromotionImageFileService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IProductService productService,
        [FromRoute] int? id = null)
    {
        if (id == null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

        return await GetGroupPromotionEditorAsync(
            httpContext,
            promotionGroupService,
            groupPromotionService,
            groupPromotionImageFileService,
            groupPromotionProductBindingsService,
            productService,
            id);
    }

    private static async Task<IResult> GetGroupPromotionEditorAsync(
        HttpContext httpContext,
        IPromotionGroupService promotionGroupService,
        IGroupPromotionService groupPromotionService,
        IGroupPromotionImageFileService groupPromotionImageFileService,
        IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        IProductService productService,
        int? id)
    {
        List<PromotionGroup> promotionGroups = await promotionGroupService.GetAllAsync();

        promotionGroups.RemoveAll(x => x.IsDefault);

        if (id == null)
        {
            GroupPromotionContentEditorData newPromotionData = new()
            {
                Id = null,
                Name = null,
                GroupId = null,
                HtmlContent = null,
                StartDate = null,
                ExpirationDate = null,
                MinDateValue = groupPromotionService.GetMinStartDate(),
                DisplayOrder = null,
                DateModified = null,
                Disabled = null,
                Restricted = null,
                MemberOfDefaultGroup = null,
                DefaultGroupPriority = null,
                Images = new(),
            };

            return new RazorComponentResult<GroupPromotionEditor>(new
            {
                PromotionData = newPromotionData,
                AvailablePromotionGroups = promotionGroups,
            });
        }

        GroupPromotionContent? groupPromotionContent = await groupPromotionService.GetByIdAsync(id.Value);

        if (groupPromotionContent == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        HttpRequest httpRequest = httpContext.Request;

        string baseUrl = $"https://{httpRequest.Host}{httpRequest.PathBase}/";

        List<GroupPromotionImageFileData> groupPromotionImageFiles = await groupPromotionImageFileService.GetAllInPromotionAsync(id.Value);

        List<GroupPromotionImageEditorData> groupPromotionImageDatas = new();

        for (int i = 0; i < groupPromotionImageFiles.Count; i++)
        {
            GroupPromotionImageFileData imageFile = groupPromotionImageFiles[i];

            string imageUrl = CombinePathsWithSeparator('/', baseUrl, GroupPromotionImageFileEndpoints.EndpointGroupRoute, imageFile.Id.ToString());

            imageUrl = QueryHelpers.AddQueryString(imageUrl, _promotionFileVersionQueryParameter, imageFile.Version.ToString());

            GroupPromotionImageEditorData imageData = new()
            {
                Index = i,
                ImageId = imageFile.ImageId,
                ImageUrl = imageUrl,
                Title = imageFile.FileName,
                FileName = imageFile.FileName,
                ContentType = imageFile.ContentType,
            };

            groupPromotionImageDatas.Add(imageData);
        }

        List<int> relatedProductIds = await groupPromotionProductBindingsService.GetAllProductIdsBoundToPromotionAsync(id.Value);

        List<MOSTComputers.Models.Product.Models.Product> relatedProducts = await productService.GetByIdsAsync(relatedProductIds);

        GroupPromotionContentEditorData groupPromotionContentEditorData = new()
        {
            Id = groupPromotionContent.Id,
            Name = groupPromotionContent.Name,
            GroupId = groupPromotionContent.GroupId,
            HtmlContent = groupPromotionContent.HtmlContent,
            StartDate = groupPromotionContent.StartDate,
            ExpirationDate = groupPromotionContent.ExpirationDate,
            MinDateValue = groupPromotionService.GetMinStartDate(),
            DisplayOrder = groupPromotionContent.DisplayOrder,
            DateModified = groupPromotionContent.DateModified,
            Disabled = groupPromotionContent.Disabled,
            Restricted = groupPromotionContent.Restricted,
            MemberOfDefaultGroup = groupPromotionContent.MemberOfDefaultGroup,
            DefaultGroupPriority = groupPromotionContent.DefaultGroupPriority,
            Images = groupPromotionImageDatas,
            RelatedProducts = relatedProducts,
        };

        return new RazorComponentResult<GroupPromotionEditor>(new
        {
            PromotionData = groupPromotionContentEditorData,
            AvailablePromotionGroups = promotionGroups,
        });
    }

    private static async Task<RazorComponentResult<PromotionGroupEditorPopup>> GetPromotionGroupEditorForNewItemAsync(
        [FromServices] IManufacturerService manufacturerService,
        [FromServices] IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService)
    {
        (List<Manufacturer> manufacturers, int? relatedManufacturerId) = await GetManufacturersForGroupEditorPopupAsync(
            null, manufacturerService, manufacturerToPromotionGroupRelationService);

        return new RazorComponentResult<PromotionGroupEditorPopup>(new
        {
            PopupData = new PromotionGroupEditorPopup.PromotionGroupEditorData()
            {
                IsVisible = false,
                Id = null,
                Name = null,
                Header = null,
                LogoImage = null,
                LogoContentType = null,
                DisplayOrder = null,
                IsDefault = false,
                ShowEmptyForLogged = false,
                ShowEmptyForNonLogged = false,
                RelatedManufacturerId = relatedManufacturerId,
                ManufacturersThatCanBeRelated = manufacturers,
            }
        });
    }

    private static async Task<IResult> GetPromotionGroupEditorForExistingItemAsync(
        [FromRoute] int id,
        [FromServices] IPromotionGroupService promotionGroupService,
        [FromServices] IManufacturerService manufacturerService,
        [FromServices] IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService)
    {
        PromotionGroup? promotionGroup = await promotionGroupService.GetByIdAsync(id);

        if (promotionGroup == null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

        (List<Manufacturer> manufacturers, int? relatedManufacturerId) = await GetManufacturersForGroupEditorPopupAsync(
            promotionGroup, manufacturerService, manufacturerToPromotionGroupRelationService);

        return new RazorComponentResult<PromotionGroupEditorPopup>(new
        {
            PopupData = new PromotionGroupEditorPopup.PromotionGroupEditorData()
            {
                IsVisible = false,
                Id = promotionGroup.Id,
                Name = promotionGroup.Name,
                Header = promotionGroup.Header,
                LogoImage = promotionGroup.LogoImage,
                LogoContentType = promotionGroup.LogoContentType,
                DisplayOrder = promotionGroup.DisplayOrder,
                IsDefault = promotionGroup.IsDefault,
                ShowEmptyForLogged = promotionGroup.ShowEmptyForLogged,
                ShowEmptyForNonLogged = promotionGroup.ShowEmptyForNonLogged,
                RelatedManufacturerId = relatedManufacturerId,
                ManufacturersThatCanBeRelated = manufacturers,
            }
        });
    }

    private static async Task<(List<Manufacturer>, int?)> GetManufacturersForGroupEditorPopupAsync(
        PromotionGroup? promotionGroup,
        IManufacturerService manufacturerService,
        IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService)
    {
        List<Manufacturer> manufacturers = await manufacturerService.GetAllAsync();

        List<ManufacturerToPromotionGroupRelation> manufacturerToPromotionGroupRelations
            = await manufacturerToPromotionGroupRelationService.GetAllAsync();

        int? relatedManufacturerId = null;

        List<Manufacturer> manufacturersWithNoRelations = [];

        foreach (Manufacturer manufacturer in manufacturers)
        {
            ManufacturerToPromotionGroupRelation? relation = manufacturerToPromotionGroupRelations.Find(x => x.ManufacturerId == manufacturer.Id);

            if (relation == null)
            {
                manufacturersWithNoRelations.Add(manufacturer);

                continue;
            }

            if (relation.PromotionGroupId != promotionGroup?.Id)
            {
                continue;
            }

            relatedManufacturerId = manufacturer.Id;

            manufacturersWithNoRelations.Add(manufacturer);
        }

        return (manufacturersWithNoRelations, relatedManufacturerId);
    }

    private static RazorComponentResult<GroupPromotionAddRelatedProductsPopup> GetAddRelatedProductsToPromotionPopupComponentAsync(
        [FromQuery] int? selectedPromotionGroupId = null)
    {
        return new RazorComponentResult<GroupPromotionAddRelatedProductsPopup>(new
        {
            SelectedPromotionGroupId = selectedPromotionGroupId,
        });
    }

    
    private static async Task<RazorComponentResult<GroupPromotionAddRelatedProductsSearchResults>> GetAddRelatedProductsSearchResultsComponentAsync(
        [FromServices] IProductSearchService productSearchService,
        [FromBody] PromotionAddRelatedProductSearchData request)
    {
        ProductSearchRequest productSearchRequest = new()
        {
            UserInputString = request.SearchData,
            ManufacturerId = request.ManufacturerId,
            ProductStatus = request.AvailableOnly == true ? ProductStatusSearchOptions.Available : ProductStatusSearchOptions.AvailableAndCall,
        };

        List<MOSTComputers.Models.Product.Models.Product> searchResults
            = await productSearchService.SearchProductsAsync(productSearchRequest);

        return new RazorComponentResult<GroupPromotionAddRelatedProductsSearchResults>(new
        {
            Products = searchResults,
        });
    }

    private static async Task<IResult> GetGroupPromotionRelatedProductComponentAsync(
        [FromRoute] int? productId,
        [FromServices] IProductService productService)
    {
        if (productId == null) return Results.Problem(statusCode: StatusCodes.Status400BadRequest);

        MOSTComputers.Models.Product.Models.Product? product = await productService.GetByIdAsync(productId.Value);

        return new RazorComponentResult<GroupPromotionEditorRelatedProduct>(new
        {
            Product = product,
        });
    }

    private static async Task<IResult> GetGroupPromotionRelatedProductComponentsAsync(
        [FromBody] List<int>? productIds,
        [FromServices] IProductService productService)
    {
        if (productIds == null) return Results.Problem(statusCode: StatusCodes.Status400BadRequest);

        List<MOSTComputers.Models.Product.Models.Product> products = await productService.GetByIdsAsync(productIds);
        
        List<MOSTComputers.Models.Product.Models.Product> orderedProducts = products
            .OrderBy(x => productIds.IndexOf(x.Id))
            .ToList();

        return new RazorComponentResult<GroupPromotionEditorRelatedProducts>(new
        {
            Products = orderedProducts,
        });
    }

    private static IResult GetGroupPromotionImageComponent(
        HttpContext httpContext,
        [FromBody] GroupPromotionImageData imageUrlData)
    {
        string? imageUrl = imageUrlData?.ImageUrl;

        if (imageUrlData?.Index == null
            || imageUrl == null
            || !Uri.IsWellFormedUriString(imageUrl, UriKind.Absolute)
            || imageUrlData.ContentType == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        string? imageUrlToCompare = imageUrl;

        if (imageUrl.StartsWith(_blobUrlSchema))
        {
            imageUrlToCompare = imageUrl[_blobUrlSchema.Length..];
        }

        if (!Uri.TryCreate(imageUrlToCompare, UriKind.Absolute, out Uri? result)
            || !DoesUriMatchOriginWithRequest(result, httpContext.Request))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        return new RazorComponentResult<GroupPromotionEditorImage>(new
        {
            Image = new GroupPromotionImageEditorData()
            {
                Index = imageUrlData.Index.Value,
                ImageUrl = imageUrl,
                Title = imageUrl,
                ContentType = imageUrlData.ContentType,
            }
        });
    } 

    private static IResult GetPromotionGroupImageComponent(
        HttpContext httpContext,
        [FromBody] PromotionGroupLogoImageData imageUrlData)
    {
        string? imageUrl = imageUrlData?.ImageUrl;

        if (imageUrl == null
            || !Uri.IsWellFormedUriString(imageUrl, UriKind.Absolute)
            || imageUrlData!.ContentType == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        string? imageUrlToCompare = imageUrl;

        if (imageUrl.StartsWith(_blobUrlSchema))
        {
            imageUrlToCompare = imageUrl[_blobUrlSchema.Length..];
        }

        if (!Uri.TryCreate(imageUrlToCompare, UriKind.Absolute, out Uri? result)
            || !DoesUriMatchOriginWithRequest(result, httpContext.Request))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        return new RazorComponentResult<PromotionGroupEditorPopupImage>(new
        {
            ImageUrl = imageUrl,
            ContentType = imageUrlData.ContentType
        });
    }

    private static IResult GetGroupPromotionImageResizePopup(
        [FromBody] GroupPromotionImageResizePopupData request)
    {
        if (string.IsNullOrEmpty(request.ImageIdentifierText)
            || string.IsNullOrEmpty(request.ImageUrl)
            || request.CurrentWidth == null
            || request.CurrentHeight == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        Popup.MarginOptions marginOptions = new();

        if (request.MarginOptions != null)
        {
            marginOptions.Top = request.MarginOptions.Top;
            marginOptions.Right = request.MarginOptions.Right;
            marginOptions.Bottom = request.MarginOptions.Bottom;
            marginOptions.Left = request.MarginOptions.Left;
        }

        GroupPromotionEditorImageResizePopup.GroupPromotionEditorImageResizePopupData popupData = new()
        {
            IsVisible = true,
            ImageIdentifierText = request.ImageIdentifierText,
            ImageUrl = request.ImageUrl,
            CurrentWidth = request.CurrentWidth.Value,
            CurrentHeight = request.CurrentHeight.Value,
            PreferredResizeWidth = request.PreferredResizeWidth,
            PreferredResizeHeight = request.PreferredResizeHeight,
            OriginalFileName = request.OriginalFileName,
            OriginalContentType = request.OriginalContentType,
            MarginOptions = marginOptions,
        };

        return new RazorComponentResult<GroupPromotionEditorImageResizePopup>(new
        {
            PopupData = popupData,
        });
    }

    private static async Task<IResult> InsertNewPromotionAsync(
        [FromForm] GroupPromotionCreateRequest groupPromotionCreateRequest,
        [FromServices] IGroupPromotionService groupPromotionService)
    {
        List<ServiceGroupPromotionImageCreateRequest> imageCreateRequests = new();

        if (groupPromotionCreateRequest.PromotionImageCreateRequests != null)
        {
            foreach (IFormFile imageFile in groupPromotionCreateRequest.PromotionImageCreateRequests)
            {
                if (imageFile.Length > _maxPromotionImageSize)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status400BadRequest,
                        detail: "File too large");
                }

                Stream imageStream = imageFile.OpenReadStream();

                using MemoryStream memoryStream = new();

                await imageStream.CopyToAsync(memoryStream);

                ServiceGroupPromotionImageCreateRequest imageCreateRequest = new()
                {
                    Image = memoryStream.ToArray(),
                    ContentType = imageFile.ContentType,
                    FileExtension = Path.GetExtension(imageFile.FileName),
                    CustomFileNameWithoutExtension = null,
                };

                imageCreateRequests.Add(imageCreateRequest);
            }
        }

        string? htmlContent = groupPromotionCreateRequest.HtmlContent?.Trim();

        if (htmlContent != null)
        {
            OneOf<string, InvalidImageRequestResult> transformHtmlContentResult
                = TransformImagesInHtml(htmlContent, groupPromotionService.GetValidHtmlContentImageUrlReference);

            if (!transformHtmlContentResult.IsT0)
            {
                return transformHtmlContentResult.Match(
                    x => throw new UnreachableException(),
                    invalidImageRequestResult =>
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status400BadRequest,
                            detail: _invalidImageHtmlRepresentationsErrorDetail);
                    });
            }

            htmlContent = transformHtmlContentResult.AsT0;
        }

        ServiceGroupPromotionContentCreateRequest createRequest = new()
        {
            Name = groupPromotionCreateRequest.Name,
            GroupId = groupPromotionCreateRequest.GroupId,
            HtmlContent = htmlContent,
            StartDate = groupPromotionCreateRequest.StartDate,
            ExpirationDate = groupPromotionCreateRequest.ExpirationDate,
            DisplayOrder = groupPromotionCreateRequest.DisplayOrder,
            Disabled = groupPromotionCreateRequest.Disabled,
            Restricted = groupPromotionCreateRequest.Restricted,
            MemberOfDefaultGroup = groupPromotionCreateRequest.MemberOfDefaultGroup,
            DefaultGroupPriority = groupPromotionCreateRequest.DefaultGroupPriority,
            PromotionImageCreateRequests = imageCreateRequests,
            RelatedProductIds = groupPromotionCreateRequest.RelatedProductIds,
        };

        OneOf<GroupPromotionCreateResult, ValidationResult, ImageFileAlreadyExistsResult, UnexpectedFailureResult> result
            = await groupPromotionService.InsertAsync(createRequest);

        return result.Match(
            createResult => Results.Ok(createResult.Id),
            validationResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            imageFileAlreadyExistsResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            unexpectedFailureResult => Results.Problem(statusCode: StatusCodes.Status500InternalServerError));
    }

    private static async Task<IResult> UpdatePromotionAsync(
        [FromForm] GroupPromotionUpdateRequest groupPromotionUpdateRequest,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionImageCrudService groupPromotionImageService,
        [FromServices] IGroupPromotionImageFileService groupPromotionImageFileService)
    {
        if (groupPromotionUpdateRequest.Id == null) return Results.Problem(statusCode: StatusCodes.Status400BadRequest);

        List<GroupPromotionImageCreateRequest>? promotionImageCreateRequests = groupPromotionUpdateRequest.PromotionImageCreateRequests;
        List<GroupPromotionImageChangeFileRequest>? promotionImageChangeFileRequests = groupPromotionUpdateRequest.PromotionImageChangeFileRequests;
        List<GroupPromotionImageKeepRequest>? imageIdsToKeep = groupPromotionUpdateRequest.ImageIdsToKeep;

        int totalImagesCount = (promotionImageCreateRequests?.Count ?? 0)
            + (promotionImageChangeFileRequests?.Count ?? 0)
            + (imageIdsToKeep?.Count ?? 0);

        ServiceGroupPromotionImageUpsertRequest[] imageUpsertRequests = new ServiceGroupPromotionImageUpsertRequest[totalImagesCount];

        if (promotionImageCreateRequests != null)
        {
            foreach (GroupPromotionImageCreateRequest imageCreateRequest in promotionImageCreateRequests)
            {
                if (imageCreateRequest.ImageIndex == null
                    || imageCreateRequest.ImageIndex < 0
                    || imageCreateRequest.ImageIndex > totalImagesCount)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                IFormFile? imageFile = imageCreateRequest.ImageFile;

                if (imageFile == null
                    || imageFile.Length > _maxPromotionImageSize)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                Stream imageStream = imageFile.OpenReadStream();

                using MemoryStream memoryStream = new();

                await imageStream.CopyToAsync(memoryStream);

                ServiceGroupPromotionImageUpsertRequest imageUpsertRequest = new()
                {
                    Image = memoryStream.ToArray(),
                    ContentType = imageFile.ContentType,
                    FileExtension = Path.GetExtension(imageFile.FileName),
                    CustomFileNameWithoutExtension = null,
                };

                int imageIndex = imageCreateRequest.ImageIndex.Value;

                if (imageUpsertRequests[imageIndex] != null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                imageUpsertRequests[imageIndex] = imageUpsertRequest;
            }
        }

        List<GroupPromotionImage>? currentImages = null;
        List<GroupPromotionImageFileData>? currentImageFiles = null;

        bool areThereAnyFilesToChange = promotionImageChangeFileRequests?.Count > 0;
        bool areThereAnyImagesToKeep = imageIdsToKeep?.Count > 0;

        if (areThereAnyFilesToChange || areThereAnyImagesToKeep)
        {
            currentImages = await groupPromotionImageService.GetAllInPromotionAsync(groupPromotionUpdateRequest.Id.Value);
            currentImageFiles = await groupPromotionImageFileService.GetAllInPromotionAsync(groupPromotionUpdateRequest.Id.Value);
        }

        if (areThereAnyFilesToChange)
        {
            foreach (GroupPromotionImageChangeFileRequest changeFileRequest in promotionImageChangeFileRequests!)
            {
                if (changeFileRequest.ImageIndex == null
                    || changeFileRequest.ImageIndex < 0
                    || changeFileRequest.ImageIndex > totalImagesCount)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                int? imageId = changeFileRequest.Id;

                if (imageId == null) 
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                GroupPromotionImage? existingImage = currentImages!.FirstOrDefault(x => x.Id == imageId);
                GroupPromotionImageFileData? existingImageFile = currentImageFiles!.FirstOrDefault(x => x.ImageId == imageId);

                IFormFile? imageFile = changeFileRequest.NewImageFile;

                if (imageFile == null
                    || imageFile.Length > _maxPromotionImageSize)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                if (existingImage == null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                string imageFileExtension = Path.GetExtension(imageFile.FileName);

                if (existingImageFile == null
                    || Path.GetExtension(existingImageFile.FileName) != imageFileExtension
                    || existingImageFile.ContentType != imageFile.ContentType)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                Stream imageStream = imageFile.OpenReadStream();

                using MemoryStream memoryStream = new();

                await imageStream.CopyToAsync(memoryStream);

                ServiceGroupPromotionImageUpsertRequest imageUpsertRequest = new()
                {
                    ExistingImageId = imageId,
                    Image = memoryStream.ToArray(),
                    ContentType = imageFile.ContentType,
                    FileExtension = imageFileExtension,
                    CustomFileNameWithoutExtension = null,
                };

                int imageIndex = changeFileRequest.ImageIndex.Value;

                if (imageUpsertRequests[imageIndex] != null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                imageUpsertRequests[imageIndex] = imageUpsertRequest;
            }
        }

        if (areThereAnyImagesToKeep)
        { 
            foreach (GroupPromotionImageKeepRequest imageKeepRequest in imageIdsToKeep!)
            {
                if (imageKeepRequest.ImageIndex == null
                    || imageKeepRequest.ImageIndex < 0
                    || imageKeepRequest.ImageIndex > totalImagesCount)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                if (imageKeepRequest.Id == null) 
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                int idToKeep = imageKeepRequest.Id.Value;

                GroupPromotionImage? existingImage = currentImages!.FirstOrDefault(x => x.Id == idToKeep);
                GroupPromotionImageFileData? existingImageFile = currentImageFiles!.FirstOrDefault(x => x.ImageId == idToKeep);

                if (existingImage == null || existingImageFile == null) continue;

                ServiceGroupPromotionImageUpsertRequest imageUpsertRequest = new()
                {
                    ExistingImageId = idToKeep,
                    ContentType = existingImageFile.ContentType,
                    Image = existingImage.Image!,
                    FileExtension = Path.GetExtension(existingImageFile.FileName),
                    CustomFileNameWithoutExtension = null,
                };

                int imageIndex = imageKeepRequest.ImageIndex.Value;

                if (imageUpsertRequests[imageIndex] != null)
                {
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
                }

                imageUpsertRequests[imageIndex] = imageUpsertRequest;
            }
        }

        string? htmlContent = groupPromotionUpdateRequest.HtmlContent?.Trim();

        if (htmlContent != null)
        {
            OneOf<string, InvalidImageRequestResult> transformHtmlContentResult
                = TransformImagesInHtml(htmlContent, groupPromotionService.GetValidHtmlContentImageUrlReference);

            if (!transformHtmlContentResult.IsT0)
            {
                return transformHtmlContentResult.Match(
                    x => throw new UnreachableException(),
                    invalidImageRequestResult =>
                    {
                        return Results.Problem(
                            statusCode: StatusCodes.Status400BadRequest,
                            detail: _invalidImageHtmlRepresentationsErrorDetail);
                    });
            }

            htmlContent = transformHtmlContentResult.AsT0;
        }

        ServiceGroupPromotionContentUpdateRequest updateRequest = new()
        {
            Id = groupPromotionUpdateRequest.Id.Value,
            Name = groupPromotionUpdateRequest.Name,
            GroupId = groupPromotionUpdateRequest.GroupId,
            HtmlContent = htmlContent,
            StartDate = groupPromotionUpdateRequest.StartDate,
            ExpirationDate = groupPromotionUpdateRequest.ExpirationDate,
            DisplayOrder = groupPromotionUpdateRequest.DisplayOrder,
            Disabled = groupPromotionUpdateRequest.Disabled,
            Restricted = groupPromotionUpdateRequest.Restricted,
            MemberOfDefaultGroup = groupPromotionUpdateRequest.MemberOfDefaultGroup,
            DefaultGroupPriority = groupPromotionUpdateRequest.DefaultGroupPriority,
            ImageRequests = imageUpsertRequests.ToList(),
            RelatedProductIds = groupPromotionUpdateRequest.RelatedProductIds,
        };

        Console.WriteLine(JsonSerializer.Serialize(new {
            images = imageUpsertRequests.Select(x => new {
                    x.ExistingImageId,
                    x.ContentType,
                    x.FileExtension,
                    length = x.Image.Length,
                    x.CustomFileNameWithoutExtension
                }),
            htmlContent = htmlContent,
        }));

        OneOf<Success, OneOf.Types.NotFound, ValidationResult, ImageFileAlreadyExistsResult, FileDoesntExistResult, UnexpectedFailureResult> result
            = await groupPromotionService.UpdateAsync(updateRequest);

        return result.Match(
            createResult => Results.Ok(),
            notFound => Results.Problem(statusCode: StatusCodes.Status404NotFound),
            validationResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            imageFileAlreadyExistsResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            fileDoesntExistResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            unexpectedFailureResult => Results.Problem(statusCode: StatusCodes.Status500InternalServerError));
    }

    private static async Task<IResult> InsertNewPromotionGroupAsync(
        [FromForm] PromotionGroupCreateRequest createRequest,
        [FromServices] IPromotionGroupService promotionGroupService)
    {
        PromotionGroupLogo? promotionGroupLogo = null;

        IFormFile? imageFile = createRequest.LogoImage;

        if (imageFile != null)
        {
            if (imageFile.Length > _maxPromotionGroupLogoImageSize)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
            }

            Stream imageStream = imageFile.OpenReadStream();

            using MemoryStream memoryStream = new();

            await imageStream.CopyToAsync(memoryStream);

            promotionGroupLogo = new()
            {
                ContentType = imageFile.ContentType,
                Image = memoryStream.ToArray(),
            };
        }

        ServicePromotionGroupCreateRequest innerCreateRequest = new()
        {
            Name = createRequest.Name,
            Header = string.Empty,
            DisplayOrder = createRequest.DisplayOrder,
            IsDefault = false,
            Logo = promotionGroupLogo,
            ShowEmptyForLogged = false,
            ShowEmptyForNonLogged = false,
            RelatedManufacturerId = createRequest.RelatedManufacturerId,
        };

        OneOf<int, ValidationResult, UnexpectedFailureResult> createResult
             = await promotionGroupService.InsertAsync(innerCreateRequest);

        return createResult.Match(
            id => Results.Ok(id),
            validationResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            unexpectedFailureResult => Results.Problem(statusCode: StatusCodes.Status500InternalServerError));
    }

    private static async Task<IResult> UpdatePromotionGroupAsync(
        [FromForm] PromotionGroupUpdateRequest updateRequest,
        [FromServices] IPromotionGroupService promotionGroupService)
    {
        if (updateRequest.Id == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        int id = updateRequest.Id.Value;

        if (updateRequest.PreserveOldImage == true
            && updateRequest.NewLogoImage != null)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        PromotionGroupLogo? promotionGroupLogo = null;

        IFormFile? imageFile = updateRequest.NewLogoImage;

        if (imageFile != null)
        {
            if (imageFile.Length > _maxPromotionGroupLogoImageSize)
            {
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
            }

            Stream imageStream = imageFile.OpenReadStream();

            using MemoryStream memoryStream = new();

            await imageStream.CopyToAsync(memoryStream);

            promotionGroupLogo = new()
            {
                ContentType = imageFile.ContentType,
                Image = memoryStream.ToArray(),
            };
        }
        else if (updateRequest.PreserveOldImage == true)
        {
            PromotionGroup? existingPromotionGroup = await promotionGroupService.GetByIdAsync(id);

            if (existingPromotionGroup == null)
            {
                return Results.Problem(statusCode: StatusCodes.Status404NotFound);
            }

            promotionGroupLogo = new()
            {
                ContentType = existingPromotionGroup.LogoContentType!,
                Image = existingPromotionGroup.LogoImage!,
            };
        }

        ServicePromotionGroupUpdateRequest updateRequestInner = new()
        {
            Id = id,
            Name = updateRequest.Name,
            Header = string.Empty,
            DisplayOrder = updateRequest.DisplayOrder,
            IsDefault = false,
            Logo = promotionGroupLogo,
            ShowEmptyForLogged = false,
            ShowEmptyForNonLogged = false,
            RelatedManufacturerId = updateRequest.RelatedManufacturerId,
        };

        OneOf<Success, OneOf.Types.NotFound, ValidationResult, UnexpectedFailureResult> updateResult
             = await promotionGroupService.UpdateAsync(updateRequestInner);

        return updateResult.Match(
            success => Results.Ok(),
            notFound => Results.Problem(statusCode: StatusCodes.Status404NotFound),
            validationResult => Results.Problem(statusCode: StatusCodes.Status400BadRequest),
            unexpectedFailureResult => Results.Problem(statusCode: StatusCodes.Status500InternalServerError));
    }


    private static OneOf<string, InvalidImageRequestResult> TransformImagesInHtml(
        string htmlContent,
        Func<int, string> getHtmlRepresentationFromImageRequestIndex)
    {
        return ReplaceClientImageRepresentationToRequestRepresentation(htmlContent, getHtmlRepresentationFromImageRequestIndex);
    }

    private static OneOf<string, InvalidImageRequestResult> ReplaceClientImageRepresentationToRequestRepresentation(
        string input,
        Func<int, string> getHtmlRepresentationFromImageRequestIndex)
    {
        int currentlyScannedIndex = 0;

        StringBuilder stringBuilder = new();

        while (true)
        {
            int indexOfStart = input.IndexOf(_serverImageRepresentationStart, currentlyScannedIndex);

            if (indexOfStart == -1)
            {
                stringBuilder.Append(input[currentlyScannedIndex..]);

                break;
            }

            stringBuilder.Append(input, currentlyScannedIndex, indexOfStart - currentlyScannedIndex);

            int indexOfEnd = input.IndexOf(_serverImageRepresentationEnd, indexOfStart + _serverImageRepresentationStart.Length);

            if (indexOfEnd == -1)
            {
                stringBuilder.Append(input[indexOfStart..]);

                break;
            }

            string resourceData = input[(indexOfStart + _serverImageRepresentationStart.Length)..indexOfEnd];

            OneOf<int, InvalidImageRequestResult> getImageIndexResult = GetImageRequestIndexFromClientData(resourceData);

            if (getImageIndexResult.IsT1)
            {
                return getImageIndexResult.AsT1;
            }

            string replacement = getHtmlRepresentationFromImageRequestIndex(getImageIndexResult.AsT0);

            stringBuilder.Append(replacement);

            currentlyScannedIndex = indexOfEnd + _serverImageRepresentationEnd.Length;
        }

        return stringBuilder.ToString();
    }

    private static OneOf<int, InvalidImageRequestResult> GetImageRequestIndexFromClientData(string clientData)
    {
        int clientImageRequestIndexPrefixIndex = clientData.IndexOf(_serverImageIndexPrefix);

        int imageIndexStartIndex = (clientImageRequestIndexPrefixIndex + _serverImageIndexPrefix.Length);

        string imageIndexAsString = clientData[imageIndexStartIndex..];

        if (int.TryParse(imageIndexAsString, out int imageIndex))
        {
            return imageIndex;
        }

        return new InvalidImageRequestResult();
    }

    private static bool DoesUriMatchOriginWithRequest(Uri uri, HttpRequest? httpRequest)
    {
        if (httpRequest is null) return false;

        return string.Equals(uri.Host, httpRequest.Host.Host, StringComparison.OrdinalIgnoreCase);
    }
}
