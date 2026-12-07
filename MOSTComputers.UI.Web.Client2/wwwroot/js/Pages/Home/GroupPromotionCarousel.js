const carouselIndicatorName = "groupPromotionCarouselIndicator";

const carouselTransitionTimeMsAttribute = "data-custom-carousel-transition-time-ms";
const carouselGoToTransitionTimeMsAttribute = "data-custom-carousel-go-to-transition-time-ms";
const carouselAutoSlideAllowedAttribute = "data-custom-carousel-auto-slide-allowed";
const carouselAutoSlideIntervalIdAttribute = "data-custom-carousel-auto-slide-interval-id";
const carouselAutoSlideIntervalTimeMsAttribute = "data-custom-carousel-auto-slide-interval-time-ms";
const carouselDisplayedItemsAtOnceAttribute = "data-custom-carousel-items-displayed-at-once";
const carouselItemHopsPerMoveAttribute = "data-custom-carousel-item-hops-per-move";

const carouselIndicatorCarouselIdAttribute = "data-indicator-carousel-id";
const carouselIndicatorIndexAttribute = "data-indicator-index";

const carouselItemClass = "custom-carousel-slide";
const activeItemClass = "active-carousel-item";

const carouselIndicatorsListClass = "custom-carousel-indicators";
const activeIndicatorClass = "active-carousel-indicator";

function setDefaultTransitionStyle(element, transitionTimeMs) {

    element.style.transitionProperty = "all"
    element.style.transitionTimingFunction = "ease"
    element.style.transitionDuration = `${transitionTimeMs}ms`
}

export function configureCarouselAutoSlideOnLoad(carouselId) {

    const carousel = document.getElementById(carouselId);

    if (carousel == null) return;

    carousel.addEventListener("mouseenter", onCarouselMouseEnter);
    carousel.addEventListener("mouseleave", onCarouselMouseLeave);

    const carouselIndicators = carousel.querySelectorAll(`[name='${carouselIndicatorName}']`);

    for (const carouselIndicator of carouselIndicators) {

        carouselIndicator.addEventListener("click", onCarouselIndicatorClick);
    }

    startAutoSlide(carousel.id);
}

function onCarouselMouseEnter(e) {

    const carousel = e.currentTarget;

    stopAutoSlide(carousel.id);
}

function onCarouselMouseLeave(e) {

    const carousel = e.currentTarget;

    startAutoSlide(carousel.id);
}

function onCarouselIndicatorClick(e) {

    const carouselIndicator = e.currentTarget;

    const indicatorCarouselIdAttribute = carouselIndicator.getAttribute(carouselIndicatorCarouselIdAttribute);

    const carousel = document.getElementById(indicatorCarouselIdAttribute);

    const indicatorIndexAttribute = carouselIndicator.getAttribute(carouselIndicatorIndexAttribute);
    const indicatorIndex = parseInt(indicatorIndexAttribute);

    goToMultiItem(carousel.id, indicatorIndex);
}

export function startAutoSlide(carouselId) {

    const carousel = document.getElementById(carouselId);

    if (!carousel) return;

    const isAutoSlideAllowedString = carousel.getAttribute(carouselAutoSlideAllowedAttribute);

    const isAutoSlideAllowed = isAutoSlideAllowedString === "true";

    if (!isAutoSlideAllowed) return;

    const existingIntervalId = carousel.getAttribute(carouselAutoSlideIntervalIdAttribute);

    if (existingIntervalId != null) return;

    const intervalMs = carousel.getAttribute(carouselAutoSlideIntervalTimeMsAttribute);

    if (intervalMs == null) return;

    const intervalId = setInterval(() => {
        slideInDirection(carouselId, false)
    },
    intervalMs);

    carousel.setAttribute(carouselAutoSlideIntervalIdAttribute, intervalId);
}

export function stopAutoSlide(carouselId) {

    const carousel = document.getElementById(carouselId);

    if (!carousel) return;

    const intervalId = carousel.getAttribute(carouselAutoSlideIntervalIdAttribute);

    if (!intervalId) return;

    if (intervalId !== null) {
        clearInterval(intervalId);

        carousel.removeAttribute(carouselAutoSlideIntervalIdAttribute);
    }
}

