'use strict';
document.addEventListener('DOMContentLoaded', () => {
    const prefersReducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
    const sidebar = document.getElementById('appSidebar');
    const toggle = document.getElementById('sidebarToggle');
    const backdrop = document.getElementById('sidebarBackdrop');
    const mobileSidebar = window.matchMedia('(max-width: 991.98px)');

    const syncSidebar = () => {
        if (mobileSidebar.matches) document.body.classList.remove('sidebar-collapsed');
        else {
            sidebar?.classList.remove('show');
            backdrop?.classList.remove('show');
        }
        const expanded = mobileSidebar.matches
            ? sidebar?.classList.contains('show') === true
            : !document.body.classList.contains('sidebar-collapsed');
        toggle?.setAttribute('aria-expanded', String(expanded));
        sidebar?.toggleAttribute('inert', mobileSidebar.matches && !expanded);
        sidebar?.setAttribute('aria-hidden', String(mobileSidebar.matches && !expanded));
    };

    const closeSidebar = () => {
        sidebar?.classList.remove('show');
        backdrop?.classList.remove('show');
        syncSidebar();
    };

    toggle?.addEventListener('click', () => {
        if (mobileSidebar.matches) {
            sidebar?.classList.toggle('show');
            backdrop?.classList.toggle('show');
        } else {
            document.body.classList.toggle('sidebar-collapsed');
        }
        syncSidebar();
    });

    backdrop?.addEventListener('click', closeSidebar);
    document.addEventListener('keydown', event => {
        if (event.key === 'Escape' && mobileSidebar.matches && sidebar?.classList.contains('show')) {
            closeSidebar();
            toggle?.focus();
        }
    });
    mobileSidebar.addEventListener('change', closeSidebar);
    syncSidebar();

    // Subtle KPI count-up for clean numeric cards
    if (!prefersReducedMotion) {
        document.querySelectorAll('.metric-value, .stat-value').forEach(el => {
            const firstNode = el.firstChild;
            if (!firstNode || firstNode.nodeType !== Node.TEXT_NODE) return;
            const rawText = firstNode.textContent?.trim() ?? '';
            if (!/^[\d.,]+$/.test(rawText)) return;
            const hasComma = rawText.includes(',');
            const hasDot = rawText.includes('.');
            let target = NaN;
            let decimals = 0;

            if (hasComma && !hasDot) {
                target = Number(rawText.replace(/,/g, ''));
            } else if (hasDot && !hasComma) {
                const parts = rawText.split('.');
                if (parts.length === 2 && parts[1].length <= 2) {
                    target = Number(rawText);
                    decimals = parts[1].length;
                } else {
                    target = Number(rawText.replace(/\./g, ''));
                }
            } else if (hasComma && hasDot) {
                target = Number(rawText.replace(/,/g, ''));
                const dotParts = rawText.split('.');
                decimals = dotParts[1]?.length ?? 0;
            } else {
                target = Number(rawText);
            }

            if (!Number.isFinite(target) || target <= 0) return;

            const duration = 520;
            const start = performance.now();
            const step = now => {
                const progress = Math.min(1, (now - start) / duration);
                const eased = 1 - Math.pow(1 - progress, 3);
                const current = target * eased;
                if (decimals > 0) {
                    firstNode.textContent = current.toLocaleString('en-US', {
                        minimumFractionDigits: decimals,
                        maximumFractionDigits: decimals
                    }) + ' ';
                } else {
                    firstNode.textContent = Math.round(current).toLocaleString('en-US') + ' ';
                }
                if (progress < 1) {
                    requestAnimationFrame(step);
                } else {
                    firstNode.textContent = rawText + ' ';
                }
            };
            requestAnimationFrame(step);
        });
    }

    // Prevent double-submit on POST forms while respecting jQuery validation
    document.addEventListener('submit', event => {
        const form = event.target;
        if (!form.matches('form[method="post"]')) return;
        if (event.defaultPrevented) return;
        if (window.jQuery && window.jQuery.fn.valid && !window.jQuery(form).valid()) return;
        const submitBtn = event.submitter ?? form.querySelector('button[type="submit"]:not([name="submitAction"])');
        const reviewMessage = submitBtn?.dataset.reviewMessage;
        if (reviewMessage) {
            const details = (submitBtn.dataset.reviewFields ?? '').split(';').filter(Boolean).map(field => {
                const [name, label] = field.split('=');
                const input = form.elements.namedItem(name);
                const value = input instanceof HTMLSelectElement
                    ? (input.value ? input.selectedOptions[0]?.textContent.trim() : '')
                    : input?.value.trim();
                return value ? `${label}: ${value}` : '';
            }).filter(Boolean);
            if (!window.confirm([reviewMessage, ...details].join('\n'))) {
                event.preventDefault();
                return;
            }
        }
        if (form.hasAttribute('data-reopen-day')) {
            const reason = window.prompt('Nhập lý do bỏ chốt nhật ký ngày:');
            if (!reason?.trim()) {
                event.preventDefault();
                if (reason !== null) window.alert('Vui lòng nhập lý do bỏ chốt.');
                return;
            }
            form.elements.lyDo.value = reason.trim();
        }
        if (submitBtn?.name !== 'submitAction') submitBtn?.classList.add('is-submitting');
    });

    const filterForm = document.querySelector('form[data-async-filter]');
    if (filterForm) {
        const resultsOnly = filterForm.hasAttribute('data-filter-results-only');
        const regions = Array.from(document.querySelectorAll('[data-filter-region]'));
        const status = document.createElement('p');
        status.className = 'visually-hidden';
        status.setAttribute('role', 'status');
        filterForm.append(status);
        let request;

        async function updateResults(url, updateHistory = true) {
            request?.abort();
            const pending = new AbortController();
            request = pending;
            regions.forEach(region => region.setAttribute('aria-busy', 'true'));
            status.classList.add('visually-hidden');
            status.textContent = 'Đang cập nhật kết quả…';
            try {
                const response = await fetch(url, {
                    headers: { 'X-PigFarm-Fragment': 'filters' },
                    signal: pending.signal,
                    cache: 'no-store'
                });
                if (pending.signal.aborted) return;
                if (response.redirected) {
                    location.assign(response.url);
                    return;
                }
                if ((!response.ok && response.status !== 400) || response.headers.get('X-PigFarm-Fragment') !== 'filters') {
                    throw new Error('Filter request failed');
                }
                const page = new DOMParser().parseFromString(await response.text(), 'text/html');
                if (pending.signal.aborted) return;
                const nextForm = page.querySelector('form[data-async-filter]');
                const replacements = regions.map(region => page.getElementById(region.id));
                if ((!resultsOnly && !nextForm) || replacements.some(region => !region)) {
                    throw new Error('Missing filter results');
                }

                for (const select of filterForm.querySelectorAll('select[name]')) {
                    const savedValue = resultsOnly
                        ? url.searchParams.get(select.name) ?? ''
                        : nextForm.elements.namedItem(select.name)?.value;
                    if (savedValue !== undefined) {
                        select.value = Array.from(select.options).some(option => option.value === savedValue)
                            ? savedValue : select.options[0]?.value ?? '';
                    }
                }
                for (const date of filterForm.querySelectorAll('input[type="date"][name]')) {
                    date.value = nextForm?.elements.namedItem(date.name)?.value ?? url.searchParams.get(date.name) ?? '';
                }
                regions.forEach((region, index) => {
                    region.replaceChildren(...replacements[index].childNodes);
                    initTables(region);
                });
                if (updateHistory && url.href !== location.href) history.pushState(null, '', url);
                if (!updateHistory) {
                    const activeTab = response.headers.get('X-PigFarm-Active-Tab');
                    const tab = activeTab && document.getElementById(activeTab);
                    if (tab) window.bootstrap?.Tab.getOrCreateInstance(tab).show();
                }
                status.textContent = 'Đã cập nhật kết quả.';
            } catch {
                if (!pending.signal.aborted) {
                    status.classList.remove('visually-hidden');
                    status.textContent = 'Không tải được kết quả. Hãy thử lại.';
                    const retry = document.createElement('button');
                    retry.type = 'button';
                    retry.className = 'btn btn-sm btn-outline-secondary ms-2';
                    retry.textContent = 'Tải lại kết quả';
                    retry.addEventListener('click', () => updateResults(url, updateHistory));
                    status.append(retry);
                }
            } finally {
                if (request === pending) regions.forEach(region => region.removeAttribute('aria-busy'));
            }
        }

        filterForm.addEventListener('submit', event => {
            event.preventDefault();
            const url = new URL(filterForm.action, location.href);
            url.search = new URLSearchParams(new FormData(filterForm)).toString();
            updateResults(url);
        });
        filterForm.addEventListener('change', event => {
            if (event.target.matches('select[name]')) filterForm.requestSubmit();
        });
        filterForm.addEventListener('click', event => {
            const link = event.target.closest('[data-filter-reset]');
            if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            updateResults(new URL(link.href));
        });
        window.addEventListener('popstate', () => updateResults(new URL(location.href), false));
    }

    const normalize = value => value.toLocaleLowerCase('vi').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').trim();
    function initTables(root) {
        if (document.body.dataset.listPage !== 'true') return;
        root.querySelectorAll('table:not([data-server-pagination])').forEach((table, index) => {
        const body = table.tBodies[0];
        if (!body) return;
        const rows = Array.from(body.rows).filter(row => !row.querySelector('td[colspan]'));
        if (!rows.length) return;
        if (!table.id) {
            const region = table.closest('[data-filter-region]');
            const tableIndex = region ? Array.from(region.querySelectorAll('table')).indexOf(table) : index;
            table.id = `${region?.id ?? 'farm'}-table-${tableIndex}`;
        }
        const tools = document.createElement('div');
        tools.className = 'table-tools';
        let search = Array.from(document.querySelectorAll('[data-table-search]')).find(input => input.dataset.tableSearch === table.id);
        if (!search) {
            search = document.createElement('input');
            search.type = 'search';
            search.className = 'form-control';
            search.placeholder = 'Tìm mã, tên hoặc nội dung…';
            tools.append(search);
        }
        search.setAttribute('aria-label', 'Tìm trong danh sách');
        search.setAttribute('aria-controls', table.id);
        const getStatus = row => row.dataset.status || Array.from(row.querySelectorAll('.badge-status')).at(-1)?.textContent.trim() || '';
        const statuses = [...new Set(rows.map(getStatus).filter(Boolean))];
        const select = document.createElement('select');
        select.className = 'form-select';
        select.setAttribute('aria-label', 'Lọc trạng thái');
        select.add(new Option('Tất cả trạng thái', ''));
        statuses.forEach(status => select.add(new Option(status, status)));
        if (statuses.length > 1) tools.append(select);
        const output = document.createElement('output');
        output.setAttribute('aria-live', 'polite');
        tools.append(output);
        const wrapper = table.closest('.table-responsive, .table-responsive-modern') || table;
        wrapper.before(tools);
        const empty = body.insertRow();
        empty.hidden = true;
        const cell = empty.insertCell();
        cell.colSpan = table.tHead?.rows[0]?.cells.length || 6;
        cell.className = 'text-center text-muted py-4';
        cell.textContent = 'Không có kết quả phù hợp. Hãy thử từ khóa hoặc trạng thái khác.';
        const pager = document.createElement('div');
        pager.className = 'table-pagination';
        const previous = document.createElement('button');
        previous.type = 'button';
        previous.textContent = '← Trước';
        const label = document.createElement('span');
        const next = document.createElement('button');
        next.type = 'button';
        next.textContent = 'Sau →';
        pager.append(previous, label, next);
        wrapper.after(pager);
        let page = 0;
        const size = 10;
        function render() {
            const query = normalize(search.value);
            const filtered = rows.filter(row => normalize(row.textContent).includes(query) && (!select.value || getStatus(row) === select.value));
            const pages = Math.max(1, Math.ceil(filtered.length / size));
            page = Math.min(page, pages - 1);
            rows.forEach(row => {
                row.hidden = true;
                row.classList.remove('row-animated');
            });
            filtered.slice(page * size, (page + 1) * size).forEach((row, idx) => {
                row.hidden = false;
                if (!prefersReducedMotion) {
                    row.style.animationDelay = `${Math.min(idx * 25, 200)}ms`;
                    row.classList.add('row-animated');
                }
            });
            empty.hidden = filtered.length !== 0;
            output.textContent = `${filtered.length} / ${rows.length} kết quả`;
            label.textContent = `Trang ${page + 1} / ${pages}`;
            previous.disabled = page === 0;
            next.disabled = page + 1 >= pages;
            pager.hidden = pages <= 1;
            table.dispatchEvent(new Event('farm:table-rendered', { bubbles: true }));
        }
        search.oninput = () => { page = 0; render(); };
        select.addEventListener('change', () => { page = 0; render(); });
        previous.addEventListener('click', () => { page--; render(); });
        next.addEventListener('click', () => { page++; render(); });
        render();
        });
    }

    initTables(document.querySelector('main') ?? document);

    // Natural motion layer + Site-wide AJAX (PJAX) navigation engine
    const navBar = document.createElement('div');
    navBar.className = 'farm-nav-progress';
    navBar.setAttribute('aria-hidden', 'true');
    document.body.appendChild(navBar);

    const startNavProgress = () => {
        if (prefersReducedMotion) return;
        navBar.classList.remove('is-done');
        void navBar.offsetWidth;
        navBar.classList.add('is-loading');
    };

    const finishNavProgress = () => {
        navBar.classList.remove('is-loading');
        navBar.classList.add('is-done');
    };

    const initDynamicContent = root => {
        if (!root) return;

        root.querySelectorAll('.password-toggle-btn').forEach(button => {
            if (button.dataset.pwBound === '1') return;
            button.dataset.pwBound = '1';
            button.addEventListener('click', () => {
                const input = document.getElementById(button.dataset.targetInput);
                if (!input) return;
                const show = input.type === 'password';
                input.type = show ? 'text' : 'password';
                button.setAttribute('aria-label', show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
                button.setAttribute('aria-pressed', String(show));
                const icon = button.querySelector('i');
                if (icon) icon.className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
            });
        });

        if (prefersReducedMotion) return;

        root.querySelectorAll('.stock-track span').forEach(bar => {
            const targetWidth = bar.style.width;
            if (!targetWidth) return;
            bar.style.width = '0%';
            requestAnimationFrame(() => {
                requestAnimationFrame(() => { bar.style.width = targetWidth; });
            });
        });

        // Smoothly animate SVG capacity gauge rings from 0 -> target offset
        root.querySelectorAll('.capacity-gauge-progress[stroke-dashoffset]').forEach(circle => {
            const targetOffset = circle.getAttribute('stroke-dashoffset');
            const total = circle.getAttribute('stroke-dasharray');
            if (!targetOffset || !total) return;
            circle.setAttribute('stroke-dashoffset', total);
            requestAnimationFrame(() => {
                requestAnimationFrame(() => { circle.setAttribute('stroke-dashoffset', targetOffset); });
            });
        });

        // Subtle below-the-fold scroll reveal
        if ('IntersectionObserver' in window) {
            const revealTargets = root.querySelectorAll('.card-modern, .admin-panel, .chart-surface-card');
            const vh = window.innerHeight || 800;
            const observer = new IntersectionObserver((entries, obs) => {
                entries.forEach(entry => {
                    if (!entry.isIntersecting) return;
                    entry.target.classList.add('farm-reveal-visible');
                    entry.target.classList.remove('farm-reveal-pending');
                    obs.unobserve(entry.target);
                });
            }, { threshold: 0.06, rootMargin: '0px 0px -24px 0px' });

            revealTargets.forEach(el => {
                const rect = el.getBoundingClientRect();
                if (rect.top > vh * 0.96) {
                    el.classList.add('farm-reveal-pending');
                    observer.observe(el);
                }
            });
        }
    };

    initDynamicContent(document.getElementById('mainContent') ?? document);
    window.addEventListener('pageshow', finishNavProgress);

    // Site-wide AJAX (PJAX) navigation: swaps #mainContent without reloading Sidebar, Topbar, SSE, or Chatbot
    const mainEl = document.getElementById('mainContent');
    if (mainEl && window.history && typeof window.history.pushState === 'function') {
        let activeAbort = null;
        const excludedPathRe = /^\/(Identity|Account|TroLyAI|Avatar)(\/|$)/i;
        const downloadHintRe = /(Export|Download|Template|Print|File|ExcelTemplate)/i;

        const isAjaxEligibleUrl = urlObj => {
            if (urlObj.origin !== window.location.origin) return false;
            if (excludedPathRe.test(urlObj.pathname) || excludedPathRe.test(window.location.pathname)) return false;
            if (downloadHintRe.test(urlObj.pathname)) return false;
            return true;
        };

        const ensureExternalScript = src => new Promise(resolve => {
            const normalized = new URL(src, window.location.origin).href;
            if (Array.from(document.scripts).some(s => s.src === normalized)) {
                resolve();
                return;
            }
            const s = document.createElement('script');
            s.src = normalized;
            s.onload = () => resolve();
            s.onerror = () => resolve();
            document.head.appendChild(s);
        });

        const executePageScripts = async scriptHost => {
            if (!scriptHost) return;
            const scripts = Array.from(scriptHost.querySelectorAll('script'));
            for (const oldScript of scripts) {
                if (oldScript.src) {
                    await ensureExternalScript(oldScript.src);
                } else if (oldScript.textContent?.trim()) {
                    const pendingCallbacks = [];
                    const origAdd = document.addEventListener.bind(document);
                    document.addEventListener = function (type, listener, options) {
                        if (type === 'DOMContentLoaded' && typeof listener === 'function') {
                            pendingCallbacks.push(listener);
                            return;
                        }
                        return origAdd(type, listener, options);
                    };
                    try {
                        const runner = document.createElement('script');
                        runner.textContent = `(function(){\n${oldScript.textContent}\n})();`;
                        document.body.appendChild(runner);
                        runner.remove();
                    } catch (err) {
                        console.error('AJAX page script error:', err);
                    } finally {
                        document.addEventListener = origAdd;
                    }
                    pendingCallbacks.forEach(cb => {
                        try { cb(); } catch (err) { console.error('AJAX DOMContentLoaded callback error:', err); }
                    });
                }
            }
        };

        const syncStylesheets = fetchedDoc => {
            fetchedDoc.querySelectorAll('head link[rel="stylesheet"][href]').forEach(link => {
                const href = new URL(link.getAttribute('href'), window.location.origin).href;
                const alreadyLoaded = Array.from(document.querySelectorAll('head link[rel="stylesheet"][href]'))
                    .some(existing => new URL(existing.getAttribute('href'), window.location.origin).href === href);
                if (!alreadyLoaded) {
                    const clone = document.createElement('link');
                    clone.rel = 'stylesheet';
                    clone.href = href;
                    document.head.appendChild(clone);
                }
            });
        };

        const syncSidebarActive = fetchedDoc => {
            const currentLinks = document.querySelectorAll('#appSidebar .sidebar-nav .nav-link');
            const fetchedActiveHrefs = new Set(
                Array.from(fetchedDoc.querySelectorAll('#appSidebar .sidebar-nav .nav-link.active'))
                    .map(a => a.getAttribute('href'))
            );
            currentLinks.forEach(link => {
                const isActive = fetchedActiveHrefs.has(link.getAttribute('href'));
                link.classList.toggle('active', isActive);
                if (isActive) link.setAttribute('aria-current', 'page');
                else link.removeAttribute('aria-current');
            });
        };

        const cleanupOpenOverlays = () => {
            document.querySelectorAll('.modal.show').forEach(m => {
                try { bootstrap.Modal.getInstance(m)?.hide(); } catch { /* ignore */ }
            });
            document.querySelectorAll('.modal-backdrop').forEach(b => b.remove());
            document.body.classList.remove('modal-open');
            document.body.style.removeProperty('overflow');
            document.body.style.removeProperty('padding-right');
            closeSidebar();
        };

        const navigateAjax = async (targetUrl, pushHistory = true) => {
            const urlObj = new URL(targetUrl, window.location.origin);
            if (!isAjaxEligibleUrl(urlObj)) {
                startNavProgress();
                window.location.href = urlObj.href;
                return;
            }

            if (activeAbort) activeAbort.abort();
            activeAbort = new AbortController();
            startNavProgress();
            mainEl.classList.add('is-ajax-leaving');

            try {
                const response = await fetch(urlObj.href, {
                    method: 'GET',
                    credentials: 'same-origin',
                    signal: activeAbort.signal,
                    headers: {
                        'X-Requested-With': 'XMLHttpRequest',
                        'Accept': 'text/html'
                    }
                });

                const contentType = response.headers.get('content-type') || '';
                const finalUrl = response.url || urlObj.href;
                const finalUrlObj = new URL(finalUrl, window.location.origin);

                if (!response.ok || !contentType.includes('text/html') || !isAjaxEligibleUrl(finalUrlObj)) {
                    window.location.href = finalUrl;
                    return;
                }

                const html = await response.text();
                const doc = new DOMParser().parseFromString(html, 'text/html');
                const newMain = doc.getElementById('mainContent');
                if (!newMain) {
                    window.location.href = finalUrl;
                    return;
                }

                // Destroy active Chart.js instances before replacing DOM
                if (typeof window.Chart !== 'undefined') {
                    mainEl.querySelectorAll('canvas').forEach(c => {
                        try { window.Chart.getChart(c)?.destroy(); } catch { /* ignore */ }
                    });
                }

                cleanupOpenOverlays();
                syncStylesheets(doc);

                document.title = doc.title || document.title;
                document.body.dataset.listPage = doc.body?.dataset?.listPage || 'false';

                const newHeaderTitle = doc.querySelector('.header-title');
                const curHeaderTitle = document.querySelector('.header-title');
                if (newHeaderTitle && curHeaderTitle) {
                    curHeaderTitle.textContent = newHeaderTitle.textContent;
                }

                syncSidebarActive(doc);

                mainEl.innerHTML = newMain.innerHTML;
                mainEl.classList.remove('is-ajax-leaving');
                mainEl.classList.remove('is-ajax-entering');
                void mainEl.offsetWidth;
                if (!prefersReducedMotion) mainEl.classList.add('is-ajax-entering');

                if (pushHistory && finalUrl !== window.location.href) {
                    window.history.pushState({ pjax: true, url: finalUrl }, '', finalUrl);
                }

                initTables(mainEl);
                initDynamicContent(mainEl);
                await executePageScripts(doc.getElementById('pjaxPageScripts'));

                if (finalUrlObj.hash) {
                    const anchor = document.getElementById(finalUrlObj.hash.slice(1));
                    if (anchor) anchor.scrollIntoView({ behavior: prefersReducedMotion ? 'auto' : 'smooth' });
                } else {
                    window.scrollTo({ top: 0, behavior: 'instant' });
                }
            } catch (err) {
                if (err?.name === 'AbortError') return;
                window.location.href = urlObj.href;
            } finally {
                mainEl.classList.remove('is-ajax-leaving');
                finishNavProgress();
            }
        };

        // Intercept internal link clicks
        document.addEventListener('click', event => {
            const link = event.target.closest('a[href]');
            if (!link || event.defaultPrevented || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey || event.button !== 0) return;
            const rawHref = link.getAttribute('href') || '';
            if (!rawHref || rawHref.startsWith('#') || rawHref.startsWith('javascript:') || rawHref.startsWith('mailto:') || rawHref.startsWith('tel:')) return;
            if (link.hasAttribute('download') || link.target === '_blank' || link.dataset.noAjax === 'true' || link.hasAttribute('data-bs-toggle') || link.hasAttribute('data-ai-widget-ask')) return;
            if (link.closest('[data-no-ajax="true"]')) return;

            const urlObj = new URL(link.href, window.location.origin);
            if (!isAjaxEligibleUrl(urlObj)) {
                if (urlObj.origin === window.location.origin && urlObj.href !== window.location.href) startNavProgress();
                return;
            }
            if (urlObj.pathname === window.location.pathname && urlObj.search === window.location.search && urlObj.hash) return;

            event.preventDefault();
            navigateAjax(urlObj.href, true);
        });

        // Intercept GET filter forms inside #mainContent
        document.addEventListener('submit', event => {
            const form = event.target;
            if (!(form instanceof HTMLFormElement) || event.defaultPrevented) return;
            if ((form.method || 'get').toLowerCase() !== 'get') return;
            if (!mainEl.contains(form) || form.dataset.noAjax === 'true' || form.target === '_blank') return;

            const actionUrl = new URL(form.getAttribute('action') || window.location.href, window.location.origin);
            if (!isAjaxEligibleUrl(actionUrl)) return;

            const params = new URLSearchParams(new FormData(form));
            actionUrl.search = params.toString();
            event.preventDefault();
            navigateAjax(actionUrl.href, true);
        });

        // Handle browser Back / Forward via AJAX
        window.addEventListener('popstate', () => {
            navigateAjax(window.location.href, false);
        });
    }

    // ----------------------------------------------------------------------
    // VND Thousand-Separator Input Formatter (data-vnd-input)
    // Keeps original input hidden with pure numeric value for MVC binding &
    // jQuery Validation, while showing formatted "1.800.000" to the user.
    // ----------------------------------------------------------------------
    function formatVndDigits(raw) {
        const digits = String(raw ?? '').replace(/\D+/g, '').replace(/^0+(?=\d)/, '');
        if (!digits) return '';
        return digits.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
    }

    function normalizeRawDigits(val) {
        if (val === null || val === undefined || val === '') return '';
        const str = String(val).trim();
        const num = Number(str.replace(/,/g, '.'));
        if (Number.isFinite(num) && /^\d+(\.\d+)?$/.test(str.replace(/,/g, '.'))) {
            return String(Math.round(num));
        }
        return str.replace(/\D+/g, '').replace(/^0+(?=\d)/, '');
    }

    function syncVndDisplay(hiddenInput) {
        if (!hiddenInput || !hiddenInput._vndDisplay) return;
        const raw = normalizeRawDigits(hiddenInput.value);
        hiddenInput.value = raw;
        hiddenInput._vndDisplay.value = formatVndDigits(raw);
    }

    function enhanceVndInputs(root) {
        const scope = root || document;
        scope.querySelectorAll('input[data-vnd-input]').forEach(input => {
            if (input.dataset.vndEnhanced === 'true') {
                syncVndDisplay(input);
                return;
            }
            input.dataset.vndEnhanced = 'true';

            const display = document.createElement('input');
            display.type = 'text';
            display.inputMode = 'numeric';
            display.autocomplete = 'off';
            display.className = input.className;
            display.style.fontVariantNumeric = 'tabular-nums';
            if (input.placeholder) display.placeholder = input.placeholder;
            if (input.disabled) display.disabled = true;
            if (input.readOnly) display.readOnly = true;
            if (input.required) display.required = true;
            if (input.getAttribute('aria-label')) {
                display.setAttribute('aria-label', input.getAttribute('aria-label'));
            }

            if (input.id) {
                const displayId = input.id + '__vnd';
                display.id = displayId;
                const label = document.querySelector(`label[for="${CSS.escape(input.id)}"]`);
                if (label) label.setAttribute('for', displayId);
            }

            const initialRaw = normalizeRawDigits(input.value);
            input.type = 'hidden';
            input.value = initialRaw;
            display.value = formatVndDigits(initialRaw);

            input._vndDisplay = display;
            input.insertAdjacentElement('afterend', display);

            function handleVndInput(event) {
                if (event && event.isComposing) return;

                const currentVal = display.value;
                const caret = display.selectionStart ?? currentVal.length;
                const digitsAfter = currentVal.slice(caret).replace(/\D+/g, '').length;
                const raw = currentVal.replace(/\D+/g, '').replace(/^0+(?=\d)/, '');
                const formatted = formatVndDigits(raw);

                if (currentVal !== formatted) {
                    display.value = formatted;
                    let pos = formatted.length;
                    let seen = 0;
                    while (pos > 0 && seen < digitsAfter) {
                        pos--;
                        if (/\d/.test(formatted[pos])) seen++;
                    }
                    try { display.setSelectionRange(pos, pos); } catch { }
                }

                if (input.value !== raw) {
                    input.value = raw;
                    input.dispatchEvent(new Event('input', { bubbles: true }));
                }
            }

            display.addEventListener('input', handleVndInput);
            display.addEventListener('compositionend', handleVndInput);
            display.addEventListener('focus', () => {
                if (display.value === '0') {
                    try { display.select(); } catch { }
                }
            });
        });
    }

    window.PigFarmVnd = {
        format: formatVndDigits,
        init: enhanceVndInputs,
        sync: syncVndDisplay,
        setValue(hiddenInput, value) {
            if (!hiddenInput) return;
            hiddenInput.value = normalizeRawDigits(value);
            syncVndDisplay(hiddenInput);
        }
    };

    enhanceVndInputs(document);

    const vndMain = document.getElementById('mainContent');
    if (vndMain) {
        new MutationObserver(() => enhanceVndInputs(vndMain))
            .observe(vndMain, { childList: true });
    }
});
