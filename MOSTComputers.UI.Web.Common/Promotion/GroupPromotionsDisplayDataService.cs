using MOSTComputers.Models.Product.Models.Promotions.Groups;
using MOSTComputers.Services.ProductRegister.Services.Promotions.Groups.Contracts;
using static MOSTComputers.UI.Web.Common.Promotion.GroupPromotionsDisplay;

namespace MOSTComputers.UI.Web.Common.Promotion;

public sealed class GroupPromotionsDisplayDataService
{
    public sealed class Dependancies
    {
        public int? DisplayedGroupId { get; set; }
        public int? FocusedPromotionId { get; set; } 

        public required Func<GroupPromotionImageFileData, string> GetGroupPromotionImageUrl { get; init; }
    }

    public async Task<ComponentData> GetDefaultGroupPromotionsDisplayDataAsync(
        IPromotionGroupService promotionGroupService,
        IGroupPromotionReadService groupPromotionService,
        IGroupPromotionImageFileDataService groupPromotionImageFileDataService,
        IGroupPromotionProductBindingsService groupPromotionProductBindingsService,
        Dependancies dependancies)
    {
        Dictionary<PromotionGroup, List<GroupPromotionWithImageFileData>> groupPromotionDatas = [];
        List<GroupPromotionWithImageFileData> defaultGroupPromotionDatas = [];

        List<PromotionGroup> promotionGroups = await promotionGroupService.GetAllAsync();

        List<GroupPromotionContent> groupPromotionContents
            = await groupPromotionService.GetAllActiveAndNotExpiredDuringGivenDateTimeAsync(DateTime.Now);

        List<int> promotionIds = groupPromotionContents.Select(x => x.Id)
            .ToList();

        List<IGrouping<int, GroupPromotionImageFileData>> promotionImageFiles
            = await groupPromotionImageFileDataService.GetAllInPromotionsAsync(promotionIds);

        Dictionary<int, List<int>> relatedProductIds
            = await groupPromotionProductBindingsService.GetAllProductIdsBoundToPromotionsAsync(promotionIds);

        List<IGrouping<int?, GroupPromotionContent>> promotionContentsGrouped = groupPromotionContents
            .GroupBy(x => x.GroupId)
            .ToList();

        foreach (PromotionGroup promotionGroup in promotionGroups)
        {
            if (promotionGroup.IsDefault) continue;

            IEnumerable<GroupPromotionContent>? promotionGroupContent = promotionContentsGrouped
                .FirstOrDefault(x => x.Key == promotionGroup.Id)?
                .OrderBy(x => x.DisplayOrder ?? int.MaxValue);

            if (promotionGroupContent is null) continue;

            groupPromotionDatas.Add(promotionGroup, new());

            List<GroupPromotionWithImageFileData> groupPromotionImageDatas = groupPromotionDatas[promotionGroup];

            foreach (GroupPromotionContent groupPromotionContent in promotionGroupContent)
            {
                IEnumerable<GroupPromotionImageFileData>? imageFilesForPromotion = promotionImageFiles
                    .FirstOrDefault(x => x.Key == groupPromotionContent.Id);

                if (imageFilesForPromotion == null) continue;

                string? modifiedPromotionHtml = groupPromotionService.ChangeLegacyUrlsToNewOnes(
                    groupPromotionContent.HtmlContent,
                    imageFilesForPromotion,
                    dependancies.GetGroupPromotionImageUrl);

                List<int>? promotionRelatedProductIds = relatedProductIds.GetValueOrDefault(groupPromotionContent.Id);

                GroupPromotionWithImageFileData promotionData = new()
                {
                    GroupPromotionContent = groupPromotionContent,
                    ModifiedPromotionHtml = modifiedPromotionHtml,
                    RelatedProductIds = promotionRelatedProductIds
                };

                groupPromotionImageDatas.Add(promotionData);
            }
        }

        IEnumerable<GroupPromotionContent> defaultGroupPromotions = groupPromotionContents
            .Where(x => x.MemberOfDefaultGroup == true)
            .OrderBy(x => x.DefaultGroupPriority);

        foreach (GroupPromotionContent defaultGroupPromotion in defaultGroupPromotions)
        {
            IEnumerable<GroupPromotionImageFileData>? imageFilesForPromotion = promotionImageFiles
                .FirstOrDefault(x => x.Key == defaultGroupPromotion.Id);

            string? modifiedPromotionHtml = groupPromotionService.ChangeLegacyUrlsToNewOnes(
                defaultGroupPromotion.HtmlContent,
                imageFilesForPromotion,
                dependancies.GetGroupPromotionImageUrl);

            List<int>? promotionRelatedProductIds = relatedProductIds.GetValueOrDefault(defaultGroupPromotion.Id);

            GroupPromotionWithImageFileData promotionData = new()
            {
                GroupPromotionContent = defaultGroupPromotion,
                ModifiedPromotionHtml = modifiedPromotionHtml,
                RelatedProductIds = promotionRelatedProductIds,
            };

            defaultGroupPromotionDatas.Add(promotionData);

            if (imageFilesForPromotion == null) continue;
        }

        return new()
        {
            GroupPromotions = groupPromotionDatas,
            DefaultGroupPromotions = defaultGroupPromotionDatas,
            DisplayedGroupId = dependancies.DisplayedGroupId,
            FocusedPromotionId = dependancies.FocusedPromotionId,
        };
    }
}
