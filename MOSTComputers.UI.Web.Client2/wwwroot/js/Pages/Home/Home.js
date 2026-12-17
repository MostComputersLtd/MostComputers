import * as antiforgeryUtils from "/_content/MOSTComputers.UI.Web.Common/js/Common/AntiforgeryUtils.js";
import * as conversionUtils from "/_content/MOSTComputers.UI.Web.Common/js/Common/ConversionUtils.js";
import * as urlUtils from "/_content/MOSTComputers.UI.Web.Common/js/Common/UrlUtils.js";
import * as popup from "/_content/MOSTComputers.UI.Web.Common/js/Primitives/Popup.js";
import * as popupFullScreenButton from "/_content/MOSTComputers.UI.Web.Common/js/Primitives/PopupFullScreenButton.js";
import * as carouselModule from "/_content/MOSTComputers.UI.Web.Common/js/Primitives/Carousel.js";
import * as productData from "/_content/MOSTComputers.UI.Web.Common/js/Product/ProductData.js";
import * as productDataCommon from "../../Common/ProductDataCommon.js";
import * as groupPromotionCarousel from "./GroupPromotionCarousel.js";

const productListId = "productList";

const productDataPopupContainerId = "productDataPopupContainer";
const productDataDialogId = "productDataDialog";
const productDataDialogContentId = "productDataDialogContent"
const productDataDialogCarouselId = "productDataCarousel";
const searchHelpPopupId = "searchHelpPopup";

const groupPromotionsCarouselContainerId = "groupPromotionsCarouselContainer"
const groupPromotionsCarouselId = "groupPromotionsCarousel";

const showSearchHelpPopupButtonId = "showSearchHelpPopupButton";
const searchInputId = "productSearchInput";
const categorySelectId = "productTableCategorySelect";
const manufacturerSelectId = "productTableManufacturerSelect";
const productStatusCheckboxId = "productTableAvaliableOnlyCheckbox";
const sortingButtonId = "productSearchSortingButton";
const sortingOptionsListId = "productSearchSortingOptionsList";

const productSearchDefaultSortingOptionId = "productSearchDefaultSortingOption";
const productSearchDefaultSortingOptionButtonId = "productSearchDefaultSortingOptionButton";

const productSearchPriceAscendingSortingOptionId = "productSearchPriceAscendingSortingOption";
const productSearchPriceAscendingSortingOptionButtonId = "productSearchPriceAscendingSortingOptionButton";

const productSearchPriceDescendingSortingOptionId = "productSearchPriceDescendingSortingOption";
const productSearchPriceDescendingSortingOptionButtonId = "productSearchPriceDescendingSortingOptionButton";

const productSearchPromotionsFirstSortingOptionId = "productSearchPromotionsFirstSortingOption";
const productSearchPromotionsFirstSortingOptionButtonId = "productSearchPromotionsFirstSortingOptionButton";

const productSearchAlphabeticalSortingOptionId = "productSearchAlphabeticalSortingOption";
const productSearchAlphabeticalSortingOptionButtonId = "productSearchAlphabeticalSortingOptionButton";

const downloadXmlButtonId = "downloadXmlButton";
const downloadXmlOptionsListId = "downloadXmlOptionsList";
const downloadXmlForSelectionButtonId = "downloadXmlForSelectionButton" 
const downloadXmlForAllProductsButtonId = "downloadXmlForAllProductsButton" 

const searchButtonId = "productSearchButton";
const searchButtonLoaderId = "productSearchButtonLoader";

const productListItemName = "productListItem";
const itemProductImageName = "productImage";
const itemSearchStringPartNameTextName = "productSearchStringPartNameText";
const itemOpenProductDataPopupButtonName = "openProductDataPopupButton";

const sortingButtonSelectedSortingMethodAttribute = "data-selected-sorting-method";

const itemSearchStringPartNameTextPartNameAttribute = "data-search-string-part";
const itemOpenProductDataPopupButtonProductIdAttribute = "data-product-id";

const loadingClass = "loading";