function slideInDirection(carouselId, goBackwards) {

    if (goBackwards) {
        prev(carouselId);
    }
    else {
        next(carouselId);
    }
}

function next(carouselId) {

    const carousel = document.getElementById(carouselId);

    const carouselItems = [...carousel.querySelectorAll(`.${carouselItemClass}`)];

    const transitionTimeMsString = carousel.getAttribute(carouselTransitionTimeMsAttribute);
    const displayedItemsAtOnceString = carousel.getAttribute(carouselDisplayedItemsAtOnceAttribute);
    const itemHopsPerMoveString = carousel.getAttribute(carouselItemHopsPerMoveAttribute);

    const transitionTimeMs = getNumberOrDefaultFromString(transitionTimeMsString);
    const displayedItemsAtOnce = getNumberOrDefaultFromString(displayedItemsAtOnceString, 1);
    const itemHopsPerMove = getNumberOrDefaultFromString(itemHopsPerMoveString, 1);

    const allRelatedItems = getItemsToMoveForward(carouselItems, itemHopsPerMove, displayedItemsAtOnce);

    allRelatedItems.forEach((item, i) => {
        const offset = i;

        item.classList.remove(activeItemClass);

        item.style.transition = "";
        item.style.transform = `translateX(${offset * 100}%)`;
    });

    void carousel.offsetWidth;

    allRelatedItems.forEach((item, i) => {
        const offset = i - itemHopsPerMove;

        if (offset >= 0) {
            item.classList.add(activeItemClass);
        }

        setDefaultTransitionStyle(item, transitionTimeMs);
        item.style.transform = `translateX(${offset * 100}%)`;
    })

    const firstActiveElement = allRelatedItems[itemHopsPerMove];

    setActiveIndicatorForItem(carousel, displayedItemsAtOnce, carouselItems.indexOf(firstActiveElement));

    carousel.setAttribute("aria-activedescendant", firstActiveElement.id);
}

function prev(carouselId) {

    const carousel = document.getElementById(carouselId);

    const carouselItems = [...carousel.querySelectorAll(`.${carouselItemClass}`)];

    const transitionTimeMsString = carousel.getAttribute(carouselTransitionTimeMsAttribute);
    const displayedItemsAtOnceString = carousel.getAttribute(carouselDisplayedItemsAtOnceAttribute);
    const itemHopsPerMoveString = carousel.getAttribute(carouselItemHopsPerMoveAttribute);

    const transitionTimeMs = getNumberOrDefaultFromString(transitionTimeMsString);
    const displayedItemsAtOnce = getNumberOrDefaultFromString(displayedItemsAtOnceString, 1);
    const itemHopsPerMove = getNumberOrDefaultFromString(itemHopsPerMoveString, 1);

    const allRelatedItems = getItemsToMoveBackwards(carouselItems, itemHopsPerMove, displayedItemsAtOnce);

    allRelatedItems.forEach((item, i) => {
        const offset = i - itemHopsPerMove;

        item.classList.remove(activeItemClass);

        item.style.transition = "";
        item.style.transform = `translateX(${offset * 100}%)`;
    });

    void carousel.offsetWidth;

    allRelatedItems.forEach((item, i) => {
        const offset = i;

        if (offset < displayedItemsAtOnce) {
            item.classList.add(activeItemClass);
        }

        setDefaultTransitionStyle(item, transitionTimeMs);
        item.style.transform = `translateX(${offset * 100}%)`;
    });

    const firstActiveElement = allRelatedItems[0];

    setActiveIndicatorForItem(carousel, displayedItemsAtOnce, carouselItems.indexOf(firstActiveElement));

    carousel.setAttribute("aria-activedescendant", firstActiveElement.id);
}

