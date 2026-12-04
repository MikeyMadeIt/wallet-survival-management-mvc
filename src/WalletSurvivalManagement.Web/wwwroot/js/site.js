const menuButton = document.querySelector(".menu-toggle");
const sidebar = document.querySelector(".sidebar");
const sidebarScrim = document.querySelector(".sidebar-scrim");
const mobileLayout = window.matchMedia("(max-width: 820px)");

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
    const links = document.querySelectorAll("[data-nav-link]");
    let activeLink = null;

    for (const link of links) {
        const route = `/${link.dataset.navController}/${link.dataset.navAction}`.toLowerCase();
        const routeMatch = path === route || path === route.replace(/\/index$/, "") ||
            (route === "/dashboard/index" && (path === "" || path === "/"));
        if ((link.dataset.navController === "Wallet" && routeMatch) ||
            (link.dataset.navController === "Dashboard" && routeMatch &&
             (link.dataset.fragment === fragment || (!fragment && link.dataset.fragment === "")))) {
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