const optionsListOpenClass = "open";
const sortingListOptionSelectedClass = "selected-sorting-method";

const downloadXmlListOpenClass = "open";

const productListBottomIndicatorId = "productListBottomIndicator";

const ProductSearchSortingOptions = Object.freeze({
    Default: 0,
    PriceDescending: 1,
    PriceAscending: 2,
    PromotionsFirst: 3,
    Alphabetically: 4
});

const throttleSearchMoreTimeoutMilliseconds = 200;

let allowedToStartLoading = false;
let loadingMoreProducts = false;
let lastLoadStartTime = 0;

let currentPageNumber = 1;

const rootMarginForBottomOfPageInPixels = 300;

if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initEvents);
}
else {
    initEvents();
}

window.addEventListener("resize", handleWindowResize);

document.addEventListener("visibilitychange", handleVisibilityChange);

document.addEventListener("click", hideSortingListIfClickedOutsideIt);
document.addEventListener("click", hideDownloadXmlListIfClickedOutsideIt);

function initEvents() {

    const searchHelpPopup = document.getElementById(searchHelpPopupId);

    const showSearchHelpPopupButton = document.getElementById(showSearchHelpPopupButtonId);
    const categorySelect = document.getElementById(categorySelectId);
    const manufacturerSelect = document.getElementById(manufacturerSelectId);
    const searchButton = document.getElementById(searchButtonId);
    const sortingButton = document.getElementById(sortingButtonId);

    const productSearchDefaultSortingOptionButton = document.getElementById(productSearchDefaultSortingOptionButtonId);
    const productSearchPriceAscendingSortingOptionButton = document.getElementById(productSearchPriceAscendingSortingOptionButtonId);
    const productSearchPriceDescendingSortingOptionButton = document.getElementById(productSearchPriceDescendingSortingOptionButtonId);
    const productSearchPromotionsFirstSortingOptionButton = document.getElementById(productSearchPromotionsFirstSortingOptionButtonId);
    const productSearchAlphabeticalSortingOptionButton = document.getElementById(productSearchAlphabeticalSortingOptionButtonId);

    const downloadXmlButton = document.getElementById(downloadXmlButtonId);
    const downloadXmlForSelectionButton = document.getElementById(downloadXmlForSelectionButtonId);
    const downloadXmlForAllProductsButton = document.getElementById(downloadXmlForAllProductsButtonId);

    // const productDataDialogContent = document.getElementById(productDataDialogContentId);

    popup.attachCloseEvents(searchHelpPopup);

    showSearchHelpPopupButton.addEventListener("click", showSearchHelpPopup);
    categorySelect.addEventListener("change", onCategorySelectChanged);
    manufacturerSelect.addEventListener("change", onManufacturerSelectChanged);
    searchButton.addEventListener("click", onSearchButtonClick);
    sortingButton.addEventListener("click", toggleSortingList);

    productSearchDefaultSortingOptionButton.addEventListener("click", onProductSearchDefaultSortingOptionButtonClick);
    productSearchPriceAscendingSortingOptionButton.addEventListener("click", onProductSearchPriceAscendingSortingOptionButtonClick);
    productSearchPriceDescendingSortingOptionButton.addEventListener("click", onProductSearchPriceDescendingSortingOptionButtonClick);
    productSearchPromotionsFirstSortingOptionButton.addEventListener("click", onProductSearchPromotionsFirstSortingOptionButtonClick);
    productSearchAlphabeticalSortingOptionButton.addEventListener("click", onProductSearchAlphabeticalSortingOptionButtonClick);

    downloadXmlButton.addEventListener("click", toggleDownloadXmlList);
    downloadXmlForSelectionButton.addEventListener("click", downloadXmlForSelection)
    downloadXmlForAllProductsButton.addEventListener("click", downloadXmlForAllProducts)

    // productDataDialogContent.addEventListener("click", function (e) {
    //     e.stopPropagation();
    // });

    const productListBottomIndicator = document.getElementById(productListBottomIndicatorId);

    addObserverToSearchMoreProductsWhenWeReachBottom(productListBottomIndicator);

    groupPromotionCarousel.configureCarouselAutoSlideOnLoad(groupPromotionsCarouselId);

    const sizeLevel = getCurrentWindowSizeLevel();

    const carouselDisplayedItemsCount = getCarouselItemCountFromWindowSizeLevel(sizeLevel);

    groupPromotionCarousel.resizeCarousel(groupPromotionsCarouselId, carouselDisplayedItemsCount);
}

