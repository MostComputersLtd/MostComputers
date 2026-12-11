using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Spreadsheet;
using Microsoft.AspNetCore.Components.Endpoints;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MOSTComputers.Models.Common;
using MOSTComputers.Models.Product.Models;
using MOSTComputers.Models.Product.Models.ProductImages;
using MOSTComputers.Models.Product.Models.Promotions;
using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Services.Currencies.Contracts;
using MOSTComputers.Services.Currencies.Models;
using MOSTComputers.Services.PDF.Models.HomeOffers;
using MOSTComputers.Services.PDF.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Models.Requests.Product;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductImages.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductProperties.Contacts;
using MOSTComputers.Services.ProductRegister.Services.Products.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.Services.SearchStringOrigin.Models;
using MOSTComputers.Services.SearchStringOrigin.Services.Contracts;
using MOSTComputers.UI.Web.Common.Primitives;
using MOSTComputers.UI.Web.Blazor.Endpoints;
using MOSTComputers.UI.Web.Blazor.Endpoints.Html;
using MOSTComputers.UI.Web.Blazor.Endpoints.Images;
using MOSTComputers.UI.Web.Blazor.Utils;
using OneOf;
using static MOSTComputers.UI.Web.Blazor.Components.Pages.Home;
using static MOSTComputers.UI.Web.Common.Utils.UrlUtils;
using static MOSTComputers.Utils.Files.FilePathUtils;

namespace MOSTComputers.UI.Web.Blazor.Components.Home;

public static class HomePageComponentEndpoints
{
    public sealed class ProductSearchData
    {
        public string? SearchData { get; set; }
        public int? CategoryId { get; set; }
        public int? ManufacturerId { get; set; }
        public HomeProductStatusSearchOptions? ProductStatusSearchOptions { get; set; } = null;
        public PromotionSearchOptions? PromotionSearchOptions { get; set; } = null;
        public Currency? Currency { get; set; } = null;
        public int? MaxSearchResults { get; set; } = null;
    } 

    private sealed class ProductOrderSummariesRequest
    {
        public List<ProductOrderSummaryRequest>? ProductQuantities { get; set; }
        public Currency? Currency { get; set; } = null;
        public bool ShowEntireTable { get; set; } = false;
    }

    private sealed class ProductOrderSummaryRequest
    {
        public int Id { get; init; }
        public int Quantity { get; init; }
    }

    private sealed class ManufacturerSearchResponse
    {
        public int? id { get; set; }
        public string? displayName { get; set; }
    }

    private sealed class HomeOfferPdfRequest
    {
        public string? OfferNumber { get; init; }
        public string? AdditionalInfo { get; init; }
        public List<HomeOfferPdfRequestItem> Items { get; init; } = [];
    }

    private sealed class HomeOfferExcelRequest
    {
        public string? OfferNumber { get; init; }
        public string? AdditionalInfo { get; init; }
        public List<HomeOfferPdfRequestItem> Items { get; init; } = [];
    }

    private sealed class HomeOfferPdfRequestItem
    {
        public required int Id { get; init; }
        public required int Quantity { get; init; }
        public required decimal PricePerItemEur { get; init; }
    }

    internal const string EndpointGroupRoute = EndpointRoutingCommonElements.ApiEndpointPathPrefix + "components/" + "home";

    private const int _maxProductsSearchCount = 2000;
    private const int _maxProductOrderSummariesCount = 2000;

