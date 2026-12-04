namespace MOSTComputers.UI.Web.Common.Product;

public sealed class ProductDataService
{
    public sealed class Dependencies
    {
        public required Func<int, Task<Models.Product.Models.Product?>> GetProduct { get; init; }
        public required Func<List<int>, Task<List<ProductCharacteristic>>> GetProductCharacteristics { get; init; }
        public required Func<int, Task<List<ProductProperty>>> GetProductProperties { get; init; }
        public required Func<int, Task<List<ProductImageFileData>>> GetProductImages { get; init; }
        public required Func<int, Task<List<int>>> GetGroupPromotionIdsBoundToProduct { get; init; }
        public required Func<List<int>, Task<List<GroupPromotionContent>>> GetGroupPromotions { get; init; }
        public required Func<List<int>, Task<List<IGrouping<int, GroupPromotionImageFileData>>>> GetGroupPromotionImageFiles { get; init; }
        public required Func<int, Task<List<Models.Product.Models.Promotions.Promotion>>> GetActivePromotionsForProduct { get; init; }
        public required Func<string, int?, Task<List<SearchStringPartOriginData>?>> GetSearchStringPartsAndDataAboutTheirOrigin { get; init; }
        public required Func<decimal, Currency, Currency, Task<OneOf<decimal, OneOf.Types.NotFound>>> ChangeCurrency { get; init; }
        public required Func<decimal, int, decimal> AddVATToPrice { get; init; }
        public required Func<
            string?,
            IGrouping<int, GroupPromotionImageFileData>?,
            Func<GroupPromotionImageFileData, string>,
            string?> ChangeLegacyPromotionUrls { get; init; }

        public required Func<ProductImageFileData, string> GetProductImageUrl { get; init; }
        public required Func<GroupPromotionImageFileData, string> GetGroupPromotionImageUrl { get; init; }
        public required Func<GroupPromotionContent, string> GetGroupPromotionHtmlUrl { get; init; }
    }
}