function initItemEvents(productListItems) {

    for (const productListItem of productListItems) {

        const itemProductImage = productListItem.querySelector(`[name='${itemProductImageName}']`);
        const itemOpenProductDataPopupButton = productListItem.querySelector(`[name='${itemOpenProductDataPopupButtonName}']`);
        const itemSearchStringPartNameTextElements = productListItem.querySelectorAll(`[name='${itemSearchStringPartNameTextName}']`);

        if (itemProductImage) {
            itemProductImage.addEventListener("dblclick", openImageUrlInNewWindow);
        }

        itemOpenProductDataPopupButton.addEventListener("click", openProductDataDialogWithData);

        for (const itemSearchStringPartNameTextElement of itemSearchStringPartNameTextElements) {
            itemSearchStringPartNameTextElement.addEventListener("click", appendSearchStringPartToSearchInput);
        }
    }
}

function handleVisibilityChange() {

    if (document.hidden) {

        groupPromotionCarousel.stopAutoSlide(groupPromotionsCarouselId);
    }
    else {
        groupPromotionCarousel.startAutoSlide(groupPromotionsCarouselId);
    }

    const productDataPopupContainer = document.getElementById(productDataPopupContainerId);

    const productDataDialog = productDataPopupContainer.querySelector("dialog");

    if (!productDataDialog) return;

    const productDataDialogCarousel = productDataDialog.querySelector(`[name='${carouselModule.carouselName}']`);

    if (!productDataDialogCarousel) return;

    productData.onDocumentVisibilityChange(productDataDialogCarousel);
}

let lastSizeLevel = getCurrentWindowSizeLevel();

async function handleWindowResize() {

    const sizeLevel = getCurrentWindowSizeLevel();

    if (sizeLevel !== lastSizeLevel) {

        const carouselDisplayedItemsCount = getCarouselItemCountFromWindowSizeLevel(sizeLevel);

        groupPromotionCarousel.resizeCarousel(groupPromotionsCarouselId, carouselDisplayedItemsCount);

        lastSizeLevel = sizeLevel;
    }

    const productDataPopupContainer = document.getElementById(productDataPopupContainerId);

    const productDataDialog = productDataPopupContainer.querySelector("dialog");

    if (!productDataDialog) return;

    const productDataDialogCarousel = productDataDialog.querySelector(`[name='${carouselModule.carouselName}']`);

    if (!productDataDialogCarousel) return;

    await productData.resizeHtmlContentInCarousel(productDataDialogCarousel);
}

function addObserverToSearchMoreProductsWhenWeReachBottom(productListBottomIndicator) {

    if (!("IntersectionObserver" in window)) {
        startObserveProductListBottomPolyfill(productListBottomIndicator);

        return;
    }

    let options = {
        root: null,
        rootMargin: `0px 0px ${rootMarginForBottomOfPageInPixels}px 0px`,
        threshold: 0
    };

    let currentIntersectionObserver = new IntersectionObserver(searchMoreProductsWhenScrollToBottom, options);

    currentIntersectionObserver.observe(productListBottomIndicator);
}

async function searchMoreProductsWhenScrollToBottom(entries, observer) {

    if (loadingMoreProducts
        || !entries[0].isIntersecting
        || Date.now() - lastLoadStartTime < throttleSearchMoreTimeoutMilliseconds
        || !allowedToStartLoading)
    {
        return;
    }

    loadingMoreProducts = true;

    lastLoadStartTime = Date.now();

    currentPageNumber++;

    const targetElement = entries[0].target;

    observer.unobserve(targetElement);

    const success = await searchProductsAndAddToTable(currentPageNumber);

    if (!success) {

        currentPageNumber--;
    }

    loadingMoreProducts = false;

    observer.observe(targetElement);
}

