(() => {
    const appShell = document.getElementById('appShell');
    const sidebar = document.getElementById('sidebar');
    const mobileToggle = document.getElementById('sidebarToggle');
    const collapseToggle = document.getElementById('sidebarCollapse');
    const backdrop = document.getElementById('sidebarBackdrop');
    const desktopViewport = window.matchMedia('(min-width: 992px)');

    const closeMobileNavigation = () => {
        sidebar?.classList.remove('sidebar-open');
        appShell?.classList.remove('mobile-nav-open');
        mobileToggle?.setAttribute('aria-expanded', 'false');
    };

    mobileToggle?.addEventListener('click', () => {
        const isOpen = appShell?.classList.toggle('mobile-nav-open') ?? false;
        sidebar?.classList.toggle('sidebar-open', isOpen);
        mobileToggle.setAttribute('aria-expanded', String(isOpen));
    });
    backdrop?.addEventListener('click', closeMobileNavigation);
    sidebar?.querySelectorAll('a').forEach(link => link.addEventListener('click', () => {
        if (!desktopViewport.matches) closeMobileNavigation();
    }));
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape') closeMobileNavigation();
    });

    const setCollapsed = collapsed => {
        appShell?.classList.toggle('sidebar-collapsed', collapsed);
        collapseToggle?.setAttribute('aria-expanded', String(!collapsed));
        collapseToggle?.setAttribute('aria-label', collapsed ? 'Expand navigation' : 'Collapse navigation');
        collapseToggle?.setAttribute('title', collapsed ? 'Expand navigation' : 'Collapse navigation');
        const icon = collapseToggle?.querySelector('i');
        icon?.classList.toggle('bi-layout-sidebar-inset', !collapsed);
        icon?.classList.toggle('bi-layout-sidebar-inset-reverse', collapsed);
        sidebar?.querySelectorAll('.sidebar-nav a').forEach(link => {
            const label = link.querySelector('span')?.textContent?.trim();
            if (collapsed && label) link.setAttribute('title', label);
            else link.removeAttribute('title');
        });
    };

    if (collapseToggle && appShell) {
        let initiallyCollapsed = false;
        try {
            initiallyCollapsed = localStorage.getItem('northstar-sidebar-collapsed') === 'true';
        } catch { }
        setCollapsed(initiallyCollapsed);
        collapseToggle.addEventListener('click', () => {
            const collapsed = !appShell.classList.contains('sidebar-collapsed');
            setCollapsed(collapsed);
            try {
                localStorage.setItem('northstar-sidebar-collapsed', String(collapsed));
            } catch { }
        });
        desktopViewport.addEventListener('change', () => closeMobileNavigation());
    }

    document.querySelectorAll('[data-password-toggle]').forEach(button => {
        button.addEventListener('click', () => {
            const input = document.getElementById(button.dataset.passwordToggle);
            if (!input) return;
            const showPassword = input.type === 'password';
            input.type = showPassword ? 'text' : 'password';
            button.setAttribute('aria-label', showPassword ? 'Hide password' : 'Show password');
            button.setAttribute('aria-pressed', String(showPassword));
            const icon = button.querySelector('i');
            icon?.classList.toggle('bi-eye', !showPassword);
            icon?.classList.toggle('bi-eye-slash', showPassword);
        });
    });

    const topbar = document.querySelector('.topbar');
    if (topbar) {
        const updateTopbarElevation = () => {
            topbar.classList.toggle('topbar-scrolled', window.scrollY > 8);
        };
        updateTopbarElevation();
        window.addEventListener('scroll', updateTopbarElevation, { passive: true });
    }

    document.querySelectorAll('form').forEach(form => form.addEventListener('submit', event => {
        const button = form.querySelector('button[data-loading-text]');
        if (!button || !form.checkValidity()) return;
        const loadingText = button.dataset.loadingText;
        button.disabled = true;
        button.classList.add('btn-loading');
        button.innerHTML = `<span class="spinner-border spinner-border-sm me-2" aria-hidden="true"></span>${loadingText}`;
    }));

    // Seamless infinite horizontal auto-scroll for Category Pills & Topic Strips
    const initCategoryMarquee = (container, itemSelector, options = {}) => {
        if (!container || container.dataset.marqueeReady === 'true') return;
        const allItems = Array.from(container.querySelectorAll(itemSelector));
        const scrollingItems = options.skipFirst
            ? allItems.filter((el, idx) => idx > 0 && !el.classList.contains('is-reset'))
            : allItems;
        if (scrollingItems.length < 4) return;

        container.dataset.marqueeReady = 'true';
        const viewport = document.createElement('div');
        viewport.className = 'lms-marquee-viewport';
        const track = document.createElement('div');
        track.className = options.wideGap ? 'lms-marquee-track is-wide-gap' : 'lms-marquee-track';
        const durationSec = Math.max(22, scrollingItems.length * 2.4);
        track.style.setProperty('--lms-marquee-duration', `${durationSec}s`);

        const insertAnchor = scrollingItems[0];
        container.insertBefore(viewport, insertAnchor);
        scrollingItems.forEach(item => track.appendChild(item));
        scrollingItems.forEach(item => {
            const clone = item.cloneNode(true);
            clone.setAttribute('aria-hidden', 'true');
            clone.tabIndex = -1;
            track.appendChild(clone);
        });
        viewport.appendChild(track);
    };

    initCategoryMarquee(document.querySelector('.catalog-pills-row'), '.catalog-pill', { skipFirst: true });
    initCategoryMarquee(document.querySelector('.kr-strip-links'), '.kr-topic-link', { skipFirst: true, wideGap: true });
    initCategoryMarquee(document.querySelector('.home-strip-links'), '.home-topic-link', { skipFirst: false, wideGap: true });
})();
