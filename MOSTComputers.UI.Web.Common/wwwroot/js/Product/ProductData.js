import * as urlUtils from "../Common/UrlUtils.js";
import * as carouselModule from "../Primitives/Carousel.js";

const copyLinkButtonId = "copyLinkButton";
const copyLinkButtonTextId = "copyLinkButtonText";
const copyLinkButtonCheckmarkId = "copyLinkButtonCheckmark";

const openGroupPromotionRelatedProductsPopupButtonId = "openGroupPromotionRelatedProductsPopupButton";

const carouselIndicatorName = "carouselIndicator";

const copyLinkButtonProductUrlAttribute = "data-product-url";

const carouselIndicatorImageOrHtmlContentUrlAttribute = "data-image-or-html-content-url";
export const openGroupPromotionRelatedProductsPopupButtonGroupPromotionIdsAttribute = "data-related-group-promotion-ids";

const copyLinkButtonCheckedClass = "link-copied";

const htmlContentInCarouselItemClass = "carousel-html-content-item";
const htmlContentInCarouselContainerClass = "carousel-html-content-container";

const htmlContentInCarouselIndicatorItemClass = "carousel-indicator-html-content-item";
const htmlContentInCarouselIndicatorContainerClass = "carousel-indicator-html-content-container";

export function initEventsAndCarouselNavigation(carousel, openGroupPromotionRelatedProductsPopupFunc) {

    const copyLinkButton = document.getElementById(copyLinkButtonId);
    const openGroupPromotionRelatedProductsPopupButton = document.getElementById(openGroupPromotionRelatedProductsPopupButtonId);

    copyLinkButton.addEventListener("click", copyLinkToClipboardAndAnimateCopyButton)

    if (openGroupPromotionRelatedProductsPopupButton) {
        openGroupPromotionRelatedProductsPopupButton.addEventListener("click", openGroupPromotionRelatedProductsPopupFunc)
    }

    if (carousel) {

        const carouselIndicators = carousel.querySelectorAll(`[name='${carouselIndicatorName}']`);

        for (const carouselIndicator of carouselIndicators) {

            carouselIndicator.addEventListener("dblclick", openCarouselIndicatorDataUrlInNewWindow);
        }

        carouselModule.initNavigationEvents(carousel);
    }
}

export async function initCarouselAutoSlideAndHtmlContentAsync(carousel) {

    await carouselModule.initAutoSlideEventsAsync(carousel, true, true);

    await resizeHtmlContentInCarousel(carousel);
}

export function onDocumentVisibilityChange(carousel) {

    if (!carousel) return;

    if (document.hidden) {

        carouselModule.stopAutoSlide(carousel);
    }
    else {
        carouselModule.startAutoSlide(carousel);
    }
}

function openCarouselIndicatorDataUrlInNewWindow(e) {

    const url = e.currentTarget.getAttribute(carouselIndicatorImageOrHtmlContentUrlAttribute);

    urlUtils.openDataUrlInNewWindow(url);
}

export async function waitForHtmlContentInCarousel(carousel) {

    const htmlItemsInCarouselViewport = [...carousel.getElementsByClassName(htmlContentInCarouselItemClass)];

    if (htmlItemsInCarouselViewport.length === 0) return;

    const htmlItemsInCarouselIndicators = [...carousel.getElementsByClassName(htmlContentInCarouselIndicatorItemClass)];

    for (const htmlItem of htmlItemsInCarouselIndicators) {

        const htmlContainer = htmlItem.querySelector(`.${htmlContentInCarouselIndicatorContainerClass}`)

        await carouselModule.waitForAllImagesInContainerToDecode(htmlContainer);
    }

    for (const htmlItem of htmlItemsInCarouselViewport) {

        const htmlContainer = htmlItem.querySelector(`.${htmlContentInCarouselContainerClass}`)

        await carouselModule.waitForAllImagesInContainerToDecode(htmlContainer);
    } 
}

export async function resizeHtmlContentInCarousel(carousel) {

    const htmlItemsInCarouselViewport = [...carousel.getElementsByClassName(htmlContentInCarouselItemClass)];

    if (htmlItemsInCarouselViewport.length === 0) return;

    const htmlItemsInCarouselIndicators = [...carousel.getElementsByClassName(htmlContentInCarouselIndicatorItemClass)];

    for (const htmlItem of htmlItemsInCarouselIndicators) {

        const htmlContainer = htmlItem.querySelector(`.${htmlContentInCarouselIndicatorContainerClass}`)

        await carouselModule.waitForAllImagesInContainerToDecode(htmlContainer);

        const scale = Math.min(
            htmlItem.clientWidth / htmlContainer.scrollWidth,
            htmlItem.clientHeight / htmlContainer.scrollHeight,
            1
        );

        htmlItem.style.width = "inherit";
        htmlContainer.style.transform = `scale(${scale})`;
    }

    for (const htmlItem of htmlItemsInCarouselViewport) {

        const htmlContainer = htmlItem.querySelector(`.${htmlContentInCarouselContainerClass}`)

        await carouselModule.waitForAllImagesInContainerToDecode(htmlContainer);

        const scale = Math.min(
            htmlItem.clientWidth / htmlContainer.scrollWidth,
            htmlItem.clientHeight / htmlContainer.scrollHeight,
            1
        );

        htmlContainer.style.transform = `scale(${scale})`;
    } 
}

async function copyLinkToClipboardAndAnimateCopyButton(e) {

    const productUrl = e.currentTarget.getAttribute(copyLinkButtonProductUrlAttribute);

    const success = copyLinkToClipboard(productUrl);

    if (!success) return;

    const copyLinkButtonText = document.getElementById(copyLinkButtonTextId);
    const copyLinkButtonCheckmark = document.getElementById(copyLinkButtonCheckmarkId);

    if (!copyLinkButtonText || !copyLinkButtonCheckmark) return;

    copyLinkButtonText.classList.add(copyLinkButtonCheckedClass);
    copyLinkButtonCheckmark.classList.add(copyLinkButtonCheckedClass);

    setTimeout(() => removeCopyLinkButtonAnimation(copyLinkButtonText, copyLinkButtonCheckmark), 1000);
}

function removeCopyLinkButtonAnimation(copyLinkButtonText, copyLinkButtonCheckmark) {

    copyLinkButtonText.classList.remove(copyLinkButtonCheckedClass);
    copyLinkButtonCheckmark.classList.remove(copyLinkButtonCheckedClass);
}

async function copyLinkToClipboard(uriRelativeToRoot) {

    const url = new URL(uriRelativeToRoot, window.location.origin).href;

    try {
        await navigator.clipboard.writeText(url);

        return true;
    }
    catch (error) {
        return false;
    }
}