function startObserveProductListBottomPolyfill(productListBottomIndicator) {

    const check = trailingThrottle(async function () {

        const rect = productListBottomIndicator.getBoundingClientRect();

        if (rect.top > window.innerHeight + rootMarginForBottomOfPageInPixels
            || !allowedToStartLoading)
        {
            return;
        }

        window.removeEventListener("scroll", check);

        currentPageNumber++;

        const success = await searchProductsAndAddToTable(currentPageNumber);

        if (!success) {

            currentPageNumber--;
        }

        window.addEventListener("scroll", check);

    }, rootMarginForBottomOfPageInPixels);

    window.addEventListener("scroll", check);

    check();
}

function trailingThrottle(callback, delay) {

    let lastCallTime = 0;
    let timer = null;

    return function (...args) {

        const currentTime = Date.now();

        const remainingTimeUntilCall = delay - (currentTime - lastCallTime);

        if (remainingTimeUntilCall <= 0) {

            lastCallTime = currentTime;

            callback.apply(this, args);

            return;
        }

        if (timer) return;

        timer = setTimeout(() => {

            lastCallTime = Date.now();

            timer = null;

            callback.apply(this, args);
        }, remainingTimeUntilCall);
    };
}

function getCurrentWindowSizeLevel() {

    if (window.innerWidth < 576) return 1;
    if (window.innerWidth < 1000) return 2;

    return 3;
}

function getCarouselItemCountFromWindowSizeLevel(windowSizeLevel) {

    switch (windowSizeLevel) {
        case 1: return 1; 
        case 2: return 2;

        case 3:
        default: return 3;
    }
}

function hideSortingListIfClickedOutsideIt(e) {

    const sortingOptionsList = document.getElementById(sortingOptionsListId);
    const sortingButton = document.getElementById(sortingButtonId);

    if (sortingOptionsList.contains(e.target) || sortingButton.contains(e.target)) return;

    sortingOptionsList.classList.remove(optionsListOpenClass);
}

function hideDownloadXmlListIfClickedOutsideIt(e) {

    const downloadXmlOptionsList = document.getElementById(downloadXmlOptionsListId);
    const downloadXmlButton = document.getElementById(downloadXmlButtonId);

    if (downloadXmlOptionsList.contains(e.target) || downloadXmlButton.contains(e.target)) return;

    downloadXmlOptionsList.classList.remove(optionsListOpenClass);
}

async function onCategorySelectChanged() {

    //await onSearchButtonClick();

    await setManufacturersForCategory();
}

async function onManufacturerSelectChanged() {

    await searchProductsAndReplaceInTable();
}

async function onSearchButtonClick() {
    await searchProductsAndDisplaySearchButtonLoader();
}

function onProductSearchDefaultSortingOptionButtonClick() {
    setSortingMethodAndSearchProducts(ProductSearchSortingOptions.Default, productSearchDefaultSortingOptionId);
}

function onProductSearchPriceAscendingSortingOptionButtonClick() {
    setSortingMethodAndSearchProducts(ProductSearchSortingOptions.PriceAscending, productSearchPriceAscendingSortingOptionId);
}

function onProductSearchPriceDescendingSortingOptionButtonClick() {
    setSortingMethodAndSearchProducts(ProductSearchSortingOptions.PriceDescending, productSearchPriceDescendingSortingOptionId);
}

function onProductSearchPromotionsFirstSortingOptionButtonClick() {
    setSortingMethodAndSearchProducts(ProductSearchSortingOptions.PromotionsFirst, productSearchPromotionsFirstSortingOptionId);
}

function onProductSearchAlphabeticalSortingOptionButtonClick() {
    setSortingMethodAndSearchProducts(ProductSearchSortingOptions.Alphabetically, productSearchAlphabeticalSortingOptionId);
}

