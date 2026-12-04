import * as fetchWithAuthRedirect from "../../Authentication/FetchWithAuthRedirect.js";
import * as antiforgeryUtils from "../../Common/AntiforgeryUtils.js";
import * as common from "./Common.js";
import * as promotionEditor from "./PromotionEditor.js";
import * as promotionGroupEditor from "./PromotionGroupEditor.js";

if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initEvents);
}
else {
    initEvents();
}

function initEvents()
{
    const searchPromotionButton = document.getElementById(common.searchPromotionButtonId);
    const addPromotionButton = document.getElementById(common.addPromotionButtonId);
    const addPromotionGroupButton = document.getElementById(common.addPromotionGroupButtonId);

    searchPromotionButton.addEventListener("click", searchGroupPromotions);
    addPromotionButton.addEventListener("click", openGroupPromotionEditor);
    addPromotionGroupButton.addEventListener("click", openPromotionGroupEditorPopup);
}

export async function searchGroupPromotions() {

    const searchOptions = getGroupPromotionSearchOptionsFromCurrentData();

    const response = await fetch("api/components/promotionGroups/search", {
        method: "POST",
        headers: {
            'Content-Type': "application/json",
            'Accept': "text/html",
            [antiforgeryUtils.antiforgeryHeaderName]: antiforgeryUtils.getAntiforgeryTokenValue()
        },
        body: JSON.stringify(searchOptions)
    });

    if (response == null) return;

    const didNotRedirect = fetchWithAuthRedirect.handleAuthRedirect(response);

    if (!didNotRedirect || !response.ok) return;

    const searchResultHtml = await response.text();

    const promotionListContainer = document.getElementById(common.promotionListContainerId);

    promotionListContainer.innerHTML = searchResultHtml;

    const promotionListItems = [...promotionListContainer.querySelectorAll(`[name='${common.promotionListItemsName}']`)];

    for (const promotionListItem of promotionListItems) {

        promotionListItem.addEventListener("click", () => openPromotionGroupEditorFromListItem(promotionListItem));
    }
}

function getGroupPromotionSearchOptionsFromCurrentData() {

    const searchInput = document.getElementById(common.promotionSearchInputId);
    const groupSelect = document.getElementById(common.groupSelectId);
    const onlyActiveCheckbox = document.getElementById(common.onlyActiveCheckboxId);

    const searchInputValue = searchInput.value;
    const groupSelectValue = common.getIntegerOrNullFromString(groupSelect.value);
    const activeOnlyValue = onlyActiveCheckbox.checked;

    return {
        SearchData: searchInputValue,
        PromotionGroupId: groupSelectValue,
        ActiveOnly: activeOnlyValue
    };
}

function openGroupPromotionEditor() {
    promotionEditor.openPromotionEditorForPromotion(null);

    deselectAllListItems();
}

function openPromotionGroupEditorPopup() {
    promotionGroupEditor.openPromotionGroupEditorPopup(null);
}

function openPromotionGroupEditorFromListItem(promotionListItem) {

    const promotionIdAttribute = promotionListItem.getAttribute(common.promotionListItemPromotionIdAttribute);

    const promotionId = common.getIntegerOrNullFromString(promotionIdAttribute);

    promotionEditor.openPromotionEditorForPromotion(promotionId); 

    deselectAllListItems();

    promotionListItem.classList.add(common.promotionListItemSelectedClass);
}

function deselectAllListItems() {

    const promotionListContainer = document.getElementById(common.promotionListContainerId);

    const selectedPromotionListItems = [...promotionListContainer.querySelectorAll(
        `.${common.promotionListItemSelectedClass}[name='${common.promotionListItemsName}']`)];

    for (const selectedPromotionListItem of selectedPromotionListItems) {

        selectedPromotionListItem.classList.remove(common.promotionListItemSelectedClass);
    }
}
