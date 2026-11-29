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

    document.querySelectorAll('.password-toggle-btn').forEach(button => button.addEventListener('click', () => {
        const input = document.getElementById(button.dataset.targetInput);
        if (!input) return;
        const show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        button.setAttribute('aria-label', show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
        button.setAttribute('aria-pressed', String(show));
        const icon = button.querySelector('i');
        if (icon) icon.className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
    }));

    // Animate progress/stock bars from 0% -> target width on load
    if (!prefersReducedMotion) {
        const tracks = document.querySelectorAll('.stock-track span');
        tracks.forEach(bar => {
            const targetWidth = bar.style.width;
            if (!targetWidth) return;
            bar.style.width = '0%';
            requestAnimationFrame(() => {
                requestAnimationFrame(() => {
                    bar.style.width = targetWidth;
                });
            });
        });

        // Subtle KPI count-up for clean numeric cards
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
});