async function searchProductsAndDisplaySearchButtonLoader(pageNumber = null) {

    const searchButton = document.getElementById(searchButtonId);
    const searchButtonLoader = document.getElementById(searchButtonLoaderId);

    if (searchButton && searchButtonLoader) {
        searchButton.classList.add(loadingClass);
        searchButtonLoader.classList.add(loadingClass);

        searchButton.toggleAttribute("disabled", true);
    }

    await searchProductsAndReplaceInTable(pageNumber);

    if (searchButton && searchButtonLoader) {
        searchButton.classList.remove(loadingClass);
        searchButtonLoader.classList.remove(loadingClass);

        searchButton.toggleAttribute("disabled", false);
    }
}

function showSearchHelpPopup() {

    const dialog = document.getElementById(searchHelpPopupId);

    dialog.showModal();
}

function toggleSortingList() {

    const sortingOptionsList = document.getElementById(sortingOptionsListId);

    if (sortingOptionsList.classList.contains(optionsListOpenClass)) {
        sortingOptionsList.classList.remove(optionsListOpenClass);

        return;
    }

    sortingOptionsList.classList.add(optionsListOpenClass);
}

function toggleDownloadXmlList() {

    const downloadXmlOptionsList = document.getElementById(downloadXmlOptionsListId);

    if (downloadXmlOptionsList.classList.contains(optionsListOpenClass)) {
        downloadXmlOptionsList.classList.remove(optionsListOpenClass);

        return;
    }

    downloadXmlOptionsList.classList.add(optionsListOpenClass);
}

async function setSortingMethodAndSearchProducts(sortingMethod, selectedOptionElementId = null) {

    const sortingButton = document.getElementById(sortingButtonId);

    sortingButton.setAttribute(sortingButtonSelectedSortingMethodAttribute, sortingMethod);

    const selectedOptionsList = document.getElementById(sortingOptionsListId);

    const currentSelectedOptionElement = selectedOptionsList.querySelector(`li.${sortingListOptionSelectedClass}`);

    if (currentSelectedOptionElement != null) {
        currentSelectedOptionElement.classList.remove(sortingListOptionSelectedClass)
    }

    if (selectedOptionElementId != null) {
        const selectedOptionElement = document.getElementById(selectedOptionElementId);

        selectedOptionElement.classList.add(sortingListOptionSelectedClass);
    }

    await searchProductsAndDisplaySearchButtonLoader();

    downloadXmlOptionsList.classList.remove(optionsListOpenClass);
}

async function downloadXmlForSelection() {

    var uri = "/api/product/xml";

    const searchOptions = getProductSearchOptions();

    const xmlSearchOptions = getProductXmlSearchOptions(
        searchOptions.SearchData, searchOptions.CategoryId, searchOptions.ManufacturerId, searchOptions.AvailableOnly);

    const downloadXmlForSelectionButton = document.getElementById(downloadXmlForSelectionButtonId);

    if (downloadXmlForSelectionButton) {
        downloadXmlForSelectionButton.classList.add(loadingClass);
    }

    try {
        const response = await fetch(uri, {
            method: "POST",
            headers: {
                'Content-Type': 'application/json',
                'Accept': 'application/xml',
            },
            body: JSON.stringify(xmlSearchOptions)
        });

        if (response.ok) {
            const currentDate = new Date(Date.now());

            const fileName = "Products_" + getFileNameDateTimeFormatted(currentDate);

            await downloadFile(response, fileName);
        }
    }
    finally {
        downloadXmlForSelectionButton.classList.remove(loadingClass);
    }
}

async function downloadXmlForAllProducts() {

    const uri = "/api/product/xml/all";

    const downloadXmlForAllProductsButton = document.getElementById(downloadXmlForAllProductsButtonId);

    if (downloadXmlForAllProductsButton) {
        downloadXmlForAllProductsButton.classList.add(loadingClass);
    }

    try {
        const response = await fetch(uri, {
            method: "GET",
            headers: {
                'Content-Type': 'application/json',
                'Accept': 'application/xml',
            }
        });

        if (response.ok) {

            const currentDate = new Date(Date.now());

            const fileName = "AllProducts_" + getFileNameDateTimeFormatted(currentDate);

            await downloadFile(response, fileName);
        }
    }
    finally {
        downloadXmlForAllProductsButton.classList.remove(loadingClass);
    }
}

