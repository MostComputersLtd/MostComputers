import * as productData from "/_content/MOSTComputers.UI.Web.Common/js/Product/ProductData.js";

export async function openGroupPromotionRelatedProductsPopup(e) {

    const openGroupPromotionRelatedProductsPopupButton = e.currentTarget;

    const openGroupPromotionRelatedProductsPopupButtonGroupPromotionIds = openGroupPromotionRelatedProductsPopupButton.getAttribute(
        productData.openGroupPromotionRelatedProductsPopupButtonGroupPromotionIdsAttribute);

    const groupPromotionIds = openGroupPromotionRelatedProductsPopupButtonGroupPromotionIds.split(",");

    const relatedPromotionIdsPerPromotion = [];

    for (const groupPromotionId of groupPromotionIds) {

        const uri = `/api/promotionGroup/json/relatedProducts/${groupPromotionId}`;

        const response = await fetch(uri, {
            method: "GET",
            headers: {
                'Accept': 'application/json'
            }
        });

        if (!response.ok) {

            return;
        }

        const relatedProductIds = await response.json();

        const relatedProductIdsSearchResult = relatedProductIds.join(", ");

        relatedPromotionIdsPerPromotion.push(relatedProductIdsSearchResult);
    }

    const printedResult = relatedPromotionIdsPerPromotion.join('\n');

    alert(printedResult);
}