    public static IEndpointConventionBuilder MapProductDataComponentEndpoints(
        this IEndpointRouteBuilder endpoints,
        RazorComponentsEndpointConventionBuilder razorEndpointBuilder)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupRoute);

        endpointGroup.MapGet("/search/manufacturers/{categoryId:int?}", GetManufacturersForCategoryAsync);

        endpointGroup.MapGet("/productXmlDataPopup/{productId:int}", GetProductXmlPopupDataAsync);
        // endpointGroup.MapGet("/productDataPopup/{productId:int}", GetProductDataPopupAsync);
        endpointGroup.MapGet("/productDataPopup/{productId:int}", NEW__GetProductDataPopupAsync);
        endpointGroup.MapGet("/productGroupPromotionPopup/{promotionGroupId:int}", GetProductGroupPromotionPopupAsync);
        endpointGroup.MapGet("/productSearchStringPopup/{productId:int}", GetProductSearchStringPartsPopupAsync);

        endpointGroup.MapPost("/search", GetProductTableForSearchedProductsAsync);
        endpointGroup.MapPost("/orderSummary", GetOrderSummaryForProductsAsync);

        ConfigureHomeOfferPageEndpoint(razorEndpointBuilder);

        endpointGroup.MapPost("/offer/pdf", GetPdfFromHomeOfferPageDataAsync);
        endpointGroup.MapPost("/offer/excel", GetExcelFromHomeOfferPageDataAsync);

        return endpointGroup;
    }

    private static async Task<IResult> GetProductTableForSearchedProductsAsync(
        HttpContext httpContext,
        [FromBody] ProductSearchData productSearchData,
        [FromServices] IProductService productService,
        [FromServices] IProductSearchService productSearchService,
        [FromServices] IProductImageFileService productImageFileService,
        [FromServices] IPromotionService promotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        [FromServices] IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService,
        [FromServices] ICurrencyConversionService currencyConversionService)
    {
        List<ProductDisplayData> productDisplayDatas = await SearchProductsAsync(
            productService, productSearchService, productSearchData);

        Currency currency = productSearchData.Currency ?? Currency.EUR;

        Currency? secondaryCurrency = null;

        if (currency == Currency.EUR)
        {
            secondaryCurrency = Currency.BGN;
        }

        await GetProductDisplayDataRelatedDataAsync(
            productImageFileService,
            promotionService,
            groupPromotionProductBindingsService,
            groupPromotionService,
            groupPromotionImageFileDataService,
            manufacturerToPromotionGroupRelationService,
            currencyConversionService,
            productDisplayDatas,
            currency,
            secondaryCurrency);

        return new RazorComponentResult<ProductDatasTable>(new
        {
            ProductDisplayDatas = productDisplayDatas,
            ShowImages = false
        });
    }

    private static async Task<List<ProductDisplayData>> SearchProductsAsync(
        IProductService productService,
        IProductSearchService productSearchService,
        ProductSearchData productSearchData)
    {
        int selectedResultCount = Math.Min(productSearchData.MaxSearchResults ?? int.MaxValue, _maxProductsSearchCount);
        int? finalResultCount = selectedResultCount;

        bool orderProductsFromSecondCategoryUp = productSearchData.CategoryId == null
            && productSearchData.ManufacturerId == null
            && string.IsNullOrWhiteSpace(productSearchData.SearchData);

        if (orderProductsFromSecondCategoryUp)
        {
            finalResultCount = null;
        }

        List<MOSTComputers.Models.Product.Models.Product> products = new();

        if (int.TryParse(productSearchData.SearchData, out int productId))
        {
            MOSTComputers.Models.Product.Models.Product? product = await productService.GetByIdAsync(productId);

            if (product is not null && product.PlShow != 2 && product.Status != ProductStatus.Unavailable)
            {
                products.Add(product);
            }
        }

        ProductStatusSearchOptions productStatusSearchOptions = productSearchData.ProductStatusSearchOptions switch
        {
            HomeProductStatusSearchOptions.Available => ProductStatusSearchOptions.Available,
            HomeProductStatusSearchOptions.Call => ProductStatusSearchOptions.Call,
            HomeProductStatusSearchOptions.AvailableAndCall => ProductStatusSearchOptions.AvailableAndCall,
            _ => ProductStatusSearchOptions.AvailableAndCall
        };

        if (products.Count <= 0)
        {
            ProductSearchRequest productSearchRequest = new()
            {
                OnlyVisibleByEndUsers = true,
                UserInputString = productSearchData.SearchData,
                CategoryId = productSearchData.CategoryId,
                ManufacturerId = productSearchData.ManufacturerId,
                ProductStatus = productStatusSearchOptions,
                PromotionSearchOptions = productSearchData.PromotionSearchOptions,
                MaxResultCount = finalResultCount,
            };

            List<MOSTComputers.Models.Product.Models.Product> searchedProducts
                = await productSearchService.SearchProductsAsync(productSearchRequest);

           products.AddRange(searchedProducts);
        }

        if (orderProductsFromSecondCategoryUp)
        {
            SortProductsFromSecondCategoryUp(products);
        }

        int productsToDisplayCount = Math.Min(selectedResultCount, products.Count);

        products = products[..productsToDisplayCount];

        List<ProductDisplayData> productDisplayDatas = [];

        foreach (MOSTComputers.Models.Product.Models.Product product in products)
        {
            ProductDisplayData productData = new()
            {
                Product = product,
            };

            productDisplayDatas.Add(productData);
        }

        return productDisplayDatas;
    }

    private static async Task<IResult> GetOrderSummaryForProductsAsync(
        HttpContext httpContext,
        [FromBody] ProductOrderSummariesRequest request,
        [FromServices] IProductService productService,
        [FromServices] IProductImageFileService productImageFileService,
        [FromServices] IPromotionService promotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        [FromServices] IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService,
        [FromServices] ICurrencyConversionService currencyConversionService)
    {
        List<ProductOrderSummaryRequest>? productQuantities = request.ProductQuantities;

        if (productQuantities == null
            || productQuantities.Count > _maxProductOrderSummariesCount)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest);
        }

        List<int> productIds = [];

        foreach (ProductOrderSummaryRequest productQuantity in productQuantities)
        {
            productIds.Add(productQuantity.Id);
        }

        List<MOSTComputers.Models.Product.Models.Product> products = await productService.GetByIdsAsync(productIds);

        List<ProductDisplayData> productDisplayDatas = [];

        List<MOSTComputers.Models.Product.Models.Product> unavailableProducts = [];

        foreach (MOSTComputers.Models.Product.Models.Product product in products)
        {
            if (product.PlShow == 2 || product.Status == ProductStatus.Unavailable)
            {
                unavailableProducts.Add(product);

                continue;
            }

            ProductDisplayData productData = new()
            {
                Product = product,
                IsExternalOrderSummaryItem = true,
            };

            productDisplayDatas.Add(productData);
        }

        Currency currency = request.Currency ?? Currency.EUR;

        Currency? secondaryCurrency = null;

        if (currency == Currency.EUR)
        {
            secondaryCurrency = Currency.BGN;
        }

        await GetProductDisplayDataRelatedDataAsync(
            productImageFileService,
            promotionService,
            groupPromotionProductBindingsService,
            groupPromotionService,
            groupPromotionImageFileDataService,
            manufacturerToPromotionGroupRelationService,
            currencyConversionService,
            productDisplayDatas,
            currency,
            secondaryCurrency);

        if (request.ShowEntireTable)
        {
            return new RazorComponentResult<ProductDatasTable>(new
            {
                ProductDisplayDatas = productDisplayDatas,
                UnavailableProducts = unavailableProducts,
                ShowImages = false
            });
        }

        return new RazorComponentResult<ProductDatasTableItems>(new
        {
            ProductDisplayDatas = productDisplayDatas,
            UnavailableProducts = unavailableProducts,
            ShowImages = false
        });
    }

    private static async Task GetProductDisplayDataRelatedDataAsync(
        IProductImageFileService productImageFileService,
        IPromotionService promotionService,
        IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        IGroupPromotionService groupPromotionService,
        IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService,
        ICurrencyConversionService currencyConversionService,
        List<ProductDisplayData> productDisplayDatas,
        Currency currency,
        Currency? secondaryCurrency)
    {
        await AddCurrenciesToProductDataAsync(currencyConversionService, productDisplayDatas, currency, secondaryCurrency);

        await AddActivePromotionsToProductDataAsync(promotionService, productDisplayDatas);

        await AddImageUrlsToProductDataAsync(
            productImageFileService,
            groupPromotionProductBindingsService,
            groupPromotionService,
            groupPromotionImageFileDataService,
            productDisplayDatas);

        await AddManufacturerGroupPromotionIdToProductDataAsync(manufacturerToPromotionGroupRelationService, productDisplayDatas);
    }

    private static async Task AddCurrenciesToProductDataAsync(
        ICurrencyConversionService currencyConversionService,
        List<ProductDisplayData> productDisplayDatas,
        Currency currency,
        Currency? secondaryCurrency = null)
    {
        Dictionary<ProductDisplayData, ChangeCurrencyRequest> currencyChangeRequests = productDisplayDatas
            .Where(productData => productData.Product.Price.HasValue && productData.Product.Currency.HasValue)
            .ToDictionary(product => product, productData =>
            {
                return new ChangeCurrencyRequest()
                {
                    Value = productData.Product.Price!.Value,
                    CurrentCurrency = productData.Product.Currency!.Value,
                    NewCurrency = currency
                };
            });

        Dictionary<ProductDisplayData, ChangeCurrencyRequest>? secondaryChangeRequests = null;

        if (secondaryCurrency is not null)
        {
            secondaryChangeRequests = productDisplayDatas
                .Where(productData => productData.Product.Price.HasValue && productData.Product.Currency.HasValue)
                .ToDictionary(product => product, productData =>
                {
                    return new ChangeCurrencyRequest()
                    {
                        Value = productData.Product.Price!.Value,
                        CurrentCurrency = productData.Product.Currency!.Value,
                        NewCurrency = secondaryCurrency.Value,
                    };
                });
        }

        Dictionary<ChangeCurrencyRequest, OneOf<decimal, OneOf.Types.NotFound>> currencyChangeResults
            = await currencyConversionService.ChangeCurrenciesAsync(currencyChangeRequests.Values.ToList());

        Dictionary<ChangeCurrencyRequest, OneOf<decimal, OneOf.Types.NotFound>>? secondaryCurrencyChangeResults = null;

        if (secondaryChangeRequests is not null)
        {
            secondaryCurrencyChangeResults = await currencyConversionService.ChangeCurrenciesAsync(secondaryChangeRequests.Values.ToList());
        }

        IEnumerable<int> productIds = productDisplayDatas.Select(x => x.Product.Id);

        foreach (ProductDisplayData productDisplayData in productDisplayDatas)
        {
            decimal? displayPrice = null;
            decimal? secondaryDisplayPrice = null;

            if (productDisplayData.Product.Price is not null && productDisplayData.Product.Currency is not null)
            {
                OneOf<decimal, OneOf.Types.NotFound>? getPriceResult = currencyChangeResults.TryGetValue(
                    currencyChangeRequests[productDisplayData], out OneOf<decimal, OneOf.Types.NotFound> result)
                        ? result
                        : null;

                if (getPriceResult is not null && getPriceResult.Value.IsT0)
                {
                    displayPrice = getPriceResult.Value.AsT0;
                }

                if (secondaryChangeRequests is not null && secondaryCurrencyChangeResults is not null)
                {
                    OneOf<decimal, OneOf.Types.NotFound>? getSecondaryPriceResult = secondaryCurrencyChangeResults.TryGetValue(
                        secondaryChangeRequests[productDisplayData], out OneOf<decimal, OneOf.Types.NotFound> secondaryResult)
                            ? secondaryResult
                            : null;

                    if (getSecondaryPriceResult is not null && getSecondaryPriceResult.Value.IsT0)
                    {
                        secondaryDisplayPrice = getSecondaryPriceResult.Value.AsT0;
                    }
                }
            }

            if (displayPrice is not null)
            {
                productDisplayData.DisplayPrice = new() { Price = displayPrice.Value, Currency = currency };
            }

            if (secondaryDisplayPrice is not null)
            {
                productDisplayData.SecondaryDisplayPrice = new() { Price = secondaryDisplayPrice.Value, Currency = secondaryCurrency!.Value };
            }
        }
    }

    private static async Task AddActivePromotionsToProductDataAsync(
        IPromotionService promotionService,
        List<ProductDisplayData> productDisplayDatas)
    {
        IEnumerable<int> productIds = productDisplayDatas.Select(x => x.Product.Id);

        List<IGrouping<int?, Promotion>> promotions = await promotionService.GetAllActiveForSelectionOfProductsAsync(productIds);

        foreach (ProductDisplayData productDisplayData in productDisplayDatas)
        {
            List<Promotion>? activePromotions = promotions
                .FirstOrDefault(x => x.Key == productDisplayData.Product.Id)?
                .Where(x =>
                {
                    if (x.Id != productDisplayData.Product.PromotionPid && x.Id != productDisplayData.Product.PromotionRid) return false;

                    return (x.StartDate is null || x.StartDate <= DateTime.Now)
                        && (x.ExpirationDate is null || x.ExpirationDate >= DateTime.Now);
                })
                .ToList();

            productDisplayData.Promotions = activePromotions;
        }
    }

    private static async Task AddImageUrlsToProductDataAsync(
        IProductImageFileService productImageFileService,
        IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        IGroupPromotionService groupPromotionService,
        IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        List<ProductDisplayData> productDisplayDatas)
    {
        IEnumerable<int> productIds = productDisplayDatas.Select(x => x.Product.Id);

        List<IGrouping<int, ProductImageFileData>> imageFiles = await productImageFileService.GetAllInProductsAsync(productIds);

        Dictionary<int, List<int>> groupPromotionIds = await groupPromotionProductBindingsService.GetAllPromotionIdsBoundToProductsAsync(productIds);

        List<int> groupPromotionContentIds = [];

        foreach (KeyValuePair<int, List<int>> groupPromotionIdKvp in groupPromotionIds)
        {
            groupPromotionContentIds.AddRange(groupPromotionIdKvp.Value);
        }

        List<GroupPromotionContent> groupPromotionContents = await groupPromotionService.GetByIdsAsync(groupPromotionContentIds);

        List<IGrouping<int, GroupPromotionImageFileData>> promotionImageFiles
            = await groupPromotionImageFileDataService.GetAllInPromotionsAsync(groupPromotionContentIds);

        foreach (KeyValuePair<int, List<int>> groupPromotionIdKvp in groupPromotionIds)
        {
            ProductDisplayData productData = productDisplayDatas.First(x => x.Product.Id == groupPromotionIdKvp.Key);

            foreach (int contentId in groupPromotionIdKvp.Value)
            {
                GroupPromotionContent content = groupPromotionContents.First(x => x.Id == contentId);

                IGrouping<int, GroupPromotionImageFileData>? contentImageFiles
                    = promotionImageFiles.FirstOrDefault(x => x.Key == contentId);

                GroupPromotionImageFileData? firstImageFile = contentImageFiles?.FirstOrDefault();

                if (firstImageFile != null)
                {
                    productData.ImageUrls ??= new();
                    productData.Images ??= new();

                    string imageFileUrl = UrlUtils.JoinUrlPath(GroupPromotionImageFileEndpoints.EndpointGroupRoute, firstImageFile.Id.ToString());

                    string imageUrl = '/' + imageFileUrl;

                    ImageData imageData = new()
                    {
                        ImageUrl = imageUrl,
                        PromotionId = content.Id,
                    };

                    productData.ImageUrls.Add(imageUrl);
                    productData.Images.Add(imageData);
                }
            }
        }

        foreach (IGrouping<int, ProductImageFileData> imageFilesForProduct in imageFiles)
        {
            ProductDisplayData productData = productDisplayDatas.First(x => x.Product.Id == imageFilesForProduct.Key);

            productData.ImageUrls ??= new();
            productData.Images ??= new();

            foreach (ProductImageFileData imageFile in imageFilesForProduct)
            {
                if (string.IsNullOrWhiteSpace(imageFile.FileName)) continue;

                string imageFileUrl = UrlUtils.JoinUrlPath(ProductImageFileDataEndpoints.EndpointGroupRoute, imageFile.FileName);

                string imageUrl = '/' + imageFileUrl;

                ImageData imageData = new()
                {
                    ImageUrl = imageUrl,
                };

                productData.ImageUrls.Add(imageUrl);
                productData.Images.Add(imageData);
            }
        }
    }

    private static async Task AddManufacturerGroupPromotionIdToProductDataAsync(
        IManufacturerToPromotionGroupRelationService manufacturerToPromotionGroupRelationService,
        List<ProductDisplayData> productDisplayDatas)
    {
        List<ManufacturerToPromotionGroupRelation> relations =
            await manufacturerToPromotionGroupRelationService.GetAllAsync();

        Dictionary<int, int> manufacturerPromotionGroupIds = relations
            .ToDictionary(x => x.ManufacturerId, x => x.PromotionGroupId);

        foreach (ProductDisplayData productDisplayData in productDisplayDatas)
        {
            if (productDisplayData.Product.ManufacturerId is null) continue;

            int manufacturerId = productDisplayData.Product.ManufacturerId.Value;

            if (!manufacturerPromotionGroupIds.TryGetValue(manufacturerId, out int promotionGroupId)) continue;

            productDisplayData.ManufacturerPromotionGroupId = promotionGroupId;
        }
    }

    private static async Task<IResult> GetManufacturersForCategoryAsync(
        [FromServices] IManufacturerService manufacturerService,
        [FromServices] IProductSearchService productSearchService,
        [FromRoute] int? categoryId)
    {
        List<Manufacturer> manufacturers;

        if (categoryId.HasValue)
        {
            ProductSearchRequest productSearchRequest = new()
            {
                OnlyVisibleByEndUsers = true,
                CategoryId = categoryId.Value,
                ProductStatus = ProductStatusSearchOptions.AvailableAndCall,
            };

            List<MOSTComputers.Models.Product.Models.Product> visibleProductsInCategory
                = await productSearchService.SearchProductsAsync(productSearchRequest);

            List<Manufacturer> manufacturersInProducts = new();

            foreach (MOSTComputers.Models.Product.Models.Product product in visibleProductsInCategory)
            {
                if (product.Manufacturer is null || manufacturersInProducts.Any(x => x.Id == product.Manufacturer.Id)) continue;

                manufacturersInProducts.Add(product.Manufacturer);
            }

            manufacturers = manufacturersInProducts;
        }
        else
        {
            manufacturers =  await manufacturerService.GetAllAsync();
        }

        IEnumerable<ManufacturerSearchResponse> manufacturerSearchResponses = manufacturers
            .Select(x => new ManufacturerSearchResponse()
            {
                id = x.Id,
                displayName = x.RealCompanyName,
            });

        JsonResult result = new(manufacturerSearchResponses)
        {
            StatusCode = 200
        };

        return Results.Json(manufacturerSearchResponses, statusCode: 200, contentType: "application/json");
    }

    private static async Task<IResult> GetProductXmlPopupDataAsync(
        [FromServices] IProductService productService,
        int productId)
    {
        MOSTComputers.Models.Product.Models.Product? product = await productService.GetByIdAsync(productId);

        if (product == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        return new RazorComponentResult<ProductXmlDataPopup>(new
        {
            ProductXmlPopupData = new ProductXmlPopupData()
            {
                IsVisible = true,
                Product = product,
            }
        });
    }

    private static async Task<IResult> GetProductDataPopupAsync(
        HttpContext httpContext,
        [FromServices] IProductService productService,
        [FromServices] IProductCharacteristicService productCharacteristicService,
        [FromServices] IProductPropertyService productPropertyService,
        [FromServices] IProductImageFileService productImageFileService,
        [FromServices] IPromotionService promotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        [FromServices] ISearchStringOriginService searchStringOriginService,
        [FromServices] ICurrencyConversionService currencyConversionService,
        [FromServices] ICurrencyVATService currencyVATService,
        int productId)
    {
        MOSTComputers.Models.Product.Models.Product? product = await productService.GetByIdAsync(productId);

        if (product == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        } 

        List<Product.ProductData.ProductPropertyDisplayData> propertiesInData
            = await GetProductPropertiesFromProductDataAsync(productId, product.CategoryId, productCharacteristicService, productPropertyService);

        List<Product.ProductData.ProductImageDisplayData> productImagesInData = new();

        List<ProductImageFileData> productImageFileNameInfos = await productImageFileService.GetAllInProductAsync(product.Id);

        foreach (ProductImageFileData imageFileNameInfo in productImageFileNameInfos)
        {
            if (imageFileNameInfo.FileName is null) continue;

            Product.ProductData.ProductImageDisplayData productImageDisplayData = new()
            {
                ImageSrc = $"/api/images/imageFileData/{imageFileNameInfo.FileName}",
            };

            productImagesInData.Add(productImageDisplayData);
        }

        List<int> groupPromotionIds = await groupPromotionProductBindingsService.GetAllPromotionIdsBoundToProductAsync(productId);

        List<Product.ProductData.ProductRelatedGroupPromotionDisplayData> productRelatedGroupPromotions = new();

        if (groupPromotionIds.Count > 0)
        {
            List<GroupPromotionContent> groupPromotionContents = await groupPromotionService.GetByIdsAsync(groupPromotionIds);

            List<IGrouping<int, GroupPromotionImageFileData>> promotionImageFiles
                = await groupPromotionImageFileDataService.GetAllInPromotionsAsync(groupPromotionIds);

            for (int i = 0; i < groupPromotionContents.Count; i++)
            {
                GroupPromotionContent groupPromotionContent = groupPromotionContents[i];

                IGrouping<int, GroupPromotionImageFileData>? imageFilesForPromotion = promotionImageFiles.Find(x => x.Key == groupPromotionContent.Id);

                string? htmlContent = groupPromotionContent.HtmlContent;

                if (string.IsNullOrEmpty(htmlContent)) continue;

                string? modifiedPromotionHtmlContent = groupPromotionService.ChangeLegacyUrlsToNewOnes(
                    groupPromotionContent.HtmlContent,
                    imageFilesForPromotion,
                    promotionImageFile =>
                    {
                        string imageUrl = CombinePathsWithSeparator(
                            '/', GroupPromotionImageFileEndpoints.EndpointGroupRoute, promotionImageFile.Id.ToString());

                        return QueryHelpers.AddQueryString(imageUrl, "v", promotionImageFile.Version.ToString());
                    });

                if (string.IsNullOrEmpty(modifiedPromotionHtmlContent)) continue;

                string promotionHtmlUrl = '/' + CombinePathsWithSeparator(
                    '/', GroupPromotionHtmlEndpoints.EndpointGroupRoute, groupPromotionContent.Id.ToString());

                Product.ProductData.ProductRelatedGroupPromotionDisplayData productPromotionDisplayData = new()
                {
                    PromotionId = groupPromotionContent.Id,
                    HtmlContent = modifiedPromotionHtmlContent,
                    HtmlContentUrl = promotionHtmlUrl,
                };

                productRelatedGroupPromotions.Add(productPromotionDisplayData);
            }
        }

        List<MOSTComputers.Models.Product.Models.Promotions.Promotion> promotions
            = await promotionService.GetAllActiveForProductAsync(product.Id);

        List<MOSTComputers.Models.Product.Models.Promotions.Promotion> productPromotions = promotions.Where(x =>
        {
            if (x.Id != product.PromotionPid && x.Id != product.PromotionRid) return false;

            return (x.StartDate is null || x.StartDate <= DateTime.Now)
                && (x.ExpirationDate is null || x.ExpirationDate >= DateTime.Now);
        })
            .ToList();

        List<SearchStringPartOriginData>? productSearchStringParts = await searchStringOriginService.GetSearchStringPartsAndDataAboutTheirOriginAsync(
            product.SearchString, product.CategoryId);

        Product.ProductData.ProductPriceData? productPriceData = await GetProductPriceDataAsync(
            currencyConversionService, currencyVATService, product);

        HttpRequest httpRequest = httpContext.Request;

        string baseUrl = $"{httpRequest.Scheme}://{httpRequest.Host}{httpRequest.PathBase}/";

        return new RazorComponentResult<ProductDataPopup>(new
        {
            ProductDataPopupData = new ProductDataPopupData()
            {
                IsVisible = true,
                Product = product,
                BaseProductPagePath = baseUrl,
                ProductDataPopupPriceData = productPriceData,
                ProductProperties = propertiesInData,
                ProductImages = productImagesInData,
                ProductRelatedGroupPromotions = productRelatedGroupPromotions,
                Promotions = productPromotions,
                ProductSearchStringParts = productSearchStringParts,
            }
        });
    }

    private static async Task<IResult> NEW__GetProductDataPopupAsync(
        [FromServices] IProductService productService,
        [FromServices] IProductCharacteristicService productCharacteristicService,
        [FromServices] IProductPropertyCrudService productPropertyService,
        [FromServices] IProductImageFileService productImageFileService,
        [FromServices] IPromotionService promotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        [FromServices] ISearchStringOriginService searchStringOriginService,
        [FromServices] ICurrencyConversionService currencyConversionService,
        [FromServices] ICurrencyVATService currencyVATService,
        [FromServices] Common.Product.ProductDataService productDataService,
        int productId)
    {
        Common.Product.ProductDataService.Dependencies dependancies = GetProductDataPopupDependancies(productId);

        Common.Product.ProductData.ItemData? productData = await productDataService.GetDefaultProductDataAsync(
            productService,
            productCharacteristicService,
            productPropertyService,
            productImageFileService,
            promotionService,
            groupPromotionProductBindingsService,
            groupPromotionService,
            groupPromotionImageFileDataService,
            searchStringOriginService,
            currencyConversionService,
            currencyVATService,
            dependancies);

        return new RazorComponentResult<Common.Product.ProductDataPopup>(new
        {
            IsVisible = true,
            MarginOptions = new Common.Primitives.Popup.MarginOptions() { Left = "3vw", Top = "3vh", Right = "3vw", Bottom = "3vh" },
            ProductData = productData,
        });
    }

    public static Common.Product.ProductDataService.Dependencies GetProductDataPopupDependancies(int productId)
    {
        return new()
        {
            ProductId = productId,
            ProductPageUrl = $"/product/productData/{productId}",
            ProductXmlDataUrl = $"/api/product/xml/id={productId}",
            ShowProductIdData = false,

            GetInfoPromotionPictureUrl = (product) =>
            {
                if (product.AlertExpireDate is not null && product.AlertExpireDate < DateTime.Now) return null;

                int? promotionPictureId = product.AlertPictureId;

                if (promotionPictureId is null || promotionPictureId <= 0)
                {
                    promotionPictureId = product.PromotionPictureId;
                }

                if (promotionPictureId is null || promotionPictureId <= 0)
                {
                    return null;
                }

                return PromotionPictureSource.GetPromotionPictureSource(promotionPictureId);
            },

            GetProductImageUrl = (productImageData) =>
            {
                string imageUrl = JoinUrlPath(ProductImageFileDataEndpoints.EndpointGroupRoute, productImageData.FileName);

                return '/' + imageUrl;
            },

            GetGroupPromotionImageUrl = (promotionImageFile) =>
            {
                string imageUrl = JoinUrlPath(GroupPromotionImageFileEndpoints.EndpointGroupRoute, promotionImageFile.Id.ToString());

                imageUrl = QueryHelpers.AddQueryString(imageUrl, "v", promotionImageFile.Version.ToString());

                return '/' + imageUrl;
            },

            GetGroupPromotionHtmlUrl = (groupPromotionContent) =>
            {
                string groupPromotionHtmlUrl = JoinUrlPath(GroupPromotionHtmlEndpoints.EndpointGroupRoute, groupPromotionContent.Id.ToString());

                return '/' + groupPromotionHtmlUrl;
            }
        };
    }

    private static async Task<List<Product.ProductData.ProductPropertyDisplayData>> GetProductPropertiesFromProductDataAsync(
        int productId,
        int? productCategoryId,
        IProductCharacteristicService productCharacteristicService,
        IProductPropertyService productPropertyService)
    {
        List<int> relatedCategoryIds = [-1];

        if (productCategoryId is not null)
        {
            relatedCategoryIds.Add(productCategoryId.Value);
        }

        IEnumerable<ProductCharacteristicType> productCharacteristicTypes = [
            ProductCharacteristicType.ProductCharacteristic,
            ProductCharacteristicType.Link
        ];

        List<ProductCharacteristic> productCharacteristics = await productCharacteristicService.GetAllByCategoryIdsAndTypesAsync(
            relatedCategoryIds, productCharacteristicTypes, true);

        List<ProductProperty> productProperties = await productPropertyService.GetAllInProductAsync(productId);

        List<Product.ProductData.ProductPropertyDisplayData> propertiesInData = new();

        foreach (ProductProperty property in productProperties)
        {
            ProductCharacteristic? productCharacteristic = productCharacteristics
                .FirstOrDefault(characteristic => characteristic.Id == property.ProductCharacteristicId);

            if (productCharacteristic == null) continue;

            Product.ProductData.ProductPropertyDisplayData mappedProperty = new()
            {
                ProductCharacteristic = new()
                {
                    Id = productCharacteristic.Id,
                    CategoryId = productCharacteristic.CategoryId,
                    Active = productCharacteristic.Active,
                    KWPrCh = productCharacteristic.KWPrCh
                },
                Name = property.Characteristic,
                Value = property.Value,
                DisplayOrder = property.DisplayOrder
            };

            propertiesInData.Add(mappedProperty);
        }

        return propertiesInData;
    }

    private static async Task<Product.ProductData.ProductPriceData?> GetProductPriceDataAsync(
        ICurrencyConversionService currencyConversionService,
        ICurrencyVATService currencyVATService,
        MOSTComputers.Models.Product.Models.Product product)
    {
        Product.ProductData.DisplayPrice? displayPrice = null;
        Product.ProductData.DisplayPrice? secondaryDisplayPrice = null;

       if (product.Price is not null && product.Currency is not null)
        {
            OneOf<decimal, OneOf.Types.NotFound> getPriceInEurResult = await currencyConversionService.ChangeCurrencyAsync(
                product.Price.Value, product.Currency.Value, Currency.EUR);

            OneOf<decimal, OneOf.Types.NotFound> getPriceInBgnResult = await currencyConversionService.ChangeCurrencyAsync(
                product.Price.Value, product.Currency.Value, Currency.BGN);

            if (getPriceInEurResult.IsT0)
            {
                decimal priceInEur = currencyVATService.AddVATToPriceUsingDefaultRate(getPriceInEurResult.AsT0, 1);

                displayPrice = new()
                {
                    Amount = priceInEur,
                    Currency = Currency.EUR,
                };
            }

            if (getPriceInBgnResult.IsT0)
            {
                decimal priceInBgn = currencyVATService.AddVATToPriceUsingDefaultRate(getPriceInBgnResult.AsT0, 1);

                secondaryDisplayPrice = new()
                {
                    Amount = priceInBgn,
                    Currency = Currency.BGN,
                };
            }
        }

        if (displayPrice is null) return null;

        return new()
        {
            DisplayPrice = displayPrice.Value,
            SecondaryDisplayPrice = secondaryDisplayPrice,
        };
    }

    private static async Task<IResult> GetProductGroupPromotionPopupAsync(
        [FromServices] IProductService productService,
        [FromServices] IGroupPromotionService groupPromotionService,
        [FromRoute] int promotionGroupId,
        [FromQuery] int productId)
    {
        MOSTComputers.Models.Product.Models.Product? product = await productService.GetByIdAsync(productId);

        if (product == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        List<GroupPromotionContent> promotions = await groupPromotionService.GetAllActiveInGroupAsync(promotionGroupId);

        DateTime now = DateTime.Now;

        bool anyNotExpiredPromotions = promotions.Any(x =>
        {
            return (x.StartDate == null || x.StartDate <= now)
                && (x.ExpirationDate == null || x.ExpirationDate >= DateTime.Now);
        });

        return new RazorComponentResult<PromotionGroupImagesPopup>(new
        {
            PromotionGroupPromotionPopupData = new PromotionGroupImagesPopupData()
            {
                IsVisible = true,
                Product = product,
                PromotionGroupIdToDisplay = anyNotExpiredPromotions ? promotionGroupId : null,
            }
        });
    }

    private static async Task<IResult> GetProductSearchStringPartsPopupAsync(
        [FromServices] IProductService productService,
        [FromServices] ISearchStringOriginService searchStringOriginService,
        [FromRoute] int productId)
    {
        MOSTComputers.Models.Product.Models.Product? product = await productService.GetByIdAsync(productId);

        if (product == null)
        {
            return Results.Problem(statusCode: StatusCodes.Status404NotFound);
        }

        List<SearchStringPartOriginData>? searchStringParts
            = await searchStringOriginService.GetSearchStringPartsAndDataAboutTheirOriginAsync(
            product.SearchString, product.CategoryId);

        return new RazorComponentResult<ProductSearchStringPartsPopup>(new
        {
            ProductSearchStringPartsPopupData = new ProductSearchStringPartsPopupData()
            {
                IsVisible = true,
                Product = product,
                SearchStringOriginDataList = searchStringParts ?? new()
            },
            PopupMarginOptions = new Popup.MarginOptions() { Left = "15vw", Top = "15vh", Right = "15vw", Bottom = "15vh" }
        });
    }

    public static RazorComponentsEndpointConventionBuilder ConfigureHomeOfferPageEndpoint(
        this RazorComponentsEndpointConventionBuilder builder)
    {
        builder.Add(endpointBuilder =>
        {
            bool isHomeOfferPage = false;

            foreach (object metadata in endpointBuilder.Metadata)
            {
                if (metadata is ComponentTypeMetadata componentTypeMetadata
                    && componentTypeMetadata.Type == typeof(HomeOffer))
                {
                    isHomeOfferPage = true;
                    break;
                }
            }

            if (!isHomeOfferPage)
            {
                return;
            }

            RequestDelegate originalRequestDelegate = endpointBuilder.RequestDelegate!;

            endpointBuilder.RequestDelegate = async context =>
            {
                if (HttpMethods.IsPost(context.Request.Method))
                {
                    IFormCollection form = await context.Request.ReadFormAsync();

                    context.Items[HomeOffer.OfferItemsKey] = form["payload"].ToString();

                    string originalMethod = context.Request.Method;

                    context.Request.Method = HttpMethods.Get;

                    try
                    {
                        await originalRequestDelegate(context);
                    }
                    finally
                    {
                        context.Request.Method = originalMethod;
                    }
                }
                else
                {
                    await originalRequestDelegate(context);
                }
            };
        });

        return builder;
    } 

    private static async Task<IResult> GetPdfFromHomeOfferPageDataAsync(
        HttpContext httpContext,
        [FromBody] HomeOfferPdfRequest request,
        [FromServices] IProductService productService,
        [FromServices] ICurrencyVATPercentageProvider currencyVATPercentageProvider,
        [FromServices] ICurrencyVATService currencyVATService,
        [FromServices] IPdfHomeOfferFileGeneratorService pdfHomeOfferFileGeneratorService)
    {
        List<int> productIds = [];

        foreach (HomeOfferPdfRequestItem item in request.Items)
        {
            productIds.Add(item.Id);
        }

        List<MOSTComputers.Models.Product.Models.Product> products = await productService.GetByIdsAsync(productIds); 

        List<HomeOfferItemData> homeOfferItems = [];

        decimal varPercentageFraction = currencyVATPercentageProvider.GetDefaultVATPercentage();

        HttpRequest httpRequest = httpContext.Request;

        string baseUrl = $"{httpRequest.Scheme}://{httpRequest.Host}{httpRequest.PathBase}";

        foreach (MOSTComputers.Models.Product.Models.Product product in products)
        {
            HomeOfferPdfRequestItem requestItem = request.Items.First(x => x.Id == product.Id);

            decimal netPrice = requestItem.PricePerItemEur * requestItem.Quantity;
            decimal vatPrice = currencyVATService.CalculateVAT(requestItem.PricePerItemEur, requestItem.Quantity, varPercentageFraction);
            decimal totalPrice = netPrice + vatPrice;

            string productUrl = UrlUtils.JoinUrlPath("https://portal.mostbg.com", "product/productData", product.Id.ToString());

            HomeOfferItemData homeOfferItemData = new()
            {
                ProductId = product.Id,
                ProductName = product.Name,
                ProductSpecUrl = productUrl,
                Quantity = requestItem.Quantity,
                PricePerUnit = requestItem.PricePerItemEur,
                LineNetPrice = netPrice,
                LineVatPrice = vatPrice,
                LineTotalPrice = totalPrice,
            };

            homeOfferItems.Add(homeOfferItemData);
        }

        HomeOfferData homeOfferData = new()
        {
            OfferNumber = request.OfferNumber ?? "1",
            AdditionalInfo = request.AdditionalInfo,
            Date = DateTime.Now,
            Items = homeOfferItems,
        };

        Stream fileStream = await pdfHomeOfferFileGeneratorService.CreateHomeOfferPdfAndGetStreamAsync(homeOfferData);

        return Results.File(fileStream, "application/pdf");
    } 

    private static async Task<IResult> GetExcelFromHomeOfferPageDataAsync(
        HttpContext httpContext,
        [FromBody] HomeOfferExcelRequest request,
        [FromServices] IProductService productService,
        [FromServices] ICurrencyVATPercentageProvider currencyVATPercentageProvider,
        [FromServices] ICurrencyVATService currencyVATService)
    {
        List<int> productIds = [];

        foreach (HomeOfferPdfRequestItem item in request.Items)
        {
            productIds.Add(item.Id);
        }

        List<MOSTComputers.Models.Product.Models.Product> products = await productService.GetByIdsAsync(productIds); 

        List<HomeOfferExcelItemData> homeOfferItems = [];

        decimal varPercentageFraction = currencyVATPercentageProvider.GetDefaultVATPercentage();

        HttpRequest httpRequest = httpContext.Request;

        string baseUrl = $"{httpRequest.Scheme}://{httpRequest.Host}{httpRequest.PathBase}";

        decimal totalNetPrice = 0M;
        decimal totalVatPrice = 0M;

        foreach (MOSTComputers.Models.Product.Models.Product product in products)
        {
            HomeOfferPdfRequestItem requestItem = request.Items.First(x => x.Id == product.Id);

            decimal netPrice = requestItem.PricePerItemEur * requestItem.Quantity;
            decimal vatPrice = currencyVATService.CalculateVAT(requestItem.PricePerItemEur, requestItem.Quantity, varPercentageFraction);
            decimal totalPrice = netPrice + vatPrice;

            totalNetPrice += netPrice;
            totalVatPrice += vatPrice;

            string productUrl = UrlUtils.JoinUrlPath("https://portal.mostbg.com", "product/productData", product.Id.ToString());

            HomeOfferExcelItemData homeOfferItemData = new()
            {
                ProductId = product.Id,
                ProductName = product.Name,
                ProductSpecUrl = productUrl,
                Quantity = requestItem.Quantity,
                PricePerUnit = requestItem.PricePerItemEur,
                LineNetPrice = netPrice,
            };

            homeOfferItems.Add(homeOfferItemData);
        }

        HomeOfferExcelData homeOfferData = new()
        {
            OfferNumber = request.OfferNumber ?? "1",
            AdditionalInfo = request.AdditionalInfo,
            Date = DateTime.Now,
            Items = homeOfferItems,
            TotalNetPrice = totalNetPrice,
            TotalVatPrice = totalVatPrice,
            TotalPrice = totalNetPrice + totalVatPrice,
        };

        MemoryStream memoryStream = new();

        ExportHomeOfferToExcel(memoryStream, homeOfferData);

        memoryStream.Position = 0;

        return Results.File(
            memoryStream,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    private sealed class HomeOfferExcelData
    {
        public required string OfferNumber { get; set; }
        public string? AdditionalInfo { get; init; }
        public DateTime? Date { get; set; }
        public List<HomeOfferExcelItemData> Items { get; set; } = new();
        public required decimal TotalNetPrice { get; set; }
        public required decimal TotalVatPrice { get; set; }
        public required decimal TotalPrice { get; set; }
    }

    private sealed class HomeOfferExcelItemData
    {
        public required int ProductId { get; set; }
        public string? ProductName { get; set; }
        public required string ProductSpecUrl { get; set; }
        public int Quantity { get; set; }
        public decimal PricePerUnit { get; set; }
        public required decimal LineNetPrice { get; set; }
    }

    const string _productIdColumnName = "CSTID";
    const string _productNameColumnName = "Name";
    const string _productUrlColumnName = "Product URL";
    const string _quantityColumnName = "Quantity";
    const string _pricePerUnitColumnName = "Price Per Unit";
    const string _sumColumnName = "Sum";

    const string _productUrlColumnValue = "View Product";

    const string _white = "FFFFFFFF";
    const string _black = "FF000000";

    private static void ExportHomeOfferToExcel(
        Stream stream,
        HomeOfferExcelData data)
    {
        using SpreadsheetDocument spreadsheetDocument = SpreadsheetDocument.Create(
            stream,
            SpreadsheetDocumentType.Workbook,
            true);

        WorkbookPart workbookPart = spreadsheetDocument.AddWorkbookPart();
        workbookPart.Workbook = new();

        WorkbookStylesPart stylesPart = workbookPart.AddNewPart<WorkbookStylesPart>();

        stylesPart.Stylesheet = new Stylesheet(

            new Fonts(
                new Font(),
                new Font(
                    new Color { Rgb = "FF0563C1" },
                    new Underline()
                )
            )
            {
                Count = 2
            },

            new Fills(
                new Fill(new PatternFill { PatternType = PatternValues.None }),
                new Fill(new PatternFill { PatternType = PatternValues.Gray125 })
            )
            {
                Count = 2
            },

            new Borders(
                new Border()
            )
            {
                Count = 1
            },

            new CellStyleFormats(
                new CellFormat()
            )
            {
                Count = 1
            },

            new CellFormats(
                new CellFormat(),
                new CellFormat
                {
                    FontId = 1,
                    ApplyFont = true,
                    Alignment = new Alignment
                    {
                        Horizontal = HorizontalAlignmentValues.Center
                    },
                    ApplyAlignment = true
                },
                new CellFormat
                {
                    Alignment = new Alignment
                    {
                        Horizontal = HorizontalAlignmentValues.Left
                    },
                    ApplyAlignment = true
                },
                new CellFormat
                {
                    Alignment = new Alignment
                    {
                        Horizontal = HorizontalAlignmentValues.Center
                    },
                    ApplyAlignment = true
                }
            )
            {
                Count = 4
            },

            new CellStyles(
                new CellStyle
                {
                    Name = "Normal",
                    FormatId = 0,
                    BuiltinId = 0
                },
                new CellStyle
                {
                    Name = "Hyperlink",
                    FormatId = 0,
                    BuiltinId = 8
                }
            )
            {
                Count = 2
            },

            new DifferentialFormats(

                new DifferentialFormat(
                    new Fill(new PatternFill(
                        new ForegroundColor { Rgb = _white },
                        new BackgroundColor { Rgb = _white })
                    {
                        PatternType = PatternValues.Solid
                    }),
                    new Border(
                        new LeftBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new RightBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new TopBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new BottomBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new VerticalBorder(new Color { Rgb = _black })
                        {
                            Style = BorderStyleValues.Thin
                        },
                        new HorizontalBorder(new Color { Rgb = _black })
                        {
                            Style = BorderStyleValues.Thin
                        }
                    )
                ),

                new DifferentialFormat(
                    new Font(
                        new Bold(),
                        new Color { Rgb = _white }
                    ),
                    new Fill(new PatternFill(
                        new ForegroundColor { Rgb = "FFC00000" },
                        new BackgroundColor { Rgb = "FFC00000" })
                    {
                        PatternType = PatternValues.Solid
                    }),
                    new Border(
                        new LeftBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new RightBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new TopBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new BottomBorder(new Color { Rgb = _black }) { Style = BorderStyleValues.Thin },
                        new VerticalBorder(new Color { Rgb = _black })
                        {
                            Style = BorderStyleValues.Thin
                        },
                        new HorizontalBorder(new Color { Rgb = _black })
                        {
                            Style = BorderStyleValues.Thin
                        }
                    )
                )
            )
            {
                Count = 2
            },

            new TableStyles(
                new TableStyle(
                    new TableStyleElement
                    {
                        Type = TableStyleValues.WholeTable,
                        FormatId = 0
                    },
                    new TableStyleElement
                    {
                        Type = TableStyleValues.HeaderRow,
                        FormatId = 1
                    }
                )
                {
                    Name = "HomeOfferRed",
                    Pivot = false,
                    Table = true,
                    Count = 2
                }
            )
        );

        WorksheetPart worksheetPart = workbookPart.AddNewPart<WorksheetPart>();

        SheetData sheetData = new();
        Hyperlinks hyperlinks = new();

        Row headerRow = new();

        headerRow.Append(
            new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(_productIdColumnName))
            },
            new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(_productNameColumnName))
            },
            new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(_productUrlColumnName)),
                StyleIndex = 3
            },
            new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(_quantityColumnName))
            },
            new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(_pricePerUnitColumnName))
            },
            new Cell
            {
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(_sumColumnName))
            });

        sheetData.Append(headerRow);

        int productNameMaxLength = 0;

        for (int i = 0; i < data.Items.Count; i++)
        {
            HomeOfferExcelItemData item = data.Items[i];

            if (item.ProductName?.Length > productNameMaxLength)
            {
                productNameMaxLength = item.ProductName.Length;
            }

            Row dataRow = new();

            dataRow.Append(
                new Cell
                {
                    DataType = CellValues.Number,
                    CellValue = new CellValue(item.ProductId),
                    StyleIndex = 2
                },
                new Cell
                {
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(item.ProductName ?? string.Empty))
                },
                new Cell
                {
                    DataType = CellValues.InlineString,
                    InlineString = new InlineString(new Text(_productUrlColumnValue)),
                    StyleIndex = 1
                },
                new Cell
                {
                    DataType = CellValues.Number,
                    CellValue = new CellValue(item.Quantity)
                },
                new Cell
                {
                    DataType = CellValues.Number,
                    CellValue = new CellValue(item.PricePerUnit.ToString("F2"))
                },
                new Cell
                {
                    DataType = CellValues.Number,
                    CellValue = new CellValue(item.LineNetPrice.ToString("F2"))
                });

            sheetData.Append(dataRow);

            string productUrlCellReference = $"C{i + 2}";

            HyperlinkRelationship relationship = worksheetPart.AddHyperlinkRelationship(new Uri(item.ProductSpecUrl), true);

            hyperlinks.Append(new Hyperlink
            {
                Reference = productUrlCellReference,
                Id = relationship.Id
            });
        }

        sheetData.Append(new Row());

        sheetData.Append(new Row(
            new Cell
            {
                CellReference = $"E{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text("Net Price:"))
            },
            new Cell
            {
                CellReference = $"F{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.Number,
                CellValue = new CellValue(data.TotalNetPrice.ToString("F2"))
            }));

        sheetData.Append(new Row(
            new Cell
            {
                CellReference = $"E{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text("VAT:"))
            },
            new Cell
            {
                CellReference = $"F{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.Number,
                CellValue = new CellValue(data.TotalVatPrice.ToString("F2"))
            }));

        sheetData.Append(new Row(
            new Cell
            {
                CellReference = $"E{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text("Total:"))
            },
            new Cell
            {
                CellReference = $"F{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.Number,
                CellValue = new CellValue(data.TotalPrice.ToString("F2"))
            }));

        sheetData.Append(new Row(
            new Cell
            {
                CellReference = $"A{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text("Offer Number:"))
            },
            new Cell
            {
                CellReference = $"B{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(data.OfferNumber))
            }));

        sheetData.Append(new Row(
            new Cell
            {
                CellReference = $"A{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text("Date:"))
            },
            new Cell
            {
                CellReference = $"B{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(data.Date?.ToString("yyyy-MM-dd") ?? string.Empty))
            }));

        sheetData.Append(new Row(
            new Cell
            {
                CellReference = $"A{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text("Additional Info:"))
            },
            new Cell
            {
                CellReference = $"B{sheetData.ChildElements.Count + 1}",
                DataType = CellValues.InlineString,
                InlineString = new InlineString(new Text(data.AdditionalInfo ?? string.Empty))
            }));

        Columns columns = new(
            new Column
            {
                Min = 1,
                Max = 1,
                Width = 15,
                CustomWidth = true
            },
            new Column
            {
                Min = 2,
                Max = 2,
                Width = Math.Max(productNameMaxLength, _productNameColumnName.Length) + 2,
                CustomWidth = true
            },
            new Column
            {
                Min = 3,
                Max = 3,
                Width = Math.Max(_productUrlColumnName.Length, _productUrlColumnValue.Length),
                CustomWidth = true
            },
            new Column
            {
                Min = 4,
                Max = 4,
                Width = _quantityColumnName.Length + 4,
                CustomWidth = true
            },
            new Column
            {
                Min = 5,
                Max = 5,
                Width = _pricePerUnitColumnName.Length + 2,
                CustomWidth = true
            });

        worksheetPart.Worksheet = new Worksheet(
            columns,
            sheetData); 

        Sheets sheets = workbookPart.Workbook.AppendChild(new Sheets());

        sheets.Append(new Sheet
        {
            Id = workbookPart.GetIdOfPart(worksheetPart),
            SheetId = 1,
            Name = "Home Offer"
        });

        if (hyperlinks.ChildElements.Count > 0)
        {
            worksheetPart.Worksheet.AppendChild(hyperlinks);
        }

        if (data.Items.Count > 0)
        {
            TableDefinitionPart tableDefinitionPart =
                worksheetPart.AddNewPart<TableDefinitionPart>();

            Table table = new()
            {
                Id = 1,
                Name = "HomeOfferProducts",
                DisplayName = "HomeOfferProducts",
                Reference = $"A1:F{data.Items.Count + 1}"
            };

            table.AppendChild(
                new AutoFilter(
                    new FilterColumn
                    {
                        ColumnId = 2,
                        ShowButton = false
                    })
                {
                    Reference = table.Reference
                });

            table.AppendChild(new TableColumns(
                new TableColumn { Id = 1, Name = _productIdColumnName },
                new TableColumn { Id = 2, Name = _productNameColumnName },
                new TableColumn { Id = 3, Name = _productUrlColumnName },
                new TableColumn { Id = 4, Name = _quantityColumnName },
                new TableColumn { Id = 5, Name = _pricePerUnitColumnName },
                new TableColumn { Id = 6, Name = _sumColumnName }
            )
            {
                Count = 6
            });

            table.AppendChild(new TableStyleInfo
            {
                Name = "HomeOfferRed",
                ShowRowStripes = false,
                ShowColumnStripes = false
            });

            tableDefinitionPart.Table = table;

            worksheetPart.Worksheet.AppendChild(
                new TableParts(
                    new TablePart
                    {
                        Id = worksheetPart.GetIdOfPart(tableDefinitionPart)
                    })
                {
                    Count = 1
                });
        }
    }

    private static void SortProductsFromSecondCategoryUp(List<MOSTComputers.Models.Product.Models.Product> products)
    {
        products.Sort(CompareProductsFromSecondCategoryUp);
    }

    private static int CompareProductsFromSecondCategoryUp(
        MOSTComputers.Models.Product.Models.Product product1,
        MOSTComputers.Models.Product.Models.Product product2)
    {
        int categorySortIndex1 = product1.CategoryId > 1 ? product1.CategoryId.Value : int.MaxValue;
        int categorySortIndex2 = product2.CategoryId > 1 ? product2.CategoryId.Value : int.MaxValue;

        int categoryComparison = categorySortIndex1 - categorySortIndex2;

        if (categoryComparison != 0) return categoryComparison;

        int displayOrder1 = product1.DisplayOrder ?? int.MaxValue;
        int displayOrder2 = product2.DisplayOrder ?? int.MaxValue;

        int displayOrderComparison = displayOrder1 - displayOrder2;

        if (displayOrderComparison != 0) return displayOrderComparison;

        return product1.Id.CompareTo(product2.Id);
    }
}