async function downloadFile(response, fileName) {

    const blob = await response.blob();

    const temporaryLink = document.createElement('a');

    temporaryLink.href = URL.createObjectURL(blob);

    temporaryLink.download = fileName;

    temporaryLink.target = "_blank";
    temporaryLink.rel = "noopener";

    document.body.appendChild(temporaryLink);

    temporaryLink.click();
    temporaryLink.remove();

    URL.revokeObjectURL(temporaryLink.href);
}

function getFileNameDateTimeFormatted(date) {

    return date.getFullYear() + '_' +
        addZeroToStartOfSingleDigitValues(date.getMonth() + 1) + '_' +
        addZeroToStartOfSingleDigitValues(date.getDate()) + '_' +
        addZeroToStartOfSingleDigitValues(date.getHours()) + ':' +
        addZeroToStartOfSingleDigitValues(date.getMinutes()) + ':' +
        addZeroToStartOfSingleDigitValues(date.getSeconds());
}

function addZeroToStartOfSingleDigitValues(str) {
    return String(str).padStart(2, "0");
}

async function searchProductsAndReplaceInTable(pageNumber = null) {

    allowedToStartLoading = false;

    const response = await searchProducts(pageNumber);

    if (!response.ok) {
        return;
    }

    const productList = document.getElementById(productListId);

    if (!productList) return;

    if (response.status === 204) {

        productList.innerHTML = "";
    }
    else {
        const productsHtml = await response.text();

        productList.innerHTML = productsHtml;

        const productListItems = productList.querySelectorAll(`[name='${productListItemName}']`);

        initItemEvents(productListItems);
    } 

    currentPageNumber = 1;
    allowedToStartLoading = true;
}

async function searchProductsAndAddToTable(pageNumber = null) {

    const response = await searchProducts(pageNumber);

    if (!response.ok) {
        return false;
    }

    if (response.status === 204) {
        return false;
    }

    const productList = document.getElementById(productListId);

    if (!productList) return false;

    const productsHtml = await response.text();

    const previousItems = productList.querySelectorAll(`[name='${productListItemName}']`);

    productList.insertAdjacentHTML("beforeend", productsHtml);

    const allItems = productList.querySelectorAll(`[name='${productListItemName}']`);

    const newItems = Array.from(allItems).slice(previousItems.length);

    initItemEvents(newItems);

    return true;
}

async function searchProducts(pageNumber = null) {

    const url = "/components/home/search";

    const searchOptions = getProductSearchOptions(pageNumber);

    return await fetch(url, {
        method: "POST",
        headers: {
            "Content-Type": "application/json",
            [antiforgeryUtils.antiforgeryHeaderName]: antiforgeryUtils.getAntiforgeryTokenValue()
        },
        body: JSON.stringify(searchOptions)
    }); 
}

async function setManufacturersForCategory() {

    const categorySelect = document.getElementById(categorySelectId);

    const categoryId = conversionUtils.getNumberOrNullFromString(categorySelect.value);

    let url = "/components/home/search/manufacturers/";

    if (categoryId != null) {

        url += `${categoryId}`;
    }

    const response = await fetch(url, {
        method: "GET",
        headers: {
            "Accept": "application/json"
        }
    });

    if (!response.ok) return;

    const data = await response.json();

    const manufacturerSelect = document.getElementById(manufacturerSelectId);

    for (let i = manufacturerSelect.options.length - 1; i >= 0; i--) {

        if (manufacturerSelect.options[i].value === "") continue;

        manufacturerSelect.remove(i);
    }

    for (const manufacturer of data) {

        const option = document.createElement("option");

        option.value = manufacturer.id;
        option.textContent = manufacturer.displayName;

        manufacturerSelect.appendChild(option);
    }
}

function getProductXmlSearchOptions(searchData, categoryId, manufacturerId, selectAvailableProductsOnly) {

    return {
        SearchData: searchData,
        CategoryId: categoryId,
        ManufacturerId: manufacturerId,
        AvailableOnly: selectAvailableProductsOnly,
    }
}

