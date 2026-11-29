'use strict';
document.addEventListener('DOMContentLoaded', () => {
    try {
        for (let i = sessionStorage.length - 1; i >= 0; i--) {
            const key = sessionStorage.key(i);
            if (key?.startsWith('pigfarm_copilot_history_v')) sessionStorage.removeItem(key);
        }
    } catch { /* browser storage may be unavailable */ }
    const panel = document.getElementById('aiChatbotPanel');
    const toggleBtn = document.getElementById('aiChatbotToggle');
    const closeBtn = document.getElementById('aiChatbotClose');

    const setPanelOpen = open => {
        if (!panel || !toggleBtn) return;
        panel.hidden = !open;
        panel.classList.toggle('is-open', open);
        panel.setAttribute('aria-hidden', String(!open));
        toggleBtn.setAttribute('aria-expanded', String(open));
        toggleBtn.classList.toggle('is-active', open);
        if (open) {
            panel.querySelector('[data-ai-root="widget"]')?.dispatchEvent(new Event('ai-open'));
            const input = panel.querySelector('.js-ai-input');
            if (input && !input.disabled) setTimeout(() => input.focus(), 60);
        }
    };

    toggleBtn?.addEventListener('click', () => {
        setPanelOpen(panel?.hidden === true);
    });
    closeBtn?.addEventListener('click', () => setPanelOpen(false));
    document.addEventListener('keydown', e => {
        if (e.key === 'Escape' && panel && !panel.hidden) setPanelOpen(false);
    });

    const formatTime = at => {
        const d = at ? new Date(at) : new Date();
        return d.toLocaleString('vi-VN', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
    };

    // Lắng nghe thay đổi Scope phân tích AI (Mục 20)
    document.querySelectorAll('input[name="aiScope"]').forEach(radio => {
        radio.addEventListener('change', () => {
            const val = radio.value;
            const batchWrapper = document.querySelector('.js-ai-batch-wrapper');
            const scopeLabel = document.querySelector('.js-ai-scope-label');
            if (batchWrapper) {
                batchWrapper.classList.toggle('d-none', val !== 'MOT_LO');
                batchWrapper.classList.toggle('d-flex', val === 'MOT_LO');
            }
            if (scopeLabel) {
                scopeLabel.textContent = val === 'MOT_LO' ? 'Một lô cụ thể' : (val === 'TOAN_TRAI' ? 'Toàn trang trại' : 'Hỏi đáp chung');
            }
        });
    });

    const initChatInstance = root => {
        const form = root.querySelector('.js-ai-form');
        const input = root.querySelector('.js-ai-input');
        const send = root.querySelector('.js-ai-submit');
        const isWidget = root.dataset.aiRoot === 'widget';
        const reset = (isWidget ? panel : root)?.querySelector('.js-ai-reset');
        const messages = root.querySelector('.js-ai-messages');
        const error = root.querySelector('.js-ai-error');
        const count = root.querySelector('.js-ai-length');
        const suggestions = root.querySelectorAll('.js-ai-suggestion');
        if (!form || !input || !send || !messages) return;

        const enabled = root.dataset.configured === 'true';
        const welcomeNode = messages.firstElementChild?.cloneNode(true);
        let busy = false;
        let loadVersion = 0;
        const scopeControls = isWidget ? [...root.querySelectorAll('.js-ai-scope-radio')]
            : [...document.querySelectorAll('input[name="aiScope"]')];
        const lotControl = isWidget ? null : document.getElementById('aiSelectedLoId');
        const controls = lotControl ? [...scopeControls, lotControl] : scopeControls;

        const createBubble = (role, text, isTyping = false, at = null, sources = []) => {
            const article = document.createElement('article');
            article.className = `ai-bubble ${role === 'user' ? 'ai-bubble-user' : 'ai-bubble-bot'}`;

            if (role !== 'user') {
                const avatar = document.createElement('div');
                avatar.className = 'ai-bubble-avatar';
                avatar.innerHTML = '<i class="bi bi-robot" aria-hidden="true"></i>';
                article.append(avatar);
            }

            const content = document.createElement('div');
            content.className = 'ai-bubble-content';

            const meta = document.createElement('div');
            meta.className = 'ai-bubble-meta';
            const label = document.createElement('span');
            label.className = 'ai-speaker';
            label.textContent = role === 'user' ? 'BẠN' : 'PIGFARM COPILOT';
            const time = document.createElement('time');
            time.textContent = formatTime(at);
            if (at) time.dateTime = at;
            meta.append(label, time);
            content.append(meta);

            if (isTyping) {
                const typing = document.createElement('div');
                typing.className = 'ai-typing-dots';
                typing.setAttribute('aria-label', 'Đang trả lời');
                typing.innerHTML = '<span></span><span></span><span></span>';
                content.append(typing);
            } else {
                const paragraph = document.createElement('p');
                paragraph.textContent = text;
                content.append(paragraph);
                if (sources.length) {
                    const disclosure = document.createElement('details');
                    disclosure.className = 'small mt-2';
                    const summary = document.createElement('summary');
                    summary.textContent = 'Nguồn số liệu tiêu biểu';
                    const list = document.createElement('ul');
                    list.className = 'ps-3 mb-1';
                    for (const source of sources) {
                        const item = document.createElement('li');
                        const link = document.createElement('a');
                        const url = new URL(source.phieuId ? root.dataset.ticketUrl : root.dataset.ledgerUrl, location.href);
                        url.searchParams.set(source.phieuId ? 'id' : 'loId', source.phieuId ?? source.loId);
                        link.href = url.href;
                        link.textContent = source.maPhieu ?? 'Sổ phát sinh';
                        const date = new Date(source.ngay).toLocaleDateString('vi-VN');
                        item.append(document.createTextNode(`${source.nguon} · ${source.maLo} · ${date} · `), link,
                            document.createTextNode(` · ${source.trangThaiPhieu} · ${source.nhatKy}`));
                        list.append(item);
                    }
                    disclosure.append(summary, list);
                    content.append(disclosure);
                    if (sources.some(source => source.nhatKy !== 'Đã chốt')) {
                        const warning = document.createElement('small');
                        warning.className = 'd-block mt-1';
                        warning.textContent = 'Một số ngày trong nguồn chưa chốt hoặc chưa có nhật ký. Số liệu có thể thay đổi.';
                        content.append(warning);
                    }
                }
            }

            article.append(content);
            messages.append(article);
            messages.scrollTop = messages.scrollHeight;
            return article;
        };

        const getActiveScope = () => scopeControls.find(radio => radio.checked)?.value ?? 'CHUNG';
        const getSelectedLoId = () => getActiveScope() === 'MOT_LO' ? Number(lotControl?.value) || null : null;
        const makeScopeUrl = endpoint => {
            const url = new URL(endpoint, location.href);
            url.searchParams.set('scope', getActiveScope());
            if (getSelectedLoId()) url.searchParams.set('loId', getSelectedLoId());
            return url;
        };
        const token = () => form.querySelector('[name="__RequestVerificationToken"]')?.value ?? '';
        const resetMessages = () => {
            if (welcomeNode) messages.replaceChildren(welcomeNode.cloneNode(true));
            else messages.replaceChildren();
        };
        const showError = message => {
            if (!error) return;
            error.textContent = message;
            error.hidden = false;
        };
        const loadHistory = async () => {
            if (busy) return;
            const version = ++loadVersion;
            resetMessages();
            if (error) error.hidden = true;
            if (getActiveScope() === 'MOT_LO' && !getSelectedLoId()) {
                messages.removeAttribute('aria-busy');
                return;
            }
            messages.setAttribute('aria-busy', 'true');
            try {
                const response = await fetch(makeScopeUrl(root.dataset.historyUrl), { cache: 'no-store' });
                if (!response.ok || response.redirected) throw new Error();
                const result = await response.json();
                if (version !== loadVersion) return;
                for (const item of result.items) {
                    createBubble('user', item.question, false, item.at);
                    createBubble('assistant', item.answer, false, item.at, item.sources ?? []);
                }
            } catch {
                if (version === loadVersion) showError('Không tải được lịch sử trò chuyện.');
            } finally {
                if (version === loadVersion) messages.removeAttribute('aria-busy');
            }
        };
        controls.forEach(control => control.addEventListener('change', loadHistory));
        if (isWidget) root.addEventListener('ai-open', loadHistory);
        else loadHistory();

        const setBusy = value => {
            busy = value;
            input.disabled = value || !enabled;
            send.disabled = value || !enabled;
            if (reset) reset.disabled = value;
            form.setAttribute('aria-busy', String(value));
            suggestions.forEach(btn => { btn.disabled = value || !enabled; });
            controls.forEach(control => { control.disabled = value; });
        };

        input.addEventListener('input', () => {
            if (count) count.textContent = String(input.value.length);
            if (isWidget) {
                input.style.height = 'auto';
                input.style.height = `${Math.min(input.scrollHeight, 108)}px`;
            }
        });

        input.addEventListener('keydown', e => {
            if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) {
                e.preventDefault();
                form.requestSubmit();
            }
        });

        suggestions.forEach(button => button.addEventListener('click', () => {
            input.value = button.textContent.trim();
            input.dispatchEvent(new Event('input'));
            input.focus();
        }));

        reset?.addEventListener('click', async () => {
            if (busy || (getActiveScope() === 'MOT_LO' && !getSelectedLoId()) ||
                !window.confirm('Xóa lịch sử trò chuyện trong phạm vi đang chọn?')) return;
            setBusy(true);
            try {
                const response = await fetch(makeScopeUrl(root.dataset.clearUrl), {
                    method: 'POST', headers: { 'RequestVerificationToken': token() }
                });
                if (response.status !== 204) throw new Error();
                loadVersion++;
                messages.removeAttribute('aria-busy');
                resetMessages();
                if (error) error.hidden = true;
                if (input.value) {
                    input.value = '';
                    input.dispatchEvent(new Event('input'));
                }
            } catch {
                showError('Không xóa được lịch sử trò chuyện.');
            } finally {
                setBusy(false);
            }
        });

        form.addEventListener('submit', async event => {
            event.preventDefault();
            const question = input.value.trim();
            if (busy || !enabled || !question || question.length > 2000) return;

            if (error) error.hidden = true;
            if (getActiveScope() === 'MOT_LO' && !getSelectedLoId()) {
                showError('Vui lòng chọn một lô để phân tích.');
                return;
            }
            loadVersion++;
            messages.removeAttribute('aria-busy');
            setBusy(true);
            const outgoing = createBubble('user', question);
            const pending = createBubble('assistant', '', true);
            input.value = '';
            input.style.height = '';
            if (count) count.textContent = '0';

            const scope = getActiveScope();
            const loId = getSelectedLoId();

            const controller = new AbortController();
            const timer = setTimeout(() => controller.abort(), 60000);
            try {
                const response = await fetch(form.action, {
                    method: 'POST',
                    credentials: 'same-origin',
                    signal: controller.signal,
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': token()
                    },
                    body: JSON.stringify({ message: question, scope, loId })
                });
                if (response.redirected || response.status === 401 || response.status === 403)
                    throw new Error('Phiên đăng nhập đã hết hạn hoặc bạn không có quyền sử dụng Trợ lý AI.');
                if (!response.headers.get('content-type')?.includes('application/json'))
                    throw new Error('Không gửi được yêu cầu. Hãy tải lại trang rồi thử lại.');
                const result = await response.json();
                if (!response.ok || !result.answer) throw new Error(result.error || 'AI chưa trả lời được. Vui lòng thử lại.');

                pending.remove();
                createBubble('assistant', result.answer, false, result.at, result.sources ?? []);
            } catch (failure) {
                pending.remove();
                outgoing.remove();
                input.value = question;
                input.dispatchEvent(new Event('input'));
                if (error) {
                    error.textContent = failure.name === 'AbortError'
                        ? 'Yêu cầu quá thời gian chờ. Vui lòng thử lại.'
                        : failure.message;
                    error.hidden = false;
                }
            } finally {
                clearTimeout(timer);
                setBusy(false);
                input.focus();
            }
        });
    };

    document.querySelectorAll('[data-ai-root]').forEach(initChatInstance);
});
