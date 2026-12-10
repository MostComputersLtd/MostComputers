import * as groupPromotionsDisplay from "/_content/MOSTComputers.UI.Web.Common/js/Promotion/GroupPromotionsDisplay.js";

if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initEventsAndVisuals);
}
else {
    initEventsAndVisuals();
}

window.addEventListener("pageshow", groupPromotionsDisplay.scrollToUserFocusedElement);

function initEventsAndVisuals() {

    groupPromotionsDisplay.initEvents();
    groupPromotionsDisplay.scrollToUserFocusedElement();
}