function getProductSearchOptions(pageNumber = null) {

    const searchInput = document.getElementById(searchInputId);
    const categorySelect = document.getElementById(categorySelectId);
    const manufacturerSelect = document.getElementById(manufacturerSelectId);
    const productStatusCheckbox = document.getElementById(productStatusCheckboxId);
    const sortingButton = document.getElementById(sortingButtonId);

    const searchData = searchInput.value;

    const categoryIdString = categorySelect.value;
    const manufacturerIdString = manufacturerSelect.value;
    const selectAvailableProductsOnlyString = productStatusCheckbox.checked;
    const sortingMethodString = sortingButton.getAttribute(sortingButtonSelectedSortingMethodAttribute);

    const categoryId = conversionUtils.getNumberOrNullFromString(categoryIdString);
    const manufacturerId = conversionUtils.getNumberOrNullFromString(manufacturerIdString);
    const selectAvailableProductsOnly = selectAvailableProductsOnlyString === true;
    const sortingMethod = conversionUtils.getNumberOrNullFromString(sortingMethodString);
    const pageNumberParsed = getNumberOrNull(pageNumber);

    return {
        PageNumber: pageNumberParsed,
        SearchData: searchData,
        CategoryId: categoryId,
        ManufacturerId: manufacturerId,
        AvailableOnly: selectAvailableProductsOnly,
        SortingMethod: sortingMethod,
    };
}

function openImageUrlInNewWindow(e) {

    const imageUrl = e.currentTarget.src;

    urlUtils.openDataUrlInNewWindow(imageUrl);
}

function appendSearchStringPartToSearchInput(e) {

    const itemSearchStringPartNameTextElement = e.currentTarget;

    const searchStringPartName
        = itemSearchStringPartNameTextElement.getAttribute(itemSearchStringPartNameTextPartNameAttribute);

    const searchInput = document.getElementById(searchInputId);

    if (searchInput.value == "") {
        searchInput.value = searchStringPartName;
    }
    else {
        searchInput.value += " " + searchStringPartName;
    }
}

async function openProductDataDialogWithData(e) {

    const itemOpenProductDataPopupButton = e.currentTarget;

    const productId = itemOpenProductDataPopupButton.getAttribute(itemOpenProductDataPopupButtonProductIdAttribute);

    const response = await getProductDataPopup(productId);

    if (!response.ok) return;

    const productDataPopupHtml = await response.text();

    const productDataPopupContainer = document.getElementById(productDataPopupContainerId);

    productDataPopupContainer.innerHTML = productDataPopupHtml;

    const productDataDialog = productDataPopupContainer.querySelector("dialog");

    popup.attachCloseEvents(productDataDialog, onProductDataDialogClose);
    popupFullScreenButton.attachFullScreenButtonEvent(productDataDialog);

    const productDataDialogCarousel = productDataDialog.querySelector(`[name='${carouselModule.carouselName}']`);

    productData.initEventsAndCarouselNavigation(productDataDialogCarousel, productDataCommon.openGroupPromotionRelatedProductsPopup);

    if (productDataDialogCarousel) {
        await productData.waitForHtmlContentInCarousel(productDataDialogCarousel);
    }

    productDataDialog.showModal();

    if (!productDataDialogCarousel) return;

    await productData.initCarouselAutoSlideAndHtmlContentAsync(productDataDialogCarousel);
}

function onProductDataDialogClose(e) {

    const productDataDialog = e.currentTarget;

    const carousel = productDataDialog.querySelector(`[name='${carouselModule.carouselName}']`);

    if (carousel) {

        carouselModule.stopAutoSlide(carousel);
    }
}

async function getProductDataPopup(productId) {

    let url = `/components/home/productDataPopup/${productId}`;

    return await fetch(url,
    {
        method: "GET",
        headers: {
            "Accept": "text/html"
        }
    }); 
}

function getNumberOrNull(numberValue) {
    return typeof numberValue === "number" ? numberValue : null;
}
