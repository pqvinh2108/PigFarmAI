'use strict';
document.addEventListener('DOMContentLoaded', () => {
    const sidebar = document.getElementById('appSidebar');
    const toggle = document.getElementById('sidebarToggle');
    const backdrop = document.getElementById('sidebarBackdrop');
    const closeSidebar = () => { sidebar?.classList.remove('show'); backdrop?.classList.remove('show'); toggle?.setAttribute('aria-expanded', 'false'); };
    toggle?.addEventListener('click', () => {
        if (window.innerWidth < 992) {
            sidebar?.classList.toggle('show'); backdrop?.classList.toggle('show');
            toggle.setAttribute('aria-expanded', String(sidebar?.classList.contains('show')));
        } else {
            document.body.classList.toggle('sidebar-collapsed');
            toggle.setAttribute('aria-expanded', String(!document.body.classList.contains('sidebar-collapsed')));
        }
    });
    backdrop?.addEventListener('click', closeSidebar);
    document.addEventListener('keydown', event => { if (event.key === 'Escape') closeSidebar(); });
    document.querySelectorAll('.password-toggle-btn').forEach(button => button.addEventListener('click', () => {
        const input = document.getElementById(button.dataset.targetInput);
        if (!input) return;
        const show = input.type === 'password'; input.type = show ? 'text' : 'password';
        button.setAttribute('aria-label', show ? 'Ẩn mật khẩu' : 'Hiện mật khẩu');
        button.setAttribute('aria-pressed', String(show));
        const icon = button.querySelector('i');
        if (icon) icon.className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
    }));
    const normalize = value => value.toLocaleLowerCase('vi').normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').trim();
    if (document.body.dataset.listPage !== 'true') return;
    document.querySelectorAll('main table').forEach((table, index) => {
        const body = table.tBodies[0];
        if (!body) return;
        const rows = Array.from(body.rows).filter(row => !row.querySelector('td[colspan]'));
        if (!rows.length) return;
        if (!table.id) table.id = `farm-table-${index}`;
        const tools = document.createElement('div'); tools.className = 'table-tools';
        let search = Array.from(document.querySelectorAll('[data-table-search]')).find(input => input.dataset.tableSearch === table.id);
        if (!search) { search = document.createElement('input'); search.type = 'search'; search.className = 'form-control'; search.placeholder = 'Tìm mã, tên hoặc nội dung…'; tools.append(search); }
        search.setAttribute('aria-label', 'Tìm trong danh sách'); search.setAttribute('aria-controls', table.id);
        const getStatus = row => row.dataset.status || Array.from(row.querySelectorAll('.badge-status')).at(-1)?.textContent.trim() || '';
        const statuses = [...new Set(rows.map(getStatus).filter(Boolean))];
        const select = document.createElement('select'); select.className = 'form-select'; select.setAttribute('aria-label', 'Lọc trạng thái');
        select.add(new Option('Tất cả trạng thái', ''));
        statuses.forEach(status => select.add(new Option(status, status)));
        if (statuses.length > 1) tools.append(select);
        const output = document.createElement('output'); output.setAttribute('aria-live', 'polite'); tools.append(output);
        const wrapper = table.closest('.table-responsive, .table-responsive-modern') || table;
        wrapper.before(tools);
        const empty = body.insertRow(); empty.hidden = true;
        const cell = empty.insertCell(); cell.colSpan = table.tHead?.rows[0]?.cells.length || 6;
        cell.className = 'text-center text-muted py-4'; cell.textContent = 'Không có kết quả phù hợp. Hãy thử từ khóa hoặc trạng thái khác.';
        const pager = document.createElement('div'); pager.className = 'table-pagination';
        const previous = document.createElement('button'); previous.type = 'button'; previous.textContent = '← Trước';
        const label = document.createElement('span'); const next = document.createElement('button'); next.type = 'button'; next.textContent = 'Sau →';
        pager.append(previous, label, next); wrapper.after(pager);
        let page = 0; const size = 10;
        function render() {
            const query = normalize(search.value);
            const filtered = rows.filter(row => normalize(row.textContent).includes(query) && (!select.value || getStatus(row) === select.value));
            const pages = Math.max(1, Math.ceil(filtered.length / size)); page = Math.min(page, pages - 1);
            rows.forEach(row => { row.hidden = true; });
            filtered.slice(page * size, (page + 1) * size).forEach(row => { row.hidden = false; });
            empty.hidden = filtered.length !== 0;
            output.textContent = `${filtered.length} / ${rows.length} kết quả`;
            label.textContent = `Trang ${page + 1} / ${pages}`;
            previous.disabled = page === 0; next.disabled = page + 1 >= pages;
            pager.hidden = pages <= 1;
        }
        search.addEventListener('input', () => { page = 0; render(); }); select.addEventListener('change', () => { page = 0; render(); });
        previous.addEventListener('click', () => { page--; render(); }); next.addEventListener('click', () => { page++; render(); });
        render();
    });
});