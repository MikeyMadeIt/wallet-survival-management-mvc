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
    if (themeColor) themeColor.content = theme === "dark" ? "#090b0f" : "#f7f8fa";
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