function goToMultiItem(carouselId, firstItemIndex) {

    const carousel = document.getElementById(carouselId);

    const carouselItems = [...carousel.querySelectorAll(`.${carouselItemClass}`)];

    const transitionTimeMsString = carousel.getAttribute(carouselTransitionTimeMsAttribute);
    const goToTransitionTimeMsString = carousel.getAttribute(carouselGoToTransitionTimeMsAttribute);
    const displayedItemsAtOnceString = carousel.getAttribute(carouselDisplayedItemsAtOnceAttribute);

    const transitionTimeMs = getNumberOrDefaultFromString(transitionTimeMsString);
    const goToTransitionTimeMs = getNumberOrDefaultFromString(goToTransitionTimeMsString);
    const displayedItemsAtOnce = getNumberOrDefaultFromString(displayedItemsAtOnceString, 1);

    const actualTransitionTimeMs = goToTransitionTimeMs != 0 ? goToTransitionTimeMs : transitionTimeMs;

    if (carouselItems.length <= 1) return;

    const activeItems = getActiveItemsOrderedLTR(carouselItems);

    activeItems.forEach((item) => {
        item.style.zIndex = 1
    });

    const itemsToShow = [];

    for (var i = 0; i < displayedItemsAtOnce; i++) {
        var itemIndex = firstItemIndex + i;

        if (itemIndex >= carouselItems.length) {
            itemIndex -= carouselItems.length;
        }

        itemsToShow[i] = carouselItems[itemIndex];
    }

    const firstActiveItemIndex = carouselItems.indexOf(activeItems[0]);

    const travelDistance = Math.abs(firstItemIndex - firstActiveItemIndex);

    var moveAmount = Math.min(travelDistance, displayedItemsAtOnce);

    var moveForward = firstItemIndex > firstActiveItemIndex;

    const itemCount = carouselItems.length;

    const pageCount = Math.ceil(itemCount / displayedItemsAtOnce);

    const currentPageIndex = Math.floor(firstActiveItemIndex / displayedItemsAtOnce);

    const targetPageIndex = Math.floor(firstItemIndex / displayedItemsAtOnce);

    const isForwardWrap = currentPageIndex === pageCount - 1 && targetPageIndex === 0;

    const isBackwardWrap = currentPageIndex === 0 && targetPageIndex === pageCount - 1;

    const itemToPageDifference = pageCount * displayedItemsAtOnce - itemCount;

    if (isForwardWrap) {
        moveForward = true;

        const activeItemsThatWillBeVisibleAfter = displayedItemsAtOnce - (itemCount - firstActiveItemIndex);

        moveAmount -= activeItemsThatWillBeVisibleAfter;
    }

    if (isBackwardWrap) {
        moveForward = false;

        const activeItemsThatWillBeVisibleAfter = itemToPageDifference - firstActiveItemIndex;

        moveAmount -= activeItemsThatWillBeVisibleAfter;
    }

    moveAmount = Math.min(moveAmount, displayedItemsAtOnce);
    
    if (moveForward) {

        itemsToShow.forEach((item, i) => {
            const offset = i + moveAmount;

            if (offset < displayedItemsAtOnce) return;

            item.style.zIndex = 2;
            item.style.transition = "";
            item.style.transform = `translateX(${offset * 100}%)`;
        });

        void carousel.offsetWidth;

        activeItems.forEach((item, i) => {
            const offset = i - moveAmount;

            item.classList.remove(activeItemClass);

            setDefaultTransitionStyle(item, actualTransitionTimeMs);
            item.style.transform = `translateX(${offset * 100}%)`;
        });

        itemsToShow.forEach((item, i) => {
            item.classList.add(activeItemClass);

            setDefaultTransitionStyle(item, actualTransitionTimeMs);
            item.style.transform = `translateX(${i * 100}%)`;
        });

        setActiveIndicatorAt(carousel, targetPageIndex);

        return;
    }

    itemsToShow.forEach((item, i) => {
        const offset = i - moveAmount;

        if (offset > 0) return;

        item.style.zIndex = 2;
        item.style.transition = "";
        item.style.transform = `translateX(${offset * 100}%)`;
    });

    void carousel.offsetWidth;

    activeItems.forEach((item, i) => {
        const offset = i + moveAmount;

        item.classList.remove(activeItemClass);

        setDefaultTransitionStyle(item, actualTransitionTimeMs);
        item.style.transform = `translateX(${offset * 100}%)`;
    });

    itemsToShow.forEach((item, i) => {
        item.classList.add(activeItemClass);

        setDefaultTransitionStyle(item, actualTransitionTimeMs);
        item.style.transform = `translateX(${i * 100}%)`;
    });

    setActiveIndicatorAt(carousel, targetPageIndex);
}

