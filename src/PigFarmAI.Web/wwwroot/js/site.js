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
    document.querySelectorAll('form[method="post"]').forEach(form => {
        form.addEventListener('submit', event => {
            if (event.defaultPrevented) return;
            if (window.jQuery && window.jQuery.fn.valid && !window.jQuery(form).valid()) return;
            const submitBtn = form.querySelector('button[type="submit"]:not([name="submitAction"])');
            if (submitBtn && !submitBtn.classList.contains('is-submitting')) {
                submitBtn.classList.add('is-submitting');
            }
        });
    });

    const normalize = value => value.toLocaleLowerCase('vi').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').trim();
    if (document.body.dataset.listPage !== 'true') return;

    document.querySelectorAll('main table').forEach((table, index) => {
        const body = table.tBodies[0];
        if (!body) return;
        const rows = Array.from(body.rows).filter(row => !row.querySelector('td[colspan]'));
        if (!rows.length) return;
        if (!table.id) table.id = `farm-table-${index}`;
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
        }
        search.addEventListener('input', () => { page = 0; render(); });
        select.addEventListener('change', () => { page = 0; render(); });
        previous.addEventListener('click', () => { page--; render(); });
        next.addEventListener('click', () => { page++; render(); });
        render();
    });
});
