import * as carouselModule from "/_content/MOSTComputers.UI.Web.Common/js/Primitives/Carousel.js";
import * as productData from "/_content/MOSTComputers.UI.Web.Common/js/Product/ProductData.js";
import * as productDataCommon from "../Common/ProductDataCommon.js";

if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", onStartOfPage);
} else {
    await onStartOfPage();
}

document.addEventListener("visibilitychange", handleVisibilityChange);
window.addEventListener("resize", handleResize);

async function onStartOfPage() {

    const productDataDialogCarousel = document.querySelector(`[name='${carouselModule.carouselName}']`);

    productData.initEventsAndCarouselNavigation(productDataDialogCarousel, productDataCommon.openGroupPromotionRelatedProductsPopup);

    if (!productDataDialogCarousel) return;

    await productData.initCarouselAutoSlideAndHtmlContentAsync(productDataDialogCarousel);
}

function handleVisibilityChange() {

    const productDataDialogCarousel = document.querySelector(`[name='${carouselModule.carouselName}']`);

    if (!productDataDialogCarousel) return;

    productData.onDocumentVisibilityChange(productDataDialogCarousel);
}

async function handleResize() {

    const productDataDialogCarousel = document.querySelector(`[name='${carouselModule.carouselName}']`);

    if (!productDataDialogCarousel) return;

    await productData.resizeHtmlContentInCarousel(productDataDialogCarousel);
}
