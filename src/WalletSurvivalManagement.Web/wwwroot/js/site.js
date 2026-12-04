const menuButton = document.querySelector(".menu-toggle");
const sidebar = document.querySelector(".sidebar");
const sidebarScrim = document.querySelector(".sidebar-scrim");
const mobileLayout = window.matchMedia("(max-width: 820px)");
const themeToggle = document.querySelector("[data-theme-toggle]");
const balanceToggle = document.querySelector("[data-balance-toggle]");

function applyTheme(theme) {
    document.documentElement.dataset.theme = theme;
    document.documentElement.style.colorScheme = theme;
    const themeColor = document.querySelector('meta[name="theme-color"]');
    if (themeColor) themeColor.content = theme === "dark" ? "#101411" : "#f4f5f1";
    if (themeToggle) {
        const nextTheme = theme === "dark" ? "light" : "dark";
        themeToggle.setAttribute("aria-label", `Switch to ${nextTheme} mode`);
        themeToggle.setAttribute("aria-pressed", String(theme === "dark"));
    }
}

if (themeToggle) {
    applyTheme(document.documentElement.dataset.theme === "dark" ? "dark" : "light");
    themeToggle.addEventListener("click", () => {
        const nextTheme = document.documentElement.dataset.theme === "dark" ? "light" : "dark";
        try { localStorage.setItem("wallet-theme", nextTheme); } catch { }

        const bounds = themeToggle.getBoundingClientRect();
        const originX = bounds.left + bounds.width / 2;
        const originY = bounds.top + bounds.height / 2;
        const radius = Math.hypot(Math.max(originX, innerWidth - originX), Math.max(originY, innerHeight - originY));
        document.documentElement.style.setProperty("--theme-origin-x", `${originX}px`);
        document.documentElement.style.setProperty("--theme-origin-y", `${originY}px`);
        document.documentElement.style.setProperty("--theme-reveal-radius", `${radius}px`);

        if (document.startViewTransition && !matchMedia("(prefers-reduced-motion: reduce)").matches) {
            try {
                const transition = document.startViewTransition(() => applyTheme(nextTheme));
                transition.finished.catch(() => applyTheme(nextTheme));
            } catch {
                applyTheme(nextTheme);
            }
        } else {
            applyTheme(nextTheme);
        }
    });
}

if (balanceToggle) {
    const balanceValue = document.querySelector("[data-balance-value]");
    let isHidden = false;
    try { isHidden = localStorage.getItem("wallet-balance-hidden") === "true"; } catch { }
    const updateBalanceVisibility = () => {
        if (!balanceValue) return;
        balanceValue.textContent = isHidden ? "••••••" : balanceValue.dataset.balanceValue;
        balanceToggle.setAttribute("aria-label", isHidden ? "Show balance" : "Hide balance");
        balanceToggle.setAttribute("aria-pressed", String(isHidden));
        balanceToggle.querySelector("use")?.setAttribute("href", isHidden
            ? balanceToggle.dataset.hideIcon
            : balanceToggle.dataset.showIcon);
    };
    balanceToggle.addEventListener("click", () => {
        isHidden = !isHidden;
        try { localStorage.setItem("wallet-balance-hidden", String(isHidden)); } catch { }
        updateBalanceVisibility();
    });
    updateBalanceVisibility();
}

function setNavigationOpen(isOpen, returnFocus = false) {
    if (!menuButton || !sidebar || !sidebarScrim) return;

    const shouldOpen = mobileLayout.matches && isOpen;
    sidebar.classList.toggle("is-open", shouldOpen);
    sidebar.inert = mobileLayout.matches && !shouldOpen;
    sidebarScrim.hidden = !shouldOpen;
    menuButton.setAttribute("aria-expanded", String(shouldOpen));
    menuButton.setAttribute("aria-label", shouldOpen ? "Close navigation" : "Open navigation");
    document.body.classList.toggle("navigation-open", shouldOpen);

    if (shouldOpen) {
        sidebar.querySelector("a")?.focus();
    } else if (returnFocus) {
        menuButton.focus();
    }
}

