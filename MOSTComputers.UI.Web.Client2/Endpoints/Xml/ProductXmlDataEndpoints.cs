using Microsoft.AspNetCore.Mvc;
using MOSTComputers.Models.Common;
using MOSTComputers.Models.Product.Models;
using MOSTComputers.Services.DataToXmlConversion.Models;
using MOSTComputers.Services.DataToXmlConversion.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Models.Requests.Product;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Products.Contracts;
using static MOSTComputers.UI.Web.Common.Utils.UrlUtils;

namespace MOSTComputers.UI.Web.Client2.Endpoints.Xml;

public static class ProductXmlDataEndpoints
{
    public sealed class ProductSearchData
    {
        public string? SearchData { get; set; }
        public int? CategoryId { get; set; }
        public int? ManufacturerId { get; set; }
        public bool AvailableOnly { get; set; } = false;
    }

    internal const string EndpointGroupUniqueRoute = "product/" + "xml";

    public static IEndpointConventionBuilder MapProductXmlEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder endpointGroup = endpoints.MapGroup(EndpointGroupUniqueRoute);

        endpointGroup.MapGet("/all", GetXmlForAllProductsAsync);
        endpointGroup.MapGet("/id={productId:int}", GetXmlForProductAsync);

        endpointGroup.MapPost("", GetXmlForSelectionAsync);

        return endpointGroup;
    }

    private static async Task<IResult> GetXmlForAllProductsAsync(
        HttpContext httpContext,
        [FromQuery(Name = "currency")] string? currency,
        [FromServices] IProductToXmlService productXmlService)
    {
        Currency? preferredCurrency = TryParseCurrencyFromQueryParameters(currency);

        ProductXmlOptions productXmlOptions = GetProductXmlOptionsWithXmlSourceSiteUrls(preferredCurrency);

        httpContext.Response.ContentType = "application/xml";
        httpContext.Response.Headers.TryAdd("Content-Disposition", "inline; filename=data.xml");

        await productXmlService.TryGetXmlForAllPublicProductsAsync(httpContext.Response.Body, productXmlOptions);

        return Results.Empty;
    }

    private static async Task<IResult> GetXmlForSelectionAsync(
        HttpContext httpContext,
        [FromQuery(Name = "currency")] string? currency,
        [FromServices] IProductToXmlService productXmlService,
        [FromServices] IProductSearchService productSearchService,
        [FromBody] ProductSearchData? productSearchData = null)
    {
        Currency? preferredCurrency = TryParseCurrencyFromQueryParameters(currency);

        ProductStatusSearchOptions productStatusSearchOptions = productSearchData?.AvailableOnly == true
            ? ProductStatusSearchOptions.Available
            : ProductStatusSearchOptions.AvailableAndCall;

        ProductSearchRequest productSearchRequest = new()
        {
            OnlyVisibleByEndUsers = true,
            ProductStatus = productStatusSearchOptions,
            CategoryId = productSearchData?.CategoryId,
            ManufacturerId = productSearchData?.ManufacturerId,
            UserInputString = productSearchData?.SearchData,
        };

        List<Product> products = await productSearchService.SearchProductsAsync(productSearchRequest);

        ProductXmlOptions productXmlOptions = GetProductXmlOptionsWithXmlSourceSiteUrls(preferredCurrency);

        httpContext.Response.ContentType = "application/xml";
        httpContext.Response.Headers.TryAdd("Content-Disposition", "inline; filename=data.xml");

        await productXmlService.TryGetXmlForProductsAsync(httpContext.Response.Body, products, productXmlOptions);

        return Results.Empty;
    }

    private static async Task<IResult> GetXmlForProductAsync(
        [FromRoute] int productId,
        [FromQuery(Name = "currency")] string? currency,
        HttpContext httpContext,
        [FromServices] IProductService productService,
        [FromServices] IProductSearchService productSearchService,
        [FromServices] IProductToXmlService productXmlService)
    {
        Currency? preferredCurrency = TryParseCurrencyFromQueryParameters(currency);

        Product? product = await productService.GetByIdAsync(productId);

        List<Product> singleProductList;

        if (product != null)
        {
            ProductSearchRequest productSearchRequest = new()
            {
                OnlyVisibleByEndUsers = true,
                ProductStatus = ProductStatusSearchOptions.AvailableAndCall
            };

            singleProductList = await productSearchService.SearchProductsAsync([product], productSearchRequest);
        }
        else
        {
            singleProductList = [];
        }

        ProductXmlOptions productXmlOptions = GetProductXmlOptionsWithXmlSourceSiteUrls(preferredCurrency);

        httpContext.Response.ContentType = "application/xml";
        httpContext.Response.Headers.TryAdd("Content-Disposition", "inline; filename=data.xml");

        await productXmlService.TryGetXmlForProductsAsync(httpContext.Response.Body, singleProductList, productXmlOptions);

        return Results.Empty;
    }

    private static Currency? TryParseCurrencyFromQueryParameters(string? currency)
    {
        if (currency is null) return null;

        return currency switch
        {
            "bgn" or "BGN" => Currency.BGN,
            "eur" or "EUR" => Currency.EUR,
            "usd" or "USD" => Currency.USD,
            _ => null,
        };
    }

    private static ProductXmlOptions GetProductXmlOptionsWithXmlSourceSiteUrls(Currency? preferredCurrency)
    {
        string baseUrl = $"https://portal.mostbg.com";

        ProductXmlOptions productXmlOptions = new()
        {
            ImageFilesBasePath = JoinUrlPath(baseUrl, "api/images/imageFileData"),
            GroupPromotionsBasePath = JoinUrlPath(baseUrl, "api/groupPromotion/html"),
            PromotionGroupsBasePath = JoinUrlPath(baseUrl, "promotionGroupImages"),
            GetPromotionPictureSourceUrlById = id => JoinUrlPath(baseUrl, GetPromotionPictureSourceForXmlSourceSite(id) ?? ""),
            PrefferedPriceCurrency = preferredCurrency,
        };
        return productXmlOptions;
    }

    public static string? GetPromotionPictureSourceForXmlSourceSite(int? promotionPictureId)
    {
        return promotionPictureId switch
        {
            1 => "/img/ProductInfo/PL_1.gif",
            2 => "/img/ProductInfo/PL_2.gif",
            3 => "/img/ProductInfo/PL_3.gif",
            4 => "/img/ProductInfo/PL_4.gif",
            5 => "/img/ProductInfo/PL_5.gif",
            6 => "/img/ProductInfo/PL_6.gif",
            7 => "/img/ProductInfo/PL_7.gif",
            8 => "/img/ProductInfo/PL_8.gif",
            9 => "/img/ProductInfo/PL_9.gif",
            10 => "/img/ProductInfo/PL_10.gif",
            11 => "/img/ProductInfo/PL_11.gif",
            12 => "/img/ProductInfo/PL_12.gif",
            _ => null
        };
    }
}
