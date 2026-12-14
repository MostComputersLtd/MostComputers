using MOSTComputers.Models.Common;
using MOSTComputers.Models.Product.Models;
using MOSTComputers.Models.Product.Models.ProductImages;
using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Services.Currencies.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductImages.Contracts;
using MOSTComputers.Services.ProductRegister.Services.ProductProperties.Contacts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Contracts;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using MOSTComputers.Services.SearchStringOrigin.Models;
using MOSTComputers.Services.SearchStringOrigin.Services.Contracts;
using OneOf;
using OneOf.Types;

namespace MOSTComputers.UI.Web.Common.Product;

public sealed class ProductDataService
{
    public sealed class Dependencies
    {
        public required int ProductId { get; init; }
        public required string ProductPageUrl { get; init; }
        public required string ProductXmlDataUrl { get; init; }
        public required bool ShowProductIdData { get; init; }

        public required Func<Models.Product.Models.Product, string?> GetInfoPromotionPictureUrl { get; init; }
        public required Func<ProductImageFileData, string> GetProductImageUrl { get; init; }
        public required Func<GroupPromotionImageFileData, string> GetGroupPromotionImageUrl { get; init; }
        public required Func<GroupPromotionContent, string> GetGroupPromotionHtmlUrl { get; init; }
    }

    public async Task<ProductData.ItemData?> GetDefaultProductDataAsync(
        IProductService productService,
        IProductCharacteristicService productCharacteristicService,
        IProductPropertyCrudService productPropertyService,
        IProductImageFileReadService productImageFileService,
        IPromotionService promotionService,
        IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        IGroupPromotionReadService groupPromotionService,
        IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        ISearchStringOriginService searchStringOriginService,
        ICurrencyConversionService currencyConversionService,
        ICurrencyVATService currencyVATService,
        Dependencies dependancies)
    {
        int productId = dependancies.ProductId;

        Models.Product.Models.Product? product = await productService.GetByIdAsync(productId);

        if (product == null)
        {
            return null;
        }

        List<ProductData.ProductPropertyDisplayData> propertiesInData = await GetDefaultProductPropertiesFromProductDataAsync(
            productId, product.CategoryId, productCharacteristicService, productPropertyService);

        List<ProductData.ProductImageDisplayData> productImagesInData = new();

        List<ProductImageFileData> productImageFileNameInfos = await productImageFileService.GetAllInProductAsync(product.Id);

        foreach (ProductImageFileData imageFileNameInfo in productImageFileNameInfos)
        {
            if (imageFileNameInfo.FileName is null) continue;

            ProductData.ProductImageDisplayData productImageDisplayData = new()
            {
                ImageSrc = dependancies.GetProductImageUrl(imageFileNameInfo),
            };

            productImagesInData.Add(productImageDisplayData);
        }

        List<ProductData.ProductRelatedGroupPromotionDisplayData> productRelatedGroupPromotions
            = await GetDefaultProductRelatedGroupPromotionsAsync(
                groupPromotionProductBindingsService,
                groupPromotionService,
                groupPromotionImageFileDataService,
                dependancies.GetGroupPromotionImageUrl,
                dependancies.GetGroupPromotionHtmlUrl,
                productId);

        string? infoPromotionPictureUrl = dependancies.GetInfoPromotionPictureUrl(product);

        List<Models.Product.Models.Promotions.Promotion> productPromotions
            = await GetDefaultProductPromotionsAsync(promotionService, product);

        List<SearchStringPartOriginData>? productSearchStringParts
            = await searchStringOriginService.GetSearchStringPartsAndDataAboutTheirOriginAsync(product.SearchString, product.CategoryId);

        ProductData.ProductPriceData? productPriceData = await GetDefaultProductPriceDataAsync(
            currencyConversionService, currencyVATService, product);

        return new ProductData.ItemData
        {
            ProductPagePath = dependancies.ProductPageUrl,
            ProductXmlDataPath = dependancies.ProductXmlDataUrl,
            ShowProductIdData = dependancies.ShowProductIdData,
            Product = product,
            InfoPromotionPictureUrl = infoPromotionPictureUrl,
            PriceData = productPriceData,
            ProductProperties = propertiesInData,
            ProductImages = productImagesInData,
            ProductRelatedGroupPromotions = productRelatedGroupPromotions,
            ProductPromotions = productPromotions,
            ProductSearchStringParts = productSearchStringParts,
        };
    } 

