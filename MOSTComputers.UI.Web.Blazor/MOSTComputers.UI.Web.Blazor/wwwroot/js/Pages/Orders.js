import * as fetchWithAuthRedirect from "../Authentication/FetchWithAuthRedirect.js";
import * as conversionUtils from "../Common/ConversionUtils.js";

const ordersSearchStatusesSelectId = "ordersSearchStatusesSelect";
const ordersSearchClientSelectId = "ordersSearchClientSelect";
const ordersSearchInputId = "ordersSearchInput";

const ordersSearchButtonId = "ordersSearchButton";
const exportPricesButtonId = "exportPricesButton";
const exportXmlButtonId = "exportXmlButton";

const searchResultsContainerId = "searchResultsContainer";
const orderViewContainerId = "orderViewContainer";

const searchResultItemName = "searchResultItem";

const loadingClass = "loading";
const exportButtonDisplayedClass = "displayed";
const searchResultSelectedClass = "search-result-item-selected";

const searchResultItemOrderIdAttribute = "data-order-id";

if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initEvents);
}
else {
    initEvents();
}

function initEvents() {

    const ordersSearchButton = document.getElementById(ordersSearchButtonId);
    const exportPricesButton = document.getElementById(exportPricesButtonId);
    const exportXmlButton = document.getElementById(exportXmlButtonId);

    ordersSearchButton.addEventListener("click", getSearchResultsAndDisplayAsync);
    exportPricesButton.addEventListener("click", exportPricesToXmlAsync);
    exportXmlButton.addEventListener("click", exportOrderToXmlAsync);
}

async function getSearchResultsAndDisplayAsync() {

    const url = "api/components/orders/search";

    const ordersSearchButton = document.getElementById(ordersSearchButtonId);

    let response = null;

    try {
        ordersSearchButton.classList.add(loadingClass);

        const searchOptions = getSearchOptionsFromCurrentData();

        response = await fetch(url, {
            method: "POST",
            headers: {
                'Content-Type': 'application/json',
                'Accept': 'text/html'
            },
            body: JSON.stringify(searchOptions)
        });
    }
    finally {
        ordersSearchButton.classList.remove(loadingClass);
    }

    if (response === null) return;

    const didNotRedirect = fetchWithAuthRedirect.handleAuthRedirect(response);

    if (!didNotRedirect || !response.ok) return;

    const searchResults = await response.text();

    const searchResultsContainer = document.getElementById(searchResultsContainerId);

    searchResultsContainer.innerHTML = searchResults;

    const searchResultItems = [...searchResultsContainer.querySelectorAll(`[name="${searchResultItemName}"]`)];

    for (const searchResultItem of searchResultItems) {

        searchResultItem.addEventListener("click", function(e) {

            const item = e.currentTarget;
            const orderId = item.getAttribute(searchResultItemOrderIdAttribute);

            getOrderByIdAndDisplayAsync(orderId, item.id);
        });
    }
}

async function getOrderByIdAndDisplayAsync(orderId, searchResultElementId = null) {

    const url = `api/components/orders/order/${orderId}`;

    const response = await fetch(url, {
        method: "GET",
        headers: {
            'Accept': 'text/html'
        }
    });

    if (response === null) return;

    const didNotRedirect = fetchWithAuthRedirect.handleAuthRedirect(response);

    if (!didNotRedirect || !response.ok) return;

    if (searchResultElementId != null) {

        const searchResultsContainer = document.getElementById(searchResultsContainerId);

        const selectedElement = searchResultsContainer.querySelector(`.${searchResultSelectedClass}`);

        if (selectedElement != null) {
            selectedElement.classList.remove(searchResultSelectedClass);
        }

        const searchResultElement = document.getElementById(searchResultElementId);

        searchResultElement.classList.add(searchResultSelectedClass);
    }

    const exportPricesButton = document.getElementById(exportPricesButtonId);
    const exportXmlButton = document.getElementById(exportXmlButtonId);

    exportPricesButton.classList.add(exportButtonDisplayedClass);
    exportXmlButton.classList.add(exportButtonDisplayedClass);

    const orderView = await response.text();

    const orderViewContainer = document.getElementById(orderViewContainerId);

    orderViewContainer.innerHTML = orderView;
}

function getSearchOptionsFromCurrentData() {

    const ordersSearchStatusesSelect = document.getElementById(ordersSearchStatusesSelectId);
    const ordersSearchClientSelect = document.getElementById(ordersSearchClientSelectId);
    const ordersSearchInput = document.getElementById(ordersSearchInputId);

    const ordersSearchStatus = conversionUtils.getNumberOrNullFromString(ordersSearchStatusesSelect.value);

    let ordersSearchClientId = null;

    if (ordersSearchClientSelect !== null)
    {
        ordersSearchClientId = conversionUtils.getNumberOrNullFromString(ordersSearchClientSelect.value);
    }

    return {
        OrderStatus: ordersSearchStatus,
        ClientId: ordersSearchClientId,
        UserInputString: ordersSearchInput.value,
    };
}

async function exportPricesToXmlAsync() {

    const searchResultsContainer = document.getElementById(searchResultsContainerId);

    const selectedElement = searchResultsContainer.querySelector(`.${searchResultSelectedClass}`);

    if (selectedElement == null) return;

    const orderId = selectedElement.getAttribute(searchResultItemOrderIdAttribute);

    const url = `api/documents/order/xml/${orderId}/prices`;

    const exportPricesButton = document.getElementById(exportPricesButtonId);

    let response = null;

    try {
        exportPricesButton.classList.add(loadingClass);

        response = await fetch(url, {
            method: "GET",
            headers: {
                'Accept': 'text/html'
            }
        });
    }
    finally {
        exportPricesButton.classList.remove(loadingClass);
    }

    if (response === null) return;

    const didNotRedirect = fetchWithAuthRedirect.handleAuthRedirect(response);

    if (!didNotRedirect || !response.ok) return;

    const fileName = `MOST_XML_ORDER_PRICES_${orderId}`;

    await downloadFile(response, fileName);
}

async function exportOrderToXmlAsync() {

    const searchResultsContainer = document.getElementById(searchResultsContainerId);

    const selectedElement = searchResultsContainer.querySelector(`.${searchResultSelectedClass}`);

    if (selectedElement == null) return;

    const orderId = selectedElement.getAttribute(searchResultItemOrderIdAttribute);

    const url = `api/documents/order/xml/${orderId}`;

    const exportXmlButton = document.getElementById(exportXmlButtonId);

    let response = null;

    try {
        exportXmlButton.classList.add(loadingClass);

        response = await fetch(url, {
            method: "GET",
            headers: {
                'Accept': 'text/html'
            }
        });
    }
    finally {
        exportXmlButton.classList.remove(loadingClass);
    }

    if (response === null) return;

    const didNotRedirect = fetchWithAuthRedirect.handleAuthRedirect(response);

    if (!didNotRedirect || !response.ok) return;

    const fileName = `MOST_XML_ORDER_${orderId}`;

    await downloadFile(response, fileName);
}

async function downloadFile(response, fileName) {

    const blob = await response.blob();

    const link = document.createElement('a');

    link.href = URL.createObjectURL(blob);

    link.download = fileName || 'download';

    link.target = "_blank";
    link.rel = "noopener";

    document.body.appendChild(link);

    link.click();
    link.remove();

    URL.revokeObjectURL(link.href);
}
