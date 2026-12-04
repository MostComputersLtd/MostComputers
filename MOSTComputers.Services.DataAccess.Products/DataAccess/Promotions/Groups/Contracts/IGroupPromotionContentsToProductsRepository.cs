
namespace MOSTComputers.Services.DataAccess.Products.DataAccess.Promotions.Groups.Contracts;

public interface IGroupPromotionContentsToProductsRepository
{
    Task<Dictionary<int, List<int>>> GetAllAsync();
    Task<Dictionary<int, List<int>>> GetAllProductIdsBoundToPromotionsAsync(IEnumerable<int> promotionIds);
    Task<List<int>> GetAllProductIdsBoundToPromotionAsync(int promotionId);
    Task<Dictionary<int, List<int>>> GetAllPromotionIdsBoundToProductsAsync(IEnumerable<int> productIds);
    Task<List<int>> GetAllPromotionIdsBoundToProductAsync(int productId);
    Task UpsertAllAsync(int promotionId, List<int>? relatedProductIds);
}