    public async Task<List<ProductData.ProductPropertyDisplayData>> GetDefaultProductPropertiesFromProductDataAsync(
        int productId,
        int? productCategoryId,
        IProductCharacteristicService productCharacteristicService,
        IProductPropertyCrudService productPropertyService)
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

        List<ProductData.ProductPropertyDisplayData> propertiesInData = new();

        foreach (ProductProperty property in productProperties)
        {
            ProductCharacteristic? productCharacteristic = productCharacteristics
                .Find(characteristic => characteristic.Id == property.ProductCharacteristicId);

            if (productCharacteristic == null) continue;

            ProductData.ProductPropertyDisplayData mappedProperty = new()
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

    public async Task<List<ProductData.ProductRelatedGroupPromotionDisplayData>> GetDefaultProductRelatedGroupPromotionsAsync(
        IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        IGroupPromotionReadService groupPromotionService,
        IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        Func<GroupPromotionImageFileData, string> getGroupPromotionImageUrl,
        Func<GroupPromotionContent, string> getGroupPromotionHtmlUrl,
        int productId)
    {
        List<int> groupPromotionIds = await groupPromotionProductBindingsService.GetAllPromotionIdsBoundToProductAsync(productId);

        List<ProductData.ProductRelatedGroupPromotionDisplayData> productRelatedGroupPromotions = new();

        if (groupPromotionIds.Count > 0)
        {
            List<GroupPromotionContent> groupPromotionContents
                = await groupPromotionService.GetByIdsAsync(groupPromotionIds);

            List<IGrouping<int, GroupPromotionImageFileData>> promotionImageFiles
                = await groupPromotionImageFileDataService.GetAllInPromotionsAsync(groupPromotionIds);

            for (int i = 0; i < groupPromotionContents.Count; i++)
            {
                GroupPromotionContent groupPromotionContent = groupPromotionContents[i];

                IGrouping<int, GroupPromotionImageFileData>? imageFilesForPromotion
                    = promotionImageFiles.Find(x => x.Key == groupPromotionContent.Id);

                string? htmlContent = groupPromotionContent.HtmlContent;

                if (string.IsNullOrEmpty(htmlContent)) continue;

                string? modifiedPromotionHtmlContent = groupPromotionService.ChangeLegacyUrlsToNewOnes(
                    groupPromotionContent.HtmlContent,
                    imageFilesForPromotion,
                    getGroupPromotionImageUrl);

                if (string.IsNullOrEmpty(modifiedPromotionHtmlContent)) continue;

                string promotionHtmlUrl = getGroupPromotionHtmlUrl(groupPromotionContent);

                ProductData.ProductRelatedGroupPromotionDisplayData productPromotionDisplayData = new()
                {
                    PromotionId = groupPromotionContent.Id,
                    HtmlContent = modifiedPromotionHtmlContent,
                    HtmlContentUrl = promotionHtmlUrl,
                };

                productRelatedGroupPromotions.Add(productPromotionDisplayData);
            }
        }

        return productRelatedGroupPromotions;
    }

    public async Task<List<Models.Product.Models.Promotions.Promotion>> GetDefaultProductPromotionsAsync(
        IPromotionService promotionService,
        Models.Product.Models.Product product)
    {
        List<Models.Product.Models.Promotions.Promotion> promotions
                    = await promotionService.GetAllActiveForProductAsync(product.Id);

        List<Models.Product.Models.Promotions.Promotion> productPromotions = promotions.Where(x =>
        {
            if (x.Id != product.PromotionPid && x.Id != product.PromotionRid) return false;

            return (x.StartDate is null || x.StartDate <= DateTime.Now)
                && (x.ExpirationDate is null || x.ExpirationDate >= DateTime.Now);
        })
            .ToList();
        return productPromotions;
    } 

    public async Task<ProductData.ProductPriceData?> GetDefaultProductPriceDataAsync(
        ICurrencyConversionService currencyConversionService,
        ICurrencyVATService currencyVATService,
        Models.Product.Models.Product product)
    {
        ProductData.DisplayPrice? displayPrice = null;
        ProductData.DisplayPrice? secondaryDisplayPrice = null;

        if (product.Price is not null && product.Currency is not null)
        {
            OneOf<decimal, NotFound> getPriceInEurResult = await currencyConversionService.ChangeCurrencyAsync(
                product.Price.Value, product.Currency.Value, Currency.EUR);

            OneOf<decimal, NotFound> getPriceInBgnResult = await currencyConversionService.ChangeCurrencyAsync(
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
}
