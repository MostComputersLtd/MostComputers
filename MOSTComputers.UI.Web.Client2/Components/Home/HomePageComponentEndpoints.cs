using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using MOSTComputers.Models.Common;
using MOSTComputers.Models.Product.Models;
using MOSTComputers.Models.Product.Models.ProductImages;
using MOSTComputers.Models.Product.Models.Promotions;
using MOSTComputers.Services.Currencies.Contracts;
using MOSTComputers.Services.Currencies.Models;
using MOSTComputers.Services.ProductRegister.Models.Requests.Product;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductImages.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductProperties.Contacts;
using MOSTComputers.Services.ProductRegister.Services.Products.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.Services.SearchStringOrigin.Models;
using MOSTComputers.Services.SearchStringOrigin.Services.Contracts;
using MOSTComputers.UI.Web.Client2.Endpoints;
using MOSTComputers.UI.Web.Client2.Endpoints.Html;
using MOSTComputers.UI.Web.Client2.Endpoints.Images;
using MOSTComputers.UI.Web.Common.Primitives;
using MOSTComputers.UI.Web.Common.Product;
using OneOf;

using static MOSTComputers.UI.Web.Common.Utils.UrlUtils;

namespace MOSTComputers.UI.Web.Client2.Components.Home;

public static class HomePageComponentEndpoints
{
    public sealed class ProductSearchOptions
    {
        public int? PageNumber { get; set; }
        public string? SearchData { get; set; }
        public int? CategoryId { get; set; }
        public int? ManufacturerId { get; set; }
        public bool? AvailableOnly { get; set; }
        public ProductSearchSortingOptions? SortingMethod { get; set; }
    }

    public enum ProductSearchSortingOptions
    {
        Default = 0,
        PriceDescending = 1,
        PriceAscending = 2,
        PromotionsFirst = 3,
        Alphabetically = 4,
    }

    private sealed class ManufacturerSearchResponse
    {
        public int? id { get; set; }
        public string? displayName { get; set; }
    }

    internal const string EndpointGroupUniqueRoute = "home/";

    private const int _searchResultsPageCount = 50;