function getActiveItemsOrderedLTR(carouselItems) {

    const items = [];

    for (var i = 0; i < carouselItems.length; i++) {

        const item = carouselItems[i];

        if (item.classList.contains(activeItemClass)) {

            items.push(item);
        }
    }

    return items.sort(function (a, b)
    {
        const transformStyleA = a.style.transform;
        const transformStyleB = b.style.transform;

        const percentTransformA = transformStyleA.substring(transformStyleA.indexOf('(') + 1, transformStyleA.indexOf('%'));
        const percentTransformB = transformStyleB.substring(transformStyleB.indexOf('(') + 1, transformStyleB.indexOf('%'));

        return parseFloat(percentTransformA) - parseFloat(percentTransformB);
    });
}

function getItemsToMoveForward(carouselItems, hopsInMove, visibleItems) {

    const items = [];

    const totalItemCount = visibleItems + hopsInMove;

    for (var i = 0; i < carouselItems.length; i++) {

        const item = carouselItems[i];

        if (item.classList.contains(activeItemClass)) {

            items.push(item);
        }
    }

    items.sort(function (a, b) {
        const transformStyleA = a.style.transform;
        const transformStyleB = b.style.transform;

        const percentTransformA = transformStyleA.substring(transformStyleA.indexOf('(') + 1, transformStyleA.indexOf('%'));
        const percentTransformB = transformStyleB.substring(transformStyleB.indexOf('(') + 1, transformStyleB.indexOf('%'));

        return parseFloat(percentTransformA) - parseFloat(percentTransformB);
    });

    const remainingItems = totalItemCount - items.length;

    if (remainingItems <= 0) return items;

    const lastActive = items[items.length - 1];

    const lastItemIndex = carouselItems.indexOf(lastActive);

    for (var i = 1; i <= remainingItems; i++) {
        var nextItemIndex = lastItemIndex + i;

        if (nextItemIndex >= carouselItems.length) {
            nextItemIndex = nextItemIndex - carouselItems.length;
        }

        items.push(carouselItems[nextItemIndex]);
    }

    return items;
}

function getItemsToMoveBackwards(carouselItems, hopsInMove, visibleItems) {

    const items = [];

    const totalItemCount = visibleItems + hopsInMove;

    for (var i = 0; i < carouselItems.length; i++) {

        const item = carouselItems[i];

        if (item.classList.contains(activeItemClass)) {

            items.push(item);
        }
    }

    items.sort(function (a, b) {
        const transformStyleA = a.style.transform;
        const transformStyleB = b.style.transform;

        const percentTransformA = transformStyleA.substring(transformStyleA.indexOf('(') + 1, transformStyleA.indexOf('%'));
        const percentTransformB = transformStyleB.substring(transformStyleB.indexOf('(') + 1, transformStyleB.indexOf('%'));

        return parseFloat(percentTransformB) - parseFloat(percentTransformA);
    });

    const remainingItems = totalItemCount - items.length;

    if (remainingItems <= 0) return items.reverse();

    const lastActive = items[items.length - 1];

    const lastItemIndex = carouselItems.indexOf(lastActive);

    for (var i = 1; i <= remainingItems; i++) {
        var nextItemIndex = lastItemIndex - i;

        if (nextItemIndex < 0) {
            nextItemIndex = nextItemIndex + carouselItems.length;
        }

        items.push(carouselItems[nextItemIndex]);
    }

    return items.reverse();
}