if (menuButton && sidebar && sidebarScrim) {
    setNavigationOpen(false);

    menuButton.addEventListener("click", () => {
        setNavigationOpen(menuButton.getAttribute("aria-expanded") !== "true");
    });
    sidebarScrim.addEventListener("click", () => setNavigationOpen(false, true));
    sidebar.addEventListener("click", (event) => {
        if (event.target.closest("a")) setNavigationOpen(false);
    });
    document.addEventListener("keydown", (event) => {
        if (event.key === "Escape" && menuButton.getAttribute("aria-expanded") === "true") {
            setNavigationOpen(false, true);
        }
    });
    mobileLayout.addEventListener("change", () => setNavigationOpen(false));
}

function updateActiveNavigation() {
    const fragment = window.location.hash.slice(1);
    const path = window.location.pathname.replace(/\/$/, "").toLowerCase();
    const isDashboardPage = path === "/" || path === "/dashboard" || path === "/dashboard/index";
    const links = document.querySelectorAll("[data-nav-link]");
    let activeLink = null;

    for (const link of links) {
        const route = `/${link.dataset.navController}/${link.dataset.navAction}`.toLowerCase();
        const routeMatch = path === route || path === route.replace(/\/index$/, "") ||
            (route === "/dashboard/index" && (path === "" || path === "/"));
        const controllerPath = `/${link.dataset.navController}`.toLowerCase();
        const routePageMatch = link.dataset.navController !== "Dashboard" &&
            (routeMatch || path.startsWith(`${controllerPath}/`));
        const dashboardSectionMatch = isDashboardPage && fragment && link.dataset.fragment === fragment;
        const dashboardHomeMatch = isDashboardPage && !fragment && link.dataset.navController === "Dashboard" && link.dataset.fragment === "";
        if (routePageMatch || dashboardSectionMatch || dashboardHomeMatch) {
            activeLink = link;
        }
    }

    for (const link of links) {
        const isActive = link === activeLink;
        link.classList.toggle("is-active", isActive);
        if (isActive) link.setAttribute("aria-current", "page");
        else link.removeAttribute("aria-current");
    }
}

updateActiveNavigation();
window.addEventListener("hashchange", updateActiveNavigation);

// Progressive enhancement for every date field. The named control continues to
// submit an ISO yyyy-MM-dd value, so MVC binding and GET filters remain intact.
const dateInputs = document.querySelectorAll('input[type="date"]');
const iconSprite = document.querySelector('meta[name="lucide-sprite"]')?.content ?? "/images/lucide-icons.svg";
let activeCalendar = null;