    public static IEndpointConventionBuilder MapProductDataComponentEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupUniqueRoute);

        endpointGroup.MapGet("/search/manufacturers/{categoryId:int?}", GetManufacturersForCategoryAsync);
        endpointGroup.MapPost("/search", GetProductTableForSearchedProductsAsync);
        endpointGroup.MapGet("/productDataPopup/{productId:int}", GetProductDataPopupAsync);

        return endpointGroup;
    }

    private static async Task<IResult> GetManufacturersForCategoryAsync(
        [FromRoute(Name = "categoryId")] int? categoryId,
        [FromServices] IProductSearchService productSearchService,
        IManufacturerService manufacturerService)
    {
        List<Manufacturer> manufacturersInSelect;

        if (categoryId.HasValue)
        {
            ProductSearchRequest productSearchRequest = new()
            {
                OnlyVisibleByEndUsers = true,
                CategoryId = categoryId.Value,
                ProductStatus = ProductStatusSearchOptions.AvailableAndCall,
            };

            List<Product> visibleProductsInCategory = await productSearchService.SearchProductsAsync(productSearchRequest);

            List<Manufacturer> manufacturersInProducts = new();

            foreach (Product product in visibleProductsInCategory)
            {
                if (product.Manufacturer is null || manufacturersInProducts.Any(x => x.Id == product.Manufacturer.Id)) continue;

                manufacturersInProducts.Add(product.Manufacturer);
            }

            manufacturersInSelect = manufacturersInProducts;
        }
        else
        {
            manufacturersInSelect = await manufacturerService.GetAllAsync();
        }

        manufacturersInSelect.Sort(CompareManufacturersByName);

        IEnumerable<ManufacturerSearchResponse> manufacturerSearchResponses = manufacturersInSelect
            .Select(x => new ManufacturerSearchResponse()
            {
                id = x.Id,
                displayName = x.RealCompanyName,
            });

        return Results.Json(manufacturerSearchResponses, statusCode: 200);
    }

    public static int CompareManufacturersByName(Manufacturer manufacturer1, Manufacturer manufacturer2)
    {
        string? manufacturer1Name = manufacturer1.RealCompanyName;
        string? manufacturer2Name = manufacturer2.RealCompanyName;

        if (manufacturer1Name == null) return manufacturer2Name == null ? 0 : 1;
        if (manufacturer2Name == null) return -1;

        return string.Compare(manufacturer1Name, manufacturer2Name, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<IResult> GetProductTableForSearchedProductsAsync(
        [FromBody] ProductSearchOptions productSearchOptions,
        [FromServices] IProductSearchService productSearchService,
        [FromServices] IProductImageFileReadService productImageFileReadService,
        [FromServices] IPromotionService promotionService,
        [FromServices] ISearchStringOriginService searchStringOriginService,
        [FromServices] ICurrencyVATPercentageProvider currencyVATPercentageProvider,
        [FromServices] ICurrencyVATService currencyVATService,
        [FromServices] ICurrencyConversionService currencyConversionService)
    {
        List<ProductList.ProductDisplayData> products = await SearchProductsForProductListAsync(
            productSearchOptions,
            productSearchService,
            productImageFileReadService,
            promotionService,
            searchStringOriginService,
            currencyVATPercentageProvider,
            currencyVATService,
            currencyConversionService);

        if (products.Count == 0) return Results.NoContent();

        return new RazorComponentResult<ProductList>(new
        {
            Products = products,
        });
    }

    internal static async Task<List<ProductList.ProductDisplayData>> SearchProductsForProductListAsync(
        [FromBody] ProductSearchOptions productSearchOptions,
        IProductSearchService productSearchService,
        IProductImageFileReadService productImageFileReadService,
        IPromotionService promotionService,
        ISearchStringOriginService searchStringOriginService,
        ICurrencyVATPercentageProvider currencyVATPercentageProvider,
        ICurrencyVATService currencyVATService,
        ICurrencyConversionService currencyConversionService)
    {
        List<Product> products = await SearchProductsAsync(
            productSearchService,
            promotionService,
            currencyConversionService,
            productSearchOptions);

        if (products.Count == 0) return [];

        List<ProductList.ProductDisplayData> productDisplayDatas = await GetDisplayDataFromProductsAsync(
            productImageFileReadService,
            promotionService,
            searchStringOriginService,
            currencyVATPercentageProvider,
            currencyVATService,
            currencyConversionService,
            products,
            Currency.EUR,
            Currency.BGN);

        return productDisplayDatas;
    }

    private static async Task<List<Product>> SearchProductsAsync(
        IProductSearchService productSearchService,
        IPromotionService promotionService,
        ICurrencyConversionService currencyConversionService,
        ProductSearchOptions productSearchOptions)
    {
        ProductSearchRequest productSearchRequest = new()
        {
            OnlyVisibleByEndUsers = true,
            UserInputString = productSearchOptions.SearchData,
            CategoryId = productSearchOptions.CategoryId,
            ManufacturerId = productSearchOptions.ManufacturerId,
            ProductStatus = productSearchOptions.AvailableOnly == true ?
                ProductStatusSearchOptions.Available : ProductStatusSearchOptions.AvailableAndCall,
        };

        List<Product> products = await productSearchService.SearchProductsAsync(productSearchRequest);

        int currentPageNumber = (productSearchOptions.PageNumber - 1) ?? 0;

        int productsToDisplayStartIndex = currentPageNumber * _searchResultsPageCount;

        if (products.Count <= productsToDisplayStartIndex) return new();

        List<Product>? productsToAdd = null;

        bool sortProductsFromSecondCategoryUp = productSearchRequest.CategoryId == null
            && productSearchRequest.ManufacturerId == null
            && string.IsNullOrWhiteSpace(productSearchRequest.UserInputString);

        if (productSearchOptions.SortingMethod != null
            && productSearchOptions.SortingMethod != ProductSearchSortingOptions.Default)
        {
            products = await SortProductsAsync(
                promotionService, currencyConversionService, products, productSearchOptions.SortingMethod.Value, sortProductsFromSecondCategoryUp);
        }
        else if (sortProductsFromSecondCategoryUp)
        {
            SortProductsFromSecondCategoryUp(products);
        }

        int productsToDisplayCount = Math.Min(_searchResultsPageCount, products.Count - productsToDisplayStartIndex);

        productsToAdd ??= products.Slice(productsToDisplayStartIndex, productsToDisplayCount);

        return productsToAdd;
    }

    private static async Task<List<Product>> SortProductsAsync(
        IPromotionService promotionService,
        ICurrencyConversionService currencyConversionService,
        List<Product> products,
        ProductSearchSortingOptions productSearchSortingOptions,
        bool sortProductsFromSecondCategoryUp)
    {
        if (products.Count == 0 || productSearchSortingOptions == ProductSearchSortingOptions.Default) return products;

        if (productSearchSortingOptions == ProductSearchSortingOptions.PriceDescending
            || productSearchSortingOptions == ProductSearchSortingOptions.PriceAscending)
        {
            Dictionary<Product, ChangeCurrencyRequest> currencyChangeRequests = products
                .Where(productData => productData.Price.HasValue && productData.Currency.HasValue)
                .ToDictionary(product => product, productData =>
                {
                    return new ChangeCurrencyRequest()
                    {
                        Value = productData.Price!.Value,
                        CurrentCurrency = productData.Currency!.Value,
                        NewCurrency = Currency.EUR
                    };
                });

            Dictionary<ChangeCurrencyRequest, OneOf<decimal, OneOf.Types.NotFound>> currencyChangeResults
                = await currencyConversionService.ChangeCurrenciesAsync(currencyChangeRequests.Values.ToList());

            products.Sort((product1, product2) =>
            {
                ChangeCurrencyRequest request1 = currencyChangeRequests[product1];
                ChangeCurrencyRequest request2 = currencyChangeRequests[product2];

                decimal product1Price = decimal.MaxValue;
                decimal product2Price = decimal.MaxValue;

                if (currencyChangeResults.TryGetValue(request1, out OneOf<decimal, OneOf.Types.NotFound> result1)
                    && result1.IsT0)
                {
                    product1Price = result1.AsT0;
                }

                if (currencyChangeResults.TryGetValue(request2, out OneOf<decimal, OneOf.Types.NotFound> result2)
                    && result2.IsT0)
                {
                    product2Price = result2.AsT0;
                }

                int priceComparison;

                if (productSearchSortingOptions == ProductSearchSortingOptions.PriceDescending)
                {
                    priceComparison = product2Price.CompareTo(product1Price);
                }
                else
                {
                    priceComparison = product1Price.CompareTo(product2Price);
                }

                if (priceComparison != 0) return priceComparison;

                if (sortProductsFromSecondCategoryUp)
                {
                    return CompareProductsFromSecondCategoryUp(product1, product2);
                }

                return CompareProductsByDisplayOrderOrId(product1, product2);
            });

            return products;
        }

        if (productSearchSortingOptions == ProductSearchSortingOptions.PromotionsFirst)
        {
            IEnumerable<int> productIds = products.Select(x => x.Id);

            List<IGrouping<int?, Promotion>> promotionsForProducts
                = await promotionService.GetAllActiveForSelectionOfProductsAsync(productIds);

            Dictionary<int, List<Promotion>> promotionsByProductId = promotionsForProducts
                .Where(group => group.Key.HasValue)
                .ToDictionary(group => group.Key!.Value, group => group.ToList());

            products.Sort((product1, product2) =>
            {
                List<Promotion>? product1Promotions = GetProductRelatedPromotions(promotionsByProductId, product1);
                List<Promotion>? product2Promotions = GetProductRelatedPromotions(promotionsByProductId, product2);

                bool product1HasPromotions = product1Promotions?.Count > 0;
                bool product2HasPromotions = product2Promotions?.Count > 0;

                int hasPromotionsComparison = product2HasPromotions.CompareTo(product1HasPromotions);

                if (hasPromotionsComparison != 0) return hasPromotionsComparison;

                if (product1HasPromotions)
                {
                    bool product1PromotionsHaveDiscount = DoPromotionsHaveDiscounts(product1Promotions!);
                    bool product2PromotionsHaveDiscount = DoPromotionsHaveDiscounts(product2Promotions!);

                    int hasDiscountsComparison = product2PromotionsHaveDiscount.CompareTo(product1PromotionsHaveDiscount);

                    if (hasDiscountsComparison != 0) return hasDiscountsComparison;
                }

                bool product1HasInfoPromotions = DoesProductHaveInfoPromotion(product1);
                bool product2HasInfoPromotions = DoesProductHaveInfoPromotion(product2);

                int hasInfoPromotionsComparison = product2HasInfoPromotions.CompareTo(product1HasInfoPromotions);

                if (hasInfoPromotionsComparison != 0) return hasInfoPromotionsComparison;

                if (sortProductsFromSecondCategoryUp)
                {
                    return CompareProductsFromSecondCategoryUp(product1, product2);
                }

                return CompareProductsByDisplayOrderOrId(product1, product2);
            });

            return products;
        }

        products.Sort((product1, product2) =>
        {
            bool product1NameIsEmpty = string.IsNullOrWhiteSpace(product1.Name);
            bool product2NameIsEmpty = string.IsNullOrWhiteSpace(product2.Name);

            int nameEmptyComparison = product1NameIsEmpty.CompareTo(product2NameIsEmpty);

            if (nameEmptyComparison != 0) return nameEmptyComparison;

            if (!product1NameIsEmpty)
            {
                int nameComparison = string.Compare(product1.Name, product2.Name, StringComparison.OrdinalIgnoreCase);

                if (nameComparison != 0) return nameComparison;
            }

            if (sortProductsFromSecondCategoryUp)
            {
                return CompareProductsFromSecondCategoryUp(product1, product2);
            }

            return CompareProductsByDisplayOrderOrId(product1, product2);
        });

        return products;
    }

    private static void SortProductsFromSecondCategoryUp(List<Product> products)
    {
        products.Sort(CompareProductsFromSecondCategoryUp);
    }

    private static int CompareProductsFromSecondCategoryUp(Product product1, Product product2)
    {
        int categorySortIndex1 = product1.CategoryId > 1 ? product1.CategoryId.Value : int.MaxValue;
        int categorySortIndex2 = product2.CategoryId > 1 ? product2.CategoryId.Value : int.MaxValue;

        int categoryComparison = categorySortIndex1 - categorySortIndex2;

        if (categoryComparison != 0) return categoryComparison;

        return CompareProductsByDisplayOrderOrId(product1, product2);
    }

    private static int CompareProductsByDisplayOrderOrId(Product product1, Product product2)
    {
        int displayOrder1 = product1.DisplayOrder ?? int.MaxValue;
        int displayOrder2 = product2.DisplayOrder ?? int.MaxValue;

        int displayOrderComparison = displayOrder1 - displayOrder2;

        if (displayOrderComparison != 0) return displayOrderComparison;

        return product1.Id.CompareTo(product2.Id);
    }

    private static async Task<List<ProductList.ProductDisplayData>> GetDisplayDataFromProductsAsync(
        IProductImageFileReadService productImageFileReadService,
        IPromotionService promotionService,
        ISearchStringOriginService searchStringOriginService,
        ICurrencyVATPercentageProvider currencyVATPercentageProvider,
        ICurrencyVATService currencyVATService,
        ICurrencyConversionService currencyConversionService,
        List<Product> products,
        Currency currency,
        Currency? secondaryCurrency)
    {
        List<ProductList.ProductDisplayData> productDisplayDatas = new();

        IEnumerable<int> productIds = products.Select(x => x.Id);

        List<IGrouping<int, ProductImageFileData>> productImageFiles
            = await productImageFileReadService.GetAllInProductsAsync(productIds);

        Dictionary<Product, ChangeCurrencyRequest> currencyChangeRequests = products
            .Where(productData => productData.Price.HasValue && productData.Currency.HasValue)
            .ToDictionary(product => product, productData =>
            {
                return new ChangeCurrencyRequest()
                {
                    Value = productData.Price!.Value,
                    CurrentCurrency = productData.Currency!.Value,
                    NewCurrency = currency
                };
            });

        Dictionary<Product, ChangeCurrencyRequest>? secondaryChangeRequests = null;

        if (secondaryCurrency is not null)
        {
            secondaryChangeRequests = products
                .Where(productData => productData.Price.HasValue && productData.Currency.HasValue)
                .ToDictionary(product => product, productData =>
                {
                    return new ChangeCurrencyRequest()
                    {
                        Value = productData.Price!.Value,
                        CurrentCurrency = productData.Currency!.Value,
                        NewCurrency = secondaryCurrency.Value,
                    };
                });
        }

        Dictionary<ChangeCurrencyRequest, OneOf<decimal, OneOf.Types.NotFound>> currencyChangeResults
            = await currencyConversionService.ChangeCurrenciesAsync(currencyChangeRequests.Values.ToList());

        Dictionary<ChangeCurrencyRequest, OneOf<decimal, OneOf.Types.NotFound>>? secondaryCurrencyChangeResults = null;

        List<IGrouping<int?, Promotion>> promotionsForProducts
            = await promotionService.GetAllActiveForSelectionOfProductsAsync(productIds);

        Dictionary<int, List<Promotion>> promotionsByProductId = promotionsForProducts
            .Where(group => group.Key.HasValue)
            .ToDictionary(group => group.Key!.Value, group => group.ToList());

        if (secondaryChangeRequests is not null)
        {
            secondaryCurrencyChangeResults = await currencyConversionService.ChangeCurrenciesAsync(secondaryChangeRequests.Values.ToList());
        }

        foreach (Product product in products)
        {
            string? firstImageUrl = null;

            IGrouping<int, ProductImageFileData>? productFiles = productImageFiles.Find(x => x.Key == product.Id);

            ProductImageFileData? firstFileWithName = null;

            if (productFiles != null)
            {
                foreach (ProductImageFileData productFile in productFiles)
                {
                    if (productFile.FileName == null) continue;

                    if (firstFileWithName == null || productFile.DisplayOrder < firstFileWithName.DisplayOrder)
                    {
                        firstFileWithName = productFile;
                    }
                }
            }

            if (firstFileWithName != null)
            {
                firstImageUrl = JoinUrlPath(
                    EndpointRoutingCommonElements.ApiEndpointPathPrefix,
                    ProductImageFileDataEndpoints.EndpointGroupUniqueRoute,
                    firstFileWithName.FileName!);
            }

            // bool hasPromotion = DoesProductHaveAnyPromotions(promotionsByProductId, product);
            // bool hasRelatedPromotion = DoesProductHaveRelatedPromotion(promotionsByProductId, product);
            List<Promotion>? relatedPromotions = GetProductRelatedPromotions(promotionsByProductId, product);
            string? infoPromotionPictureUrl = GetProductHaveInfoPromotionUrl(product);

            List<SearchStringPartOriginData>? productSearchStringParts
                = await searchStringOriginService.GetSearchStringPartsAndDataAboutTheirOriginAsync(
                    product.SearchString, product.CategoryId);

            ProductList.PriceDisplayData? priceDisplayData = GetProductDisplayPriceData(
                currencyVATPercentageProvider,
                currencyVATService,
                currency,
                currencyChangeRequests,
                currencyChangeResults,
                product);

            ProductList.PriceDisplayData? secondaryPriceDisplayData = GetProductDisplayPriceData(
                currencyVATPercentageProvider,
                currencyVATService,
                secondaryCurrency,
                secondaryChangeRequests,
                secondaryCurrencyChangeResults,
                product);

            ProductList.ProductDisplayData productDisplayData = new()
            {
                Product = product,
                // NeedsPromotionalBanner = hasRelatedPromotion,
                RelatedPromotions = relatedPromotions,
                InfoPromotionPictureUrl = infoPromotionPictureUrl,
                ProductImageUrl = firstImageUrl,
                PriceDisplayData = priceDisplayData,
                SecondaryPriceDisplayData = secondaryPriceDisplayData,
                ProductSearchStringParts = productSearchStringParts,
            };

            productDisplayDatas.Add(productDisplayData);
        }

        return productDisplayDatas;
    }

    private static ProductList.PriceDisplayData? GetProductDisplayPriceData(
        ICurrencyVATPercentageProvider currencyVATPercentageProvider,
        ICurrencyVATService currencyVATService,
        Currency? currency,
        Dictionary<Product, ChangeCurrencyRequest>? currencyChangeRequests,
        Dictionary<ChangeCurrencyRequest, OneOf<decimal, OneOf.Types.NotFound>>? currencyChangeResults,
        Product product)
    {
        if (currency == null || currencyChangeRequests == null || currencyChangeResults == null)
        {
            return null;
        }

        decimal vatPercentage = currencyVATPercentageProvider.GetDefaultVATPercentage();

        ProductList.PriceDisplayData? priceDisplayData = null;

        if (product.Price != null && product.Currency != null)
        {
            ChangeCurrencyRequest request = currencyChangeRequests[product];

            if (currencyChangeResults.TryGetValue(request, out OneOf<decimal, OneOf.Types.NotFound> result)
                && result.IsT0)
            {
                decimal priceWithVat = currencyVATService.AddVATToPrice(result.AsT0, 1, vatPercentage);

                priceDisplayData = new()
                {
                    Amount = priceWithVat,
                    Currency = currency.Value,
                };
            }
        }

        return priceDisplayData;
    }

    private static bool DoesProductHaveAnyPromotions(Dictionary<int, List<Promotion>> promotionsByProductId, Product product)
    {
        if (DoesProductHaveInfoPromotion(product))
        {
            return true;
        }

        return DoesProductHaveRelatedPromotion(promotionsByProductId, product);
    } 

    private static bool DoesProductHaveInfoPromotion(Product product)
    {
        if (product.AlertExpireDate is not null && product.AlertExpireDate < DateTime.Now) return false;

        int? promotionPictureId = product.AlertPictureId;

        if (promotionPictureId is null || promotionPictureId <= 0)
        {
            promotionPictureId = product.PromotionPictureId;
        }

        if (promotionPictureId is null || promotionPictureId <= 0)
        {
            return false;
        }

        return true;
    }

    private static string? GetProductHaveInfoPromotionUrl(Product product)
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
    }

    private static bool DoesProductHaveRelatedPromotion(Dictionary<int, List<Promotion>> promotionsByProductId, Product product)
    {
        if (!promotionsByProductId.TryGetValue(product.Id, out List<Promotion>? promotions)) return false;

        foreach (Promotion? promotion in promotions)
        {
            if ((promotion.Id == product.PromotionPid || promotion.Id == product.PromotionRid)
                && IsPromotionNotExpired(promotion))
            {
                return true;
            }
        }

        return false;
    }

    private static List<Promotion>? GetProductRelatedPromotions(
        Dictionary<int, List<Promotion>> promotionsByProductId,
        Product product)
    {
        if (!promotionsByProductId.TryGetValue(product.Id, out List<Promotion>? promotions)) return null;

        List<Promotion>? output = null;

        foreach (Promotion? promotion in promotions)
        {
            if ((promotion.Id == product.PromotionPid || promotion.Id == product.PromotionRid)
                && IsPromotionNotExpired(promotion))
            {
                output ??= new();

                output.Add(promotion);
            }
        }

        return output;
    }

    private static bool IsPromotionNotExpired(Promotion promotion)
    {
        return (promotion.StartDate is null || promotion.StartDate <= DateTime.Now)
            && (promotion.ExpirationDate is null || promotion.ExpirationDate >= DateTime.Now);
    }

    private static bool DoPromotionsHaveDiscounts(List<Promotion> promotions)
    {
        if (promotions.Count == 0) return false;

        foreach (Promotion promotion in promotions)
        {
            if (DoesPromotionHaveDiscount(promotion)) return true;
        }

        return false;
    }

    private static bool DoesPromotionHaveDiscount(Promotion promotion)
    {
        return promotion.DiscountEUR > 0M || promotion.DiscountUSD > 0M;
    }

    private static async Task<IResult> GetProductDataPopupAsync(
        [FromRoute(Name = "productId")] int productId,
        [FromServices] IProductService productService,
        [FromServices] IProductCharacteristicService productCharacteristicService,
        [FromServices] IProductPropertyCrudService productPropertyService,
        [FromServices] IProductImageFileReadService productImageFileService,
        [FromServices] IPromotionService promotionService,
        [FromServices] IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        [FromServices] IGroupPromotionReadService groupPromotionService,
        [FromServices] IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        [FromServices] ISearchStringOriginService searchStringOriginService,
        [FromServices] ICurrencyConversionService currencyConversionService,
        [FromServices] ICurrencyVATService currencyVATService,
        [FromServices] ProductDataService productDataService)
    {
        ProductDataService.Dependencies dependancies = new()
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
                string imageUrl = JoinUrlPath(
                    EndpointRoutingCommonElements.ApiEndpointPathPrefix,
                    ProductImageFileDataEndpoints.EndpointGroupUniqueRoute,
                    productImageData.FileName);

                return '/' + imageUrl;
            },

            GetGroupPromotionImageUrl = (promotionImageFile) =>
            {
                string imageUrl = JoinUrlPath(
                    EndpointRoutingCommonElements.ApiEndpointPathPrefix,
                    GroupPromotionImageFileEndpoints.EndpointGroupUniqueRoute,
                    promotionImageFile.Id.ToString());

                imageUrl = QueryHelpers.AddQueryString(imageUrl, "v", promotionImageFile.Version.ToString());

                return '/' + imageUrl;
            },

            GetGroupPromotionHtmlUrl = (groupPromotionContent) =>
            {
                string groupPromotionHtmlUrl = JoinUrlPath(
                    EndpointRoutingCommonElements.ApiEndpointPathPrefix,
                    GroupPromotionHtmlEndpoints.EndpointGroupUniqueRoute,
                    groupPromotionContent.Id.ToString());

                return '/' + groupPromotionHtmlUrl;
            }
        };

        ProductData.ItemData? productData = await productDataService.GetDefaultProductDataAsync(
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

        return new RazorComponentResult<ProductDataPopup>(new
        {
            IsVisible = true,
            MarginOptions = new Popup.MarginOptions() { Left = "3vw", Top = "3vh", Right = "3vw", Bottom = "3vh" },
            ProductData = productData,
        });
    }
}
