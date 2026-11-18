'use strict';
document.addEventListener('DOMContentLoaded', () => {
    const STORAGE_KEY = 'pigfarm_copilot_history_v2:';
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

    const formatTime = () => {
        const d = new Date();
        return d.toLocaleTimeString('vi-VN', { hour: '2-digit', minute: '2-digit' });
    };

    // Lắng nghe thay đổi Scope phân tích AI (Mục 20)
    document.querySelectorAll('.js-ai-scope-radio').forEach(radio => {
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
        const reset = root.querySelector('.js-ai-reset');
        const messages = root.querySelector('.js-ai-messages');
        const error = root.querySelector('.js-ai-error');
        const count = root.querySelector('.js-ai-length');
        const suggestions = root.querySelectorAll('.js-ai-suggestion');
        if (!form || !input || !send || !messages) return;

        const enabled = root.dataset.configured === 'true';
        const isWidget = root.dataset.aiRoot === 'widget';
        const welcomeNode = messages.firstElementChild?.cloneNode(true);
        let history = [];
        let busy = false;

        const createBubble = (role, text, isTyping = false) => {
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
            time.textContent = formatTime();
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
            }

            article.append(content);
            messages.append(article);
            messages.scrollTop = messages.scrollHeight;
            return article;
        };

        const getActiveScope = () => {
            const scopeRadio = root.querySelector('.js-ai-scope-radio:checked') ||
                               document.querySelector('.js-ai-scope-radio:checked');
            return scopeRadio ? scopeRadio.value : 'CHUNG';
        };

        const getSelectedLoId = () => {
            const loSelect = document.getElementById('aiSelectedLoId');
            return (loSelect && getActiveScope() === 'MOT_LO') ? parseInt(loSelect.value, 10) : null;
        };

        const userId = root.dataset.aiUser || '';
        const getContextKey = () => `${getActiveScope()}:${getSelectedLoId() || ''}`;
        let historyContext = getContextKey();
        const storageKey = () => `${STORAGE_KEY}${userId}:${historyContext}`;
        // Discard the legacy shared key: it did not identify the signed-in user.
        try { sessionStorage.removeItem('pigfarm_copilot_history_v1'); } catch { /* unavailable storage */ }
        const syncHistoryContext = () => {
            const next = getContextKey();
            if (next === historyContext) return;
            historyContext = next;
            history = [];
            if (welcomeNode) messages.replaceChildren(welcomeNode.cloneNode(true));
            else messages.replaceChildren();
        };
        document.querySelectorAll('.js-ai-scope-radio, #aiSelectedLoId').forEach(control => {
            control.addEventListener('change', syncHistoryContext);
        });

        const saveHistory = () => {
            if (!isWidget || !userId) return;
            try { sessionStorage.setItem(storageKey(), JSON.stringify(history)); } catch { /* ignore */ }
        };

        if (isWidget && userId) {
            try {
                const saved = JSON.parse(sessionStorage.getItem(storageKey()) || '[]');
                if (Array.isArray(saved) && saved.length > 0) {
                    history = saved.filter(t => t && (t.role === 'user' || t.role === 'assistant') && typeof t.content === 'string');
                    history.forEach(t => createBubble(t.role, t.content));
                }
            } catch { /* ignore */ }
        }

        const setBusy = value => {
            busy = value;
            input.disabled = value || !enabled;
            send.disabled = value || !enabled;
            if (reset) reset.disabled = value;
            form.setAttribute('aria-busy', String(value));
            suggestions.forEach(btn => { btn.disabled = value || !enabled; });
            document.querySelectorAll('.js-ai-scope-radio, #aiSelectedLoId').forEach(control => { control.disabled = value || !enabled; });
        };

        input.addEventListener('input', () => {
            if (count) count.textContent = String(input.value.length);
            if (isWidget) {
                input.style.height = 'auto';
                input.style.height = `${Math.min(input.scrollHeight, 108)}px`;
            }
        });

        input.addEventListener('keydown', e => {
            if (e.key === 'Enter' && !e.shiftKey) {
                e.preventDefault();
                form.requestSubmit();
            }
        });

        suggestions.forEach(button => button.addEventListener('click', () => {
            input.value = button.textContent.trim();
            input.dispatchEvent(new Event('input'));
            input.focus();
        }));

        reset?.addEventListener('click', () => {
            if (busy) return;
            history = [];
            saveHistory();
            if (welcomeNode) messages.replaceChildren(welcomeNode.cloneNode(true));
            else messages.replaceChildren();
            if (error) error.hidden = true;
            input.value = '';
            input.style.height = '';
            if (count) count.textContent = '0';
            if (enabled) input.focus();
        });

        form.addEventListener('submit', async event => {
            event.preventDefault();
            const question = input.value.trim();
            if (busy || !enabled || !question || question.length > 2000) return;

            if (error) error.hidden = true;
            syncHistoryContext();
            setBusy(true);
            createBubble('user', question);
            const pending = createBubble('assistant', '', true);
            input.value = '';
            input.style.height = '';
            if (count) count.textContent = '0';

            const scope = getActiveScope();
            const loId = getSelectedLoId();

            const controller = new AbortController();
            const timer = setTimeout(() => controller.abort(), 60000);
            try {
                const token = form.querySelector('[name="__RequestVerificationToken"]')?.value ?? '';
                const response = await fetch(form.action, {
                    method: 'POST',
                    credentials: 'same-origin',
                    signal: controller.signal,
                    headers: {
                        'Content-Type': 'application/json',
                        'RequestVerificationToken': token
                    },
                    body: JSON.stringify({ message: question, history, scope, loId })
                });
                if (response.redirected || response.status === 401 || response.status === 403)
                    throw new Error('Phiên đăng nhập đã hết hạn hoặc bạn không có quyền sử dụng Trợ lý AI.');
                if (!response.headers.get('content-type')?.includes('application/json'))
                    throw new Error('Không gửi được yêu cầu. Hãy tải lại trang rồi thử lại.');
                const result = await response.json();
                if (!response.ok || !result.answer) throw new Error(result.error || 'AI chưa trả lời được. Vui lòng thử lại.');

                pending.remove();
                createBubble('assistant', result.answer);
                history.push(
                    { role: 'user', content: question },
                    { role: 'assistant', content: result.answer.slice(0, 6000) }
                );
                while (history.length > 6 || history.reduce((sum, turn) => sum + turn.content.length, 0) > 10000) {
                    history.splice(0, 2);
                }
                saveHistory();
            } catch (failure) {
                pending.remove();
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

    document.querySelectorAll('form[action*="Logout"]').forEach(logoutForm => {
        logoutForm.addEventListener('submit', () => {
            try { sessionStorage.removeItem(STORAGE_KEY); } catch { /* ignore */ }
        });
    });

    document.querySelectorAll('[data-ai-root]').forEach(initChatInstance);
});