const toIsoDate = (date) => `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
const fromIsoDate = (value) => {
    const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value ?? "");
    return match ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])) : null;
};
const formatDate = (date) => date ? new Intl.DateTimeFormat("en-PH", { month: "short", day: "numeric", year: "numeric" }).format(date) : "Select a date";

function initializeDatePicker(input) {
    const isRequired = input.required;
    const min = input.getAttribute("min") ?? "";
    const max = input.getAttribute("max") ?? "";
    input.dataset.dateRequired = String(isRequired);
    input.dataset.dateMin = min;
    input.dataset.dateMax = max;
    input.required = false;
    input.removeAttribute("min");
    input.removeAttribute("max");

    const wrapper = document.createElement("div");
    wrapper.className = "date-picker-control";
    input.parentNode.insertBefore(wrapper, input);
    wrapper.append(input);
    input.classList.add("date-input-native");
    input.setAttribute("aria-hidden", "true");
    input.tabIndex = -1;

    const trigger = document.createElement("button");
    trigger.type = "button";
    trigger.className = "date-picker-trigger";
    trigger.id = `${input.id || input.name.replaceAll(".", "_")}Picker`;
    trigger.setAttribute("aria-haspopup", "dialog");
    trigger.setAttribute("aria-expanded", "false");
    trigger.setAttribute("aria-label", `Choose ${input.labels?.[0]?.textContent?.trim() || "date"}`);
    trigger.innerHTML = `<span data-date-label>${formatDate(fromIsoDate(input.value))}</span><svg class="icon" aria-hidden="true"><use href="${iconSprite}#calendar-days"></use></svg>`;
    wrapper.append(trigger);

    input.labels?.forEach(label => {
        if (label.htmlFor === input.id) label.htmlFor = trigger.id;
    });

    const errorHost = input.closest(".form-field") ?? wrapper.parentElement;
    let error = errorHost.querySelector(`[data-valmsg-for="${CSS.escape(input.name)}"]`);
    if (!error) {
        error = document.createElement("span");
        error.className = "field-error";
        error.id = `${trigger.id}Error`;
        error.hidden = true;
        wrapper.after(error);
    }
    trigger.setAttribute("aria-describedby", error.id || `${trigger.id}Error`);
    if (!error.id) error.id = `${trigger.id}Error`;

    const popover = document.createElement("div");
    popover.className = "date-picker-popover";
    popover.setAttribute("role", "dialog");
    popover.setAttribute("aria-label", "Choose a date");
    popover.hidden = true;
    popover.innerHTML = `<div class="calendar-header"><button type="button" class="calendar-nav" data-calendar-prev aria-label="Previous month"><svg class="icon" aria-hidden="true"><use href="${iconSprite}#chevron-left"></use></svg></button><h2 class="calendar-month" data-calendar-month></h2><button type="button" class="calendar-nav" data-calendar-next aria-label="Next month"><svg class="icon" aria-hidden="true"><use href="${iconSprite}#chevron-right"></use></svg></button></div><div class="calendar-weekdays" aria-hidden="true">${["S", "M", "T", "W", "T", "F", "S"].map((day, index) => `<span class="calendar-weekday">${day}<span class="visually-hidden">${["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"][index]}</span></span>`).join("")}</div><div class="calendar-days" role="grid" aria-label="Calendar dates"></div>`;
    document.body.append(popover);

    let month = fromIsoDate(input.value) ?? new Date();
    let activeDate = fromIsoDate(input.value) ?? new Date(month.getFullYear(), month.getMonth(), 1);
    month = new Date(month.getFullYear(), month.getMonth(), 1);

    const isAllowed = (date) => {
        const value = toIsoDate(date);
        return (!min || value >= min) && (!max || value <= max);
    };
    const daysGrid = popover.querySelector("[data-calendar-days]") ?? popover.querySelector(".calendar-days");
    const monthTitle = popover.querySelector("[data-calendar-month]");
    const renderMonth = (focusDate = null) => {
        monthTitle.textContent = new Intl.DateTimeFormat("en", { month: "long", year: "numeric" }).format(month);
        daysGrid.replaceChildren();
        const first = new Date(month.getFullYear(), month.getMonth(), 1);
        const gridStart = new Date(first.getFullYear(), first.getMonth(), 1 - first.getDay());
        const selected = fromIsoDate(input.value);
        for (let index = 0; index < 42; index++) {
            const date = new Date(gridStart.getFullYear(), gridStart.getMonth(), gridStart.getDate() + index);
            const iso = toIsoDate(date);
            const day = document.createElement("button");
            day.type = "button";
            day.className = "calendar-day";
            day.textContent = String(date.getDate());
            day.dataset.date = iso;
            day.setAttribute("aria-label", new Intl.DateTimeFormat("en", { dateStyle: "full" }).format(date));
            if (date.getMonth() !== month.getMonth()) day.classList.add("is-outside");
            if (iso === toIsoDate(new Date())) day.classList.add("is-today");
            if (iso === input.value) {
                day.classList.add("is-selected");
                day.setAttribute("aria-selected", "true");
            }
            day.disabled = !isAllowed(date);
            day.tabIndex = iso === toIsoDate(focusDate ?? activeDate) && !day.disabled ? 0 : -1;
            day.addEventListener("click", () => {
                input.value = iso;
                input.dispatchEvent(new Event("input", { bubbles: true }));
                input.dispatchEvent(new Event("change", { bubbles: true }));
                trigger.querySelector("[data-date-label]").textContent = formatDate(date);
                trigger.removeAttribute("aria-invalid");
                error.textContent = "";
                error.hidden = true;
                activeDate = date;
                closeCalendar(true);
            });
            day.addEventListener("keydown", (event) => {
                const offsets = { ArrowLeft: -1, ArrowRight: 1, ArrowUp: -7, ArrowDown: 7, Home: -date.getDay(), End: 6 - date.getDay() };
                if (event.key === "PageUp" || event.key === "PageDown") {
                    event.preventDefault();
                    month = new Date(month.getFullYear(), month.getMonth() + (event.key === "PageUp" ? -1 : 1), 1);
                    activeDate = new Date(month.getFullYear(), month.getMonth(), Math.min(activeDate.getDate(), new Date(month.getFullYear(), month.getMonth() + 1, 0).getDate()));
                    renderMonth(activeDate);
                    daysGrid.querySelector(`[data-date="${toIsoDate(activeDate)}"]:not(:disabled)`)?.focus();
                    return;
                }
                if (event.key in offsets) {
                    event.preventDefault();
                    activeDate = new Date(date.getFullYear(), date.getMonth(), date.getDate() + offsets[event.key]);
                    if (activeDate.getMonth() !== month.getMonth()) month = new Date(activeDate.getFullYear(), activeDate.getMonth(), 1);
                    renderMonth(activeDate);
                    daysGrid.querySelector(`[data-date="${toIsoDate(activeDate)}"]:not(:disabled)`)?.focus();
                }
            });
            daysGrid.append(day);
        }
    };

    const placeCalendar = () => {
        const bounds = trigger.getBoundingClientRect();
        const width = Math.min(312, innerWidth - 24);
        const height = popover.offsetHeight || 350;
        let left = Math.min(Math.max(12, bounds.left), innerWidth - width - 12);
        let top = bounds.bottom + 8;
        if (top + height > innerHeight - 12 && bounds.top - height - 8 >= 12) top = bounds.top - height - 8;
        top = Math.max(12, Math.min(top, innerHeight - height - 12));
        popover.style.left = `${left}px`;
        popover.style.top = `${top}px`;
    };
    const closeCalendar = (returnFocus = false) => {
        popover.classList.remove("is-open");
        trigger.setAttribute("aria-expanded", "false");
        window.setTimeout(() => { popover.hidden = true; }, 150);
        if (activeCalendar === popover) activeCalendar = null;
        if (returnFocus) trigger.focus();
    };
    const openCalendar = () => {
        if (activeCalendar && activeCalendar !== popover) activeCalendar._close?.();
        activeCalendar = popover;
        const selected = fromIsoDate(input.value) ?? new Date();
        month = new Date(selected.getFullYear(), selected.getMonth(), 1);
        activeDate = selected;
        renderMonth(selected);
        popover.hidden = false;
        placeCalendar();
        requestAnimationFrame(() => {
            popover.classList.add("is-open");
            daysGrid.querySelector(`[data-date="${toIsoDate(selected)}"]:not(:disabled)`)?.focus();
        });
        trigger.setAttribute("aria-expanded", "true");
    };
    popover._close = closeCalendar;
    popover.querySelector("[data-calendar-prev]").addEventListener("click", () => { month = new Date(month.getFullYear(), month.getMonth() - 1, 1); renderMonth(); });
    popover.querySelector("[data-calendar-next]").addEventListener("click", () => { month = new Date(month.getFullYear(), month.getMonth() + 1, 1); renderMonth(); });
    trigger.addEventListener("click", () => popover.hidden ? openCalendar() : closeCalendar());
    trigger.addEventListener("keydown", (event) => { if (event.key === "ArrowDown") { event.preventDefault(); openCalendar(); } });
    popover.addEventListener("keydown", (event) => { if (event.key === "Escape") { event.preventDefault(); closeCalendar(true); } });
    document.addEventListener("pointerdown", (event) => {
        if (!popover.hidden && !popover.contains(event.target) && !trigger.contains(event.target)) closeCalendar();
    });
    window.addEventListener("resize", () => { if (!popover.hidden) placeCalendar(); });
    window.addEventListener("scroll", () => { if (!popover.hidden) placeCalendar(); }, true);

    input.form?.addEventListener("submit", (event) => {
        const value = input.value;
        let message = "";
        if (input.dataset.dateRequired === "true" && !value) message = "Choose a date.";
        else if (value && !fromIsoDate(value)) message = "Enter a valid date.";
        else if (value && min && value < min) message = `Choose a date on or after ${formatDate(fromIsoDate(min))}.`;
        else if (value && max && value > max) message = `Choose a date on or before ${formatDate(fromIsoDate(max))}.`;
        if (!message) return;
        event.preventDefault();
        trigger.setAttribute("aria-invalid", "true");
        error.textContent = message;
        error.hidden = false;
        trigger.focus();
    }, true);
}

dateInputs.forEach(initializeDatePicker);

// Replace native select presentation with an accessible custom listbox while
// keeping the original select as the submitted, server-bound form control.
const selectInputs = document.querySelectorAll("select");
let activeSelect = null;

function initializeCustomSelect(select) {
    select.dataset.originalRequired = String(select.required);
    select.dataset.valRequired = select.getAttribute("data-val-required") ?? "";
    select.required = false;
    const wrapper = document.createElement("div");
    wrapper.className = "select-control";
    select.parentNode.insertBefore(wrapper, select);
    wrapper.append(select);
    select.classList.add("select-input-native");
    select.setAttribute("aria-hidden", "true");
    select.tabIndex = -1;

    const trigger = document.createElement("button");
    trigger.type = "button";
    trigger.className = "select-trigger";
    trigger.id = `${select.id || select.name.replaceAll(".", "_")}Custom`;
    trigger.setAttribute("aria-haspopup", "listbox");
    trigger.setAttribute("aria-expanded", "false");
    trigger.setAttribute("aria-label", select.labels?.[0]?.textContent?.trim() || "Choose an option");
    trigger.innerHTML = `<span class="select-trigger-label"></span><svg class="icon" aria-hidden="true"><use href="${iconSprite}#chevron-down"></use></svg>`;
    wrapper.append(trigger);

    select.labels?.forEach(label => {
        if (label.htmlFor === select.id) label.htmlFor = trigger.id;
    });

    const field = select.closest(".form-field");
    const error = field?.querySelector(`[data-valmsg-for="${CSS.escape(select.name)}"]`) ?? null;
    if (error) trigger.setAttribute("aria-describedby", error.id || `${trigger.id}Error`);

    const popover = document.createElement("div");
    popover.className = "select-popover";
    popover.setAttribute("role", "listbox");
    popover.setAttribute("aria-label", select.labels?.[0]?.textContent?.trim() || "Options");
    popover.hidden = true;
    document.body.append(popover);

    const label = trigger.querySelector(".select-trigger-label");
    const options = () => [...select.options];
    const selectedOption = () => select.options[select.selectedIndex] ?? null;
    const syncLabel = () => {
        const selected = selectedOption();
        label.textContent = selected?.textContent?.trim() || "Choose an option";
        trigger.setAttribute("aria-valuetext", label.textContent);
        popover.querySelectorAll(".select-option").forEach((button, index) => {
            const isSelected = options()[index] === selected;
            button.setAttribute("aria-selected", String(isSelected));
            button.querySelector(".select-option-check").hidden = !isSelected;
        });
    };
    const renderOptions = () => {
        popover.replaceChildren();
        options().forEach((option, index) => {
            const item = document.createElement("button");
            item.type = "button";
            item.className = "select-option";
            item.setAttribute("role", "option");
            item.setAttribute("aria-selected", String(option === selectedOption()));
            item.disabled = option.disabled;
            item.dataset.optionIndex = String(index);
            item.innerHTML = `<span></span><svg class="icon select-option-check" aria-hidden="true"><use href="${iconSprite}#check"></use></svg>`;
            item.querySelector("span").textContent = option.textContent.trim();
            item.querySelector(".select-option-check").hidden = option !== selectedOption();
            item.addEventListener("click", () => {
                select.selectedIndex = index;
                select.dispatchEvent(new Event("input", { bubbles: true }));
                select.dispatchEvent(new Event("change", { bubbles: true }));
                trigger.removeAttribute("aria-invalid");
                if (error) { error.textContent = ""; error.hidden = true; }
                syncLabel();
                closeSelect(true);
            });
            popover.append(item);
        });
        syncLabel();
    };
    const placePopover = () => {
        const bounds = trigger.getBoundingClientRect();
        const width = Math.min(Math.max(bounds.width, 220), innerWidth - 24);
        const height = Math.min(popover.scrollHeight || 200, innerHeight - 24);
        let left = Math.min(Math.max(12, bounds.left), innerWidth - width - 12);
        let top = bounds.bottom + 6;
        if (top + height > innerHeight - 12 && bounds.top - height - 6 >= 12) top = bounds.top - height - 6;
        top = Math.max(12, Math.min(top, innerHeight - height - 12));
        popover.style.left = `${left}px`;
        popover.style.top = `${top}px`;
        popover.style.width = `${width}px`;
    };
    const closeSelect = (returnFocus = false) => {
        popover.classList.remove("is-open");
        trigger.setAttribute("aria-expanded", "false");
        window.setTimeout(() => { popover.hidden = true; }, 140);
        if (activeSelect === popover) activeSelect = null;
        if (returnFocus) trigger.focus();
    };
    const openSelect = (focusSelected = true) => {
        if (activeSelect && activeSelect !== popover) activeSelect._close?.();
        activeSelect = popover;
        renderOptions();
        popover.hidden = false;
        placePopover();
        trigger.setAttribute("aria-expanded", "true");
        requestAnimationFrame(() => {
            popover.classList.add("is-open");
            const selected = popover.querySelector('[aria-selected="true"]:not(:disabled)');
            const first = popover.querySelector(".select-option:not(:disabled)");
            (focusSelected ? selected ?? first : first)?.focus();
        });
    };
    popover._close = closeSelect;
    trigger.addEventListener("click", () => popover.hidden ? openSelect() : closeSelect());
    trigger.addEventListener("keydown", event => {
        if (["ArrowDown", "ArrowUp", "Enter", " "].includes(event.key)) {
            event.preventDefault();
            openSelect(event.key !== "ArrowUp");
            if (event.key === "ArrowUp") popover.querySelector(".select-option:not(:disabled):last-of-type")?.focus();
        }
    });
    popover.addEventListener("keydown", event => {
        const items = [...popover.querySelectorAll(".select-option:not(:disabled)")];
        const currentIndex = items.indexOf(document.activeElement);
        let nextIndex = null;
        if (event.key === "ArrowDown") nextIndex = (currentIndex + 1) % items.length;
        else if (event.key === "ArrowUp") nextIndex = (currentIndex - 1 + items.length) % items.length;
        else if (event.key === "Home") nextIndex = 0;
        else if (event.key === "End") nextIndex = items.length - 1;
        else if (event.key === "Escape") { event.preventDefault(); closeSelect(true); return; }
        else if (event.key === "Tab") { closeSelect(); return; }
        if (nextIndex !== null && items.length) { event.preventDefault(); items[nextIndex].focus(); }
    });
    document.addEventListener("pointerdown", event => {
        if (!popover.hidden && !popover.contains(event.target) && !trigger.contains(event.target)) closeSelect();
    });
    window.addEventListener("resize", () => { if (!popover.hidden) placePopover(); });
    window.addEventListener("scroll", () => { if (!popover.hidden) placePopover(); }, true);
    select.addEventListener("change", syncLabel);
    select.form?.addEventListener("reset", () => window.setTimeout(syncLabel));
    select.form?.addEventListener("submit", event => {
        const needsValue = select.dataset.originalRequired === "true";
        if (!needsValue || select.value) return;
        event.preventDefault();
        trigger.setAttribute("aria-invalid", "true");
        if (error) {
            error.textContent = select.dataset.valRequired || "Choose an option.";
            error.hidden = false;
        }
        trigger.focus();
    }, true);

    renderOptions();
}

selectInputs.forEach(initializeCustomSelect);
