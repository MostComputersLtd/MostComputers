const navbarContainerId = "navbarContainer";
const navbarScrollableItemsContainerId = "navbarScrollableItemsContainer";
const navbarTogglerButtonId = "navbarTogglerButton";

const navbarScrollableItemsContainerExpandedClass = "expanded";

if (document.readyState === "loading") {
    document.addEventListener("DOMContentLoaded", initEvents);
}
else {
    initEvents();
}

function initEvents() {

    const navbarContainer = document.getElementById(navbarContainerId);
    const navbarTogglerButton = document.getElementById(navbarTogglerButtonId);

    navbarContainer.addEventListener("click", toggleNavbarDisplay);
    navbarTogglerButton.addEventListener("click", toggleNavbarDisplayAndPreventBubbling);
}

function toggleNavbarDisplayAndPreventBubbling(e) {

    e.stopPropagation();
    toggleNavbarDisplay();
}

function toggleNavbarDisplay() {

    const navbarScrollableItemsContainer = document.getElementById(navbarScrollableItemsContainerId);
    const navbarTogglerButton = document.getElementById(navbarTogglerButtonId);

    navbarScrollableItemsContainer.classList.toggle(navbarScrollableItemsContainerExpandedClass);

    navbarTogglerButton.setAttribute(
        "aria-expanded",
        navbarScrollableItemsContainer.classList.contains(navbarScrollableItemsContainerExpandedClass)
    );
}
