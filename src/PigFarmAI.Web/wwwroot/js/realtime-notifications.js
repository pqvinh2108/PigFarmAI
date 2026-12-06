(function () {
    'use strict';

    if (typeof window.EventSource === 'undefined') return;
    const bellBtn = document.getElementById('notifBellBtn');
    const toastContainer = document.getElementById('notifToastContainer');
    if (!bellBtn || !toastContainer) return;

    const escapeHtml = (value) => String(value ?? '').replace(/[&<>"']/g, (ch) => ({
        '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;'
    }[ch]));

    function getKindStyle(kind) {
        switch ((kind || '').toUpperCase()) {
            case 'APPROVED':
            case 'QUOTA_UPDATED':
                return { icon: 'bi-check-circle-fill text-success', border: 'border-success' };
            case 'RETURNED':
                return { icon: 'bi-exclamation-triangle-fill text-danger', border: 'border-danger' };
            default:
                return { icon: 'bi-bell-fill text-warning-emphasis', border: 'border-warning' };
        }
    }

    function showToast(ev) {
        const style = getKindStyle(ev.kind);
        const toastEl = document.createElement('div');
        toastEl.className = `toast show shadow bg-white border-0 border-start border-4 ${style.border} mb-2`;
        toastEl.setAttribute('role', 'status');
        toastEl.setAttribute('aria-live', 'polite');
        toastEl.style.minWidth = '310px';
        toastEl.style.maxWidth = '380px';

        const linkHtml = ev.url
            ? `<div class="mt-2"><a href="${escapeHtml(ev.url)}" class="btn btn-xs btn-outline-success py-0 px-2 small fw-semibold">Xem ngay &rarr;</a></div>`
            : '';

        toastEl.innerHTML = `
            <div class="toast-header bg-white border-0 pb-1">
                <i class="bi ${style.icon} me-2"></i>
                <strong class="me-auto text-dark small">${escapeHtml(ev.title || 'Thông báo mới')}</strong>
                <small class="text-muted ms-2">${escapeHtml(ev.time || '')}</small>
                <button type="button" class="btn-close btn-close-sm ms-2" aria-label="Đóng"></button>
            </div>
            <div class="toast-body pt-0 small text-secondary">
                <div>${escapeHtml(ev.message || '')}</div>
                ${linkHtml}
            </div>`;

        const closeBtn = toastEl.querySelector('.btn-close');
        const removeToast = () => {
            toastEl.classList.remove('show');
            setTimeout(() => toastEl.remove(), 200);
        };
        if (closeBtn) closeBtn.addEventListener('click', removeToast);

        toastContainer.prepend(toastEl);
        setTimeout(removeToast, 8000);
    }

    async function refreshBellSummary() {
        try {
            const res = await fetch('/Notifications/Summary', {
                headers: { 'Accept': 'application/json' },
                cache: 'no-store'
            });
            if (!res.ok) return;
            const data = await res.json();

            const icon = document.getElementById('notifBellIcon');
            let badge = document.getElementById('notifBellBadge');
            const count = Number(data.count || 0);

            if (icon) {
                icon.className = count > 0
                    ? 'bi bi-bell-fill text-warning-emphasis fs-6'
                    : 'bi bi-bell text-secondary fs-6';
            }
            if (count > 0) {
                if (!badge) {
                    badge = document.createElement('span');
                    badge.id = 'notifBellBadge';
                    badge.className = 'position-absolute top-0 start-100 translate-middle badge rounded-pill bg-danger';
                    badge.style.fontSize = '0.68rem';
                    bellBtn.appendChild(badge);
                }
                badge.textContent = String(count);
            } else if (badge) {
                badge.remove();
            }

            const menu = document.getElementById('notifDropdownMenu');
            if (menu) {
                const headerHtml = `
                    <li class="px-3 py-2 bg-light border-bottom d-flex justify-content-between align-items-center">
                        <span class="fw-bold text-dark small">
                            <i class="bi bi-bell-fill text-warning-emphasis me-1"></i>
                            ${escapeHtml(data.headerText || 'Thông báo')}
                        </span>
                        <a href="${escapeHtml(data.allUrl || '/PhieuNghiepVu')}" class="small text-decoration-none fw-semibold">
                            Xem tất cả
                        </a>
                    </li>`;

                const items = Array.isArray(data.items) ? data.items : [];
                let bodyHtml;
                if (items.length === 0) {
                    bodyHtml = `
                        <li class="px-3 py-4 text-center text-muted small">
                            <i class="bi bi-check2-circle fs-4 text-success d-block mb-1"></i>
                            ${escapeHtml(data.emptyText || 'Không có thông báo mới.')}
                        </li>`;
                } else {
                    bodyHtml = items.map((item) => `
                        <li class="border-bottom">
                            <a href="${escapeHtml(item.url || '#')}" class="dropdown-item py-2 px-3 text-wrap">
                                <div class="d-flex justify-content-between align-items-center gap-2 mb-1">
                                    <span class="fw-semibold text-dark small">${escapeHtml(item.maPhieu)}</span>
                                    <span class="badge ${escapeHtml(item.badgeClass || 'bg-light text-dark')}" style="font-size: 0.68rem;">${escapeHtml(item.badgeText || '')}</span>
                                </div>
                                <div class="small text-muted">
                                    Lô <strong>${escapeHtml(item.maLo)}</strong> · ${escapeHtml(item.nguoiLap)} · ${escapeHtml(item.thoiGian)}
                                </div>
                            </a>
                        </li>`).join('');
                }
                menu.innerHTML = headerHtml + bodyHtml;
            }
        } catch {
            // Ignore transient network errors.
        }
    }

    function canAutoRefreshCurrentPage() {
        const path = (window.location.pathname || '/').toLowerCase();
        const isMonitorPage = path === '/'
            || path === '/home'
            || path === '/home/index'
            || path === '/phieunghiepvu'
            || path === '/phieunghiepvu/index'
            || path === '/phieunghiepvu/pendingapproval'
            || path.startsWith('/phieunghiepvu/details/')
            || path === '/kehoachcam'
            || path === '/kehoachcam/index'
            || path === '/nhatkyngay'
            || path === '/nhatkyngay/index'
            || path === '/lonuoi'
            || path === '/lonuoi/index'
            || path.startsWith('/lonuoi/details/');

        if (!isMonitorPage) return false;
        if (document.querySelector('.modal.show')) return false;

        const active = document.activeElement;
        if (active && /^(INPUT|TEXTAREA|SELECT)$/.test(active.tagName)) return false;

        return true;
    }

    let refreshTimer = null;
    async function softRefreshMainContent() {
        if (!canAutoRefreshCurrentPage()) return;
        const main = document.querySelector('main');
        if (!main) return;
        try {
            const res = await fetch(window.location.href, {
                headers: { 'X-Requested-With': 'PigFarmLiveRefresh' },
                cache: 'no-store'
            });
            if (!res.ok) return;
            const html = await res.text();
            const doc = new DOMParser().parseFromString(html, 'text/html');
            const freshMain = doc.querySelector('main');
            if (freshMain && canAutoRefreshCurrentPage()) {
                main.innerHTML = freshMain.innerHTML;
            }
        } catch {
            // Ignore transient refresh failures.
        }
    }

    let source = null;
    try {
        source = new EventSource('/Notifications/Stream');
        source.addEventListener('notification', (event) => {
            try {
                const payload = JSON.parse(event.data);
                showToast(payload);
                refreshBellSummary();
                if (refreshTimer) clearTimeout(refreshTimer);
                refreshTimer = setTimeout(softRefreshMainContent, 400);
            } catch {
                // Ignore malformed event.
            }
        });
    } catch {
        // EventSource unavailable.
    }

    window.addEventListener('beforeunload', () => {
        if (source) {
            source.close();
            source = null;
        }
    });
})();