export function resizeCarousel(carouselId, newDisplayedItemsAtOnce) {

    if (isNaN(newDisplayedItemsAtOnce) || isNaN(parseInt(newDisplayedItemsAtOnce))) return;

    const carousel = document.getElementById(carouselId);

    const carouselItems = [...carousel.querySelectorAll(`.${carouselItemClass}`)];

    const displayedItemsAtOnceString = carousel.getAttribute(carouselDisplayedItemsAtOnceAttribute);

    const displayedItemsAtOnce = getNumberOrDefaultFromString(displayedItemsAtOnceString, 1);

    if (displayedItemsAtOnce === newDisplayedItemsAtOnce) return;

    const differenceBetweenOldAndNewItems = newDisplayedItemsAtOnce - displayedItemsAtOnce;

    var activeItems = getActiveItemsOrderedLTR(carouselItems);

    carousel.setAttribute(carouselDisplayedItemsAtOnceAttribute, newDisplayedItemsAtOnce);

    if (differenceBetweenOldAndNewItems > 0) {

        const lastItem = activeItems[activeItems.length - 1];

        var lastItemIndex = carouselItems.indexOf(lastItem);

        for (var i = 1; i <= differenceBetweenOldAndNewItems; i++) {

            lastItemIndex += 1;

            if (lastItemIndex >= carouselItems.length) {
                lastItemIndex = lastItemIndex % carouselItems.length;
            }

            const newItem = carouselItems[lastItemIndex];

            newItem.classList.add(activeItemClass);

            activeItems.push(newItem);
        }
    }
    else {

        for (var i = 0; i > differenceBetweenOldAndNewItems; i--) {

            const itemToRemoveIndex = activeItems.length - 1;

            activeItems[itemToRemoveIndex].classList.remove(activeItemClass);

            activeItems.pop();
        }
    }

    const itemWidthPercent = 100 / newDisplayedItemsAtOnce;

    const itemWidthPercentStyle = `${itemWidthPercent}%`;

    for (var i = 0; i < carouselItems.length; i++) {
        const item = carouselItems[i];

        item.style.transition = "";
        item.style.width = itemWidthPercentStyle;
        item.style.transform = `translateX(${newDisplayedItemsAtOnce * 100}%)`;
    }

    for (var i = 0; i < activeItems.length; i++) {
        const item = activeItems[i];

        item.style.transform = `translateX(${i * 100}%)`;
    }

    const firstActiveItem = activeItems[0];

    const firstActiveItemIndex = carouselItems.indexOf(firstActiveItem);

    const carouselList = carousel.querySelector(`.${carouselIndicatorsListClass}`);

    const indicators = [...carouselList.children];

    if (indicators == null || indicators.length === 0) return;

    const firstIndicator = indicators[0];

    const indicatorPagesCount = Math.ceil(carouselItems.length / newDisplayedItemsAtOnce);

    const targetPageIndex = Math.floor(firstActiveItemIndex / newDisplayedItemsAtOnce);

    firstIndicator.classList.remove(activeIndicatorClass);

    carouselList.innerHTML = "";

    for (var i = 0; i < indicatorPagesCount; i++) {

        const indicator = firstIndicator.cloneNode(true);

        const startIndex = i * newDisplayedItemsAtOnce;

        if (i === targetPageIndex)
        {
            indicator.classList.add(activeIndicatorClass);
        }

        indicator.setAttribute(carouselIndicatorIndexAttribute, startIndex);

        indicator.addEventListener("click", onCarouselIndicatorClick);

        carouselList.appendChild(indicator);
    }
}

function getCarouselIndicators(carousel) {

    const carouselList = carousel.querySelector(`.${carouselIndicatorsListClass}`);

    const carouselIndicators = [...carouselList.children];

    return carouselIndicators;
}

function setActiveIndicatorForItem(carousel, displayedItemsAtOnce, index) {

    const targetPageIndex = Math.floor(index / displayedItemsAtOnce);

    setActiveIndicatorAt(carousel, targetPageIndex);
}

function setActiveIndicatorAt(carousel, index) {

    const carouselIndicators = getCarouselIndicators(carousel);

    if (index < 0 || index >= carouselIndicators.length) return;

    for (var i = 0; i < carouselIndicators.length; i++) {

        const indicator = carouselIndicators[i]

        if (indicator.classList.contains(activeIndicatorClass))
        {
            indicator.classList.remove(activeIndicatorClass);

            break;
        }
    }

    carouselIndicators[index].classList.add(activeIndicatorClass);
}

function getNumberOrDefaultFromString(stringValue, defaultValue = 0) {

    if (stringValue == null && stringValue != "") return defaultValue;

    var output = 0;

    const parsedNumber = parseInt(stringValue);

    if (!isNaN(parsedNumber)) {
        output = parsedNumber;
    }

    return output;
}
