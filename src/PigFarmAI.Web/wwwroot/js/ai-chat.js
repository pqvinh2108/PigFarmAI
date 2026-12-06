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
    const sizeToggleBtn = document.getElementById('aiChatbotSizeToggle');
    const resizeHandle = document.getElementById('aiChatbotResizeHandle');

    const updateSizeButton = expanded => {
        if (!sizeToggleBtn) return;
        sizeToggleBtn.setAttribute('aria-pressed', String(expanded));
        const text = expanded ? 'Thu nhỏ khung chat' : 'Phóng to khung chat';
        sizeToggleBtn.title = text;
        sizeToggleBtn.setAttribute('aria-label', text);
        const icon = sizeToggleBtn.querySelector('i');
        if (icon) {
            icon.className = expanded ? 'bi bi-arrows-angle-contract' : 'bi bi-arrows-angle-expand';
        }
    };

    const setPanelExpanded = expanded => {
        if (!panel) return;
        panel.style.width = '';
        panel.style.height = '';
        panel.classList.toggle('is-expanded', expanded);
        updateSizeButton(expanded);
    };

    sizeToggleBtn?.addEventListener('click', () => {
        if (!panel) return;
        const currentlyLarge = panel.classList.contains('is-expanded') || panel.offsetWidth > 460;
        setPanelExpanded(!currentlyLarge);
    });

    // Kéo góc trên-trái để chỉnh kích thước trong giới hạn hợp lý (không quá to)
    if (panel && resizeHandle) {
        let dragging = false;
        let startX = 0, startY = 0, startW = 0, startH = 0;

        const onMove = e => {
            if (!dragging) return;
            const maxW = Math.min(620, window.innerWidth - 32);
            const maxH = Math.min(720, window.innerHeight - 104);
            const nextW = Math.max(360, Math.min(maxW, startW + (startX - e.clientX)));
            const nextH = Math.max(440, Math.min(maxH, startH + (startY - e.clientY)));
            panel.style.width = `${Math.round(nextW)}px`;
            panel.style.height = `${Math.round(nextH)}px`;
            updateSizeButton(nextW > 460 || nextH > 620);
        };

        const onUp = () => {
            if (!dragging) return;
            dragging = false;
            panel.classList.remove('is-resizing');
            window.removeEventListener('pointermove', onMove);
            window.removeEventListener('pointerup', onUp);
        };

        resizeHandle.addEventListener('pointerdown', e => {
            if (window.innerWidth <= 575) return;
            e.preventDefault();
            dragging = true;
            startX = e.clientX;
            startY = e.clientY;
            startW = panel.offsetWidth;
            startH = panel.offsetHeight;
            panel.classList.remove('is-expanded');
            panel.classList.add('is-resizing');
            window.addEventListener('pointermove', onMove);
            window.addEventListener('pointerup', onUp);
        });
    }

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

    toggleBtn?.addEventListener('click', () => setPanelOpen(panel?.hidden === true));
    closeBtn?.addEventListener('click', () => setPanelOpen(false));
    document.addEventListener('keydown', e => {
        if (e.key === 'Escape' && panel && !panel.hidden) setPanelOpen(false);
    });

    const formatTime = at => {
        const d = at ? new Date(at) : new Date();
        return d.toLocaleString('vi-VN', { day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit' });
    };

    // Tạo phần tử inline an toàn (chỉ dùng textContent, hỗ trợ **đậm** và `code`)
    const appendInline = (parent, text) => {
        const tokenRe = /(\*\*[^*]+\*\*|`[^`]+`)/g;
        let last = 0;
        let match;
        while ((match = tokenRe.exec(text)) !== null) {
            if (match.index > last) parent.append(document.createTextNode(text.slice(last, match.index)));
            const token = match[0];
            if (token.startsWith('**')) {
                const strong = document.createElement('strong');
                strong.textContent = token.slice(2, -2);
                parent.append(strong);
            } else {
                const code = document.createElement('code');
                code.textContent = token.slice(1, -1);
                parent.append(code);
            }
            last = tokenRe.lastIndex;
        }
        if (last < text.length) parent.append(document.createTextNode(text.slice(last)));
    };

    const parseTableRow = line =>
        line.trim().replace(/^\|/, '').replace(/\|$/, '').split('|').map(c => c.trim());

    const isTableSeparator = line =>
        /^\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)+\|?$/.test(line.trim());

    // Hiển thị nội dung Markdown của AI theo cách an toàn (DOM thuần, không dùng innerHTML)
    const renderSafeContent = (container, text, isUser) => {
        if (isUser) {
            const p = document.createElement('p');
            p.textContent = text;
            container.append(p);
            return;
        }

        const lines = String(text ?? '').replace(/\r\n/g, '\n').split('\n');
        let i = 0;
        let paraLines = [];

        const flushParagraph = () => {
            if (!paraLines.length) return;
            const p = document.createElement('p');
            paraLines.forEach((line, idx) => {
                if (idx > 0) p.append(document.createElement('br'));
                appendInline(p, line);
            });
            container.append(p);
            paraLines = [];
        };

        while (i < lines.length) {
            const raw = lines[i];
            const trimmed = raw.trim();

            if (!trimmed) {
                flushParagraph();
                i++;
                continue;
            }

            // Bảng Markdown
            if (trimmed.includes('|') && i + 1 < lines.length && isTableSeparator(lines[i + 1])) {
                flushParagraph();
                const headers = parseTableRow(trimmed);
                const wrap = document.createElement('div');
                wrap.className = 'ai-table-wrap';
                const table = document.createElement('table');
                table.className = 'ai-md-table';
                const thead = document.createElement('thead');
                const headRow = document.createElement('tr');
                headers.forEach(h => {
                    const th = document.createElement('th');
                    appendInline(th, h);
                    headRow.append(th);
                });
                thead.append(headRow);
                table.append(thead);

                const tbody = document.createElement('tbody');
                i += 2;
                while (i < lines.length && lines[i].trim().includes('|') && !/^\s*$/.test(lines[i])) {
                    const cells = parseTableRow(lines[i]);
                    const tr = document.createElement('tr');
                    headers.forEach((_, colIdx) => {
                        const td = document.createElement('td');
                        appendInline(td, cells[colIdx] ?? '');
                        tr.append(td);
                    });
                    tbody.append(tr);
                    i++;
                }
                table.append(tbody);
                wrap.append(table);
                container.append(wrap);
                continue;
            }

            // Danh sách đầu dòng (- hoặc *)
            if (/^[-*]\s+/.test(trimmed)) {
                flushParagraph();
                const ul = document.createElement('ul');
                ul.className = 'ai-md-list';
                while (i < lines.length && /^[-*]\s+/.test(lines[i].trim())) {
                    const li = document.createElement('li');
                    appendInline(li, lines[i].trim().replace(/^[-*]\s+/, ''));
                    ul.append(li);
                    i++;
                }
                container.append(ul);
                continue;
            }

            // Danh sách đánh số (1. 2. ...)
            if (/^\d+\.\s+/.test(trimmed)) {
                flushParagraph();
                const ol = document.createElement('ol');
                ol.className = 'ai-md-list';
                while (i < lines.length && /^\d+\.\s+/.test(lines[i].trim())) {
                    const li = document.createElement('li');
                    appendInline(li, lines[i].trim().replace(/^\d+\.\s+/, ''));
                    ol.append(li);
                    i++;
                }
                container.append(ol);
                continue;
            }

            // Tiêu đề (### ...)
            const headingMatch = trimmed.match(/^#{1,4}\s+(.+)$/);
            if (headingMatch) {
                flushParagraph();
                const h = document.createElement('p');
                h.className = 'ai-md-heading';
                const strong = document.createElement('strong');
                appendInline(strong, headingMatch[1]);
                h.append(strong);
                container.append(h);
                i++;
                continue;
            }

            paraLines.push(raw);
            i++;
        }
        flushParagraph();
    };

    // Cập nhật hiển thị thanh chọn phạm vi trên trang /TroLyAI
    const syncPageScopeUi = () => {
        const checked = document.querySelector('input[name="aiScope"]:checked');
        if (!checked) return;
        const val = checked.value;
        const batchWrapper = document.querySelector('.js-ai-batch-wrapper');
        const scopeLabel = document.querySelector('.js-ai-scope-label');
        const scopeDesc = document.querySelector('.js-ai-scope-desc');
        if (batchWrapper) {
            batchWrapper.classList.toggle('d-none', val !== 'MOT_LO');
            batchWrapper.classList.toggle('d-flex', val === 'MOT_LO');
        }
        if (scopeLabel) scopeLabel.textContent = checked.dataset.scopeLabel || val;
        if (scopeDesc && checked.dataset.scopeDesc) scopeDesc.textContent = checked.dataset.scopeDesc;
    };

    document.querySelectorAll('input[name="aiScope"]').forEach(radio => {
        radio.addEventListener('change', syncPageScopeUi);
    });
    syncPageScopeUi();

    const buildSourceItem = (root, source) => {
        const item = document.createElement('li');
        const kind = (source.loaiNguon || 'PHIEU').toUpperCase();
        const date = source.ngay ? new Date(source.ngay).toLocaleDateString('vi-VN') : '';

        const makeLink = (baseUrl, paramKey, paramVal, label) => {
            if (!baseUrl) return document.createTextNode(label);
            const url = new URL(baseUrl, location.href);
            if (paramKey && paramVal != null) url.searchParams.set(paramKey, paramVal);
            const a = document.createElement('a');
            a.href = url.href;
            a.textContent = label;
            return a;
        };

        if (kind === 'PHIEU') {
            const link = source.phieuId
                ? makeLink(root.dataset.ticketUrl, 'id', source.phieuId, source.maPhieu || `Phiếu #${source.phieuId}`)
                : makeLink(root.dataset.ledgerUrl, 'loId', source.loId, 'Sổ phát sinh');
            const lotPart = source.maLo ? ` · ${source.maLo}` : '';
            const journalPart = source.nhatKy ? ` · ${source.nhatKy}` : '';
            item.append(
                document.createTextNode(`${source.nguon}${lotPart} · ${date} · `),
                link,
                document.createTextNode(` · ${source.trangThaiPhieu}${journalPart}`)
            );
            return item;
        }

        const refLabel = source.maThamChieu || source.nguon;
        let linkNode = null;
        if (kind === 'PHAN_CONG' && root.dataset.assignmentUrl)
            linkNode = makeLink(root.dataset.assignmentUrl, 'loId', source.loId, refLabel);
        else if (kind === 'NHAT_KY' && root.dataset.journalUrl)
            linkNode = makeLink(root.dataset.journalUrl, 'loId', source.loId, refLabel);
        else if (kind === 'KY_KHOA' && root.dataset.lockUrl)
            linkNode = makeLink(root.dataset.lockUrl, 'loId', source.loId, refLabel);
        else if (kind === 'KE_HOACH_CAM' && root.dataset.journalUrl)
            linkNode = makeLink(root.dataset.journalUrl, 'loId', source.loId, refLabel);

        const parts = [source.nguon];
        if (source.maLo) parts.push(source.maLo);
        if (date) parts.push(date);
        item.append(document.createTextNode(parts.join(' · ')));
        if (linkNode) {
            item.append(document.createTextNode(' · '), linkNode);
        }
        if (source.phamVi) {
            item.append(document.createTextNode(` · ${source.phamVi}`));
        }
        if (source.trangThaiPhieu) {
            item.append(document.createTextNode(` · ${source.trangThaiPhieu}`));
        }
        return item;
    };

    const initChatInstance = root => {
        const form = root.querySelector('.js-ai-form');
        const input = root.querySelector('.js-ai-input');
        const send = root.querySelector('.js-ai-submit');
        const isWidget = root.dataset.aiRoot === 'widget';
        const reset = (isWidget ? panel : root)?.querySelector('.js-ai-reset');
        const messages = root.querySelector('.js-ai-messages');
        const error = root.querySelector('.js-ai-error');
        const count = root.querySelector('.js-ai-length');
        const suggestionsHost = root.querySelector('.js-ai-suggestions');
        const suggestionsToggle = root.querySelector('.js-ai-suggestions-toggle');
        if (!form || !input || !send || !messages) return;

        const setSuggestionsOpen = open => {
            if (!suggestionsHost || !suggestionsToggle) return;
            suggestionsHost.hidden = !open;
            suggestionsToggle.setAttribute('aria-expanded', String(open));
            const icon = suggestionsToggle.querySelector('.ai-suggestions-chevron');
            if (icon) icon.className = `bi ${open ? 'bi-chevron-down' : 'bi-chevron-up'} ai-suggestions-chevron`;
        };
        suggestionsToggle?.addEventListener('click', () => {
            setSuggestionsOpen(suggestionsHost?.hidden === true);
        });

        let suggestionsMap = {};
        try {
            if (root.dataset.suggestions) suggestionsMap = JSON.parse(root.dataset.suggestions);
        } catch { /* ignore invalid JSON */ }

        const enabled = root.dataset.configured === 'true';
        const welcomeNode = messages.firstElementChild?.cloneNode(true);
        let busy = false;
        let loadVersion = 0;
        const scopeControls = isWidget
            ? [...root.querySelectorAll('.js-ai-scope-radio')]
            : [...document.querySelectorAll('input[name="aiScope"]')];
        const lotControl = isWidget ? null : document.getElementById('aiSelectedLoId');
        const controls = lotControl ? [...scopeControls, lotControl] : scopeControls;
        const widgetLotBar = isWidget ? root.querySelector('.js-ai-widget-lot') : null;
        const widgetLotName = isWidget ? root.querySelector('.js-ai-widget-lot-name') : null;
        const widgetLotClear = isWidget ? root.querySelector('.js-ai-widget-lot-clear') : null;
        let widgetLotId = null;

        const setWidgetLot = (loId, label) => {
            if (!isWidget) return;
            widgetLotId = loId ? Number(loId) || null : null;
            if (widgetLotBar && widgetLotName) {
                if (widgetLotId) {
                    widgetLotName.textContent = label || `Lô #${widgetLotId}`;
                    widgetLotBar.hidden = false;
                } else {
                    widgetLotName.textContent = '';
                    widgetLotBar.hidden = true;
                }
            }
        };

        const getActiveScope = () => (isWidget && widgetLotId)
            ? 'MOT_LO'
            : (scopeControls.find(radio => radio.checked)?.value ?? 'CHUNG');
        const getSelectedLoId = () => getActiveScope() === 'MOT_LO'
            ? (isWidget ? widgetLotId : (Number(lotControl?.value) || null))
            : null;

        const bindSuggestionButtons = () => {
            root.querySelectorAll('.js-ai-suggestion').forEach(button => {
                button.disabled = busy || !enabled;
                button.addEventListener('click', () => {
                    input.value = button.textContent.trim();
                    input.dispatchEvent(new Event('input'));
                    if (isWidget) setSuggestionsOpen(false);
                    input.focus();
                });
            });
        };

        const renderSuggestions = () => {
            if (!suggestionsHost) return;
            const list = suggestionsMap[getActiveScope()];
            if (!Array.isArray(list)) return;
            suggestionsHost.replaceChildren();
            for (const text of list) {
                const btn = document.createElement('button');
                btn.type = 'button';
                btn.className = 'ai-chip-btn js-ai-suggestion';
                btn.disabled = busy || !enabled;
                btn.textContent = text;
                suggestionsHost.append(btn);
            }
            bindSuggestionButtons();
        };
        bindSuggestionButtons();

        const createBubble = (role, text, isTyping = false, at = null, sources = []) => {
            const article = document.createElement('article');
            article.className = `ai-bubble ${role === 'user' ? 'ai-bubble-user' : 'ai-bubble-bot'}`;

            if (role !== 'user') {
                const avatar = document.createElement('div');
                avatar.className = 'ai-bubble-avatar';
                if (root.dataset.logoUrl) {
                    const img = document.createElement('img');
                    img.src = root.dataset.logoUrl;
                    img.alt = '';
                    img.className = 'ai-brand-logo';
                    img.setAttribute('aria-hidden', 'true');
                    avatar.append(img);
                } else {
                    avatar.innerHTML = '<i class="bi bi-robot" aria-hidden="true"></i>';
                }
                article.append(avatar);
            }

            const content = document.createElement('div');
            content.className = 'ai-bubble-content';

            const meta = document.createElement('div');
            meta.className = 'ai-bubble-meta';
            const label = document.createElement('span');
            label.className = 'ai-speaker';
            label.textContent = role === 'user' ? 'BẠN' : 'PIGFARMAI';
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
                renderSafeContent(content, text, role === 'user');
                if (sources.length) {
                    const disclosure = document.createElement('details');
                    disclosure.className = 'small mt-2 ai-sources-box';
                    const summary = document.createElement('summary');
                    summary.textContent = 'Nguồn số liệu tiêu biểu';
                    const list = document.createElement('ul');
                    list.className = 'ps-3 mb-1';
                    for (const source of sources) {
                        list.append(buildSourceItem(root, source));
                    }
                    disclosure.append(summary, list);
                    content.append(disclosure);

                    const hasUnclosedJournal = sources.some(s =>
                        (s.loaiNguon || 'PHIEU') === 'PHIEU' &&
                        s.nhatKy && s.nhatKy !== 'Đã chốt' && s.nhatKy !== 'Không áp dụng' && s.nhatKy !== 'Đã khóa kỳ'
                    );
                    if (hasUnclosedJournal) {
                        const warning = document.createElement('small');
                        warning.className = 'd-block mt-1 text-warning-emphasis';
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
            renderSuggestions();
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
        controls.forEach(control => control.addEventListener('change', () => {
            if (isWidget && widgetLotId) setWidgetLot(null, '');
            loadHistory();
        }));
        widgetLotClear?.addEventListener('click', () => {
            if (busy) return;
            setWidgetLot(null, '');
            loadHistory();
        });
        if (isWidget) {
            root.addEventListener('ai-open', loadHistory);
            root.addEventListener('ai-ask-lot', async event => {
                const detail = event.detail || {};
                const targetLoId = Number(detail.loId) || null;
                const promptText = (detail.prompt || '').trim();
                if (!targetLoId || busy) return;
                setWidgetLot(targetLoId, detail.lotLabel || `Lô #${targetLoId}`);
                await loadHistory();
                if (promptText && enabled) {
                    input.value = promptText;
                    input.dispatchEvent(new Event('input'));
                    form.requestSubmit();
                } else {
                    input.focus();
                }
            });
        } else {
            loadHistory().then(() => {
                const initialPrompt = (root.dataset.initialPrompt || '').trim();
                if (!initialPrompt || !enabled) return;
                input.value = initialPrompt;
                input.dispatchEvent(new Event('input'));
                if (root.dataset.autoSend === 'true') {
                    form.requestSubmit();
                } else {
                    input.focus();
                }
            });
        }

        const setBusy = value => {
            busy = value;
            input.disabled = value || !enabled;
            send.disabled = value || !enabled;
            if (reset) reset.disabled = value;
            form.setAttribute('aria-busy', String(value));
            root.querySelectorAll('.js-ai-suggestion, .js-ai-briefing').forEach(btn => { btn.disabled = value || !enabled; });
            controls.forEach(control => { control.disabled = value; });
        };

        // Nút 1 chạm "Tóm tắt hôm nay" theo đúng phạm vi vai trò
        root.querySelectorAll('.js-ai-briefing').forEach(btn => {
            btn.addEventListener('click', () => {
                if (busy || !enabled) return;
                if (isWidget && widgetLotId) setWidgetLot(null, '');
                const targetScope = btn.dataset.briefingScope;
                const promptText = (btn.dataset.briefingPrompt || '').trim();
                if (!promptText) return;
                if (targetScope && getActiveScope() !== targetScope) {
                    const radio = scopeControls.find(r => r.value === targetScope);
                    if (radio) {
                        radio.checked = true;
                        if (!isWidget) syncPageScopeUi();
                        renderSuggestions();
                    }
                }
                input.value = promptText;
                input.dispatchEvent(new Event('input'));
                form.requestSubmit();
            });
        });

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

            const endpoint = root.dataset.streamUrl || form.action;
            const controller = new AbortController();
            const timer = setTimeout(() => controller.abort(), 60000);
            try {
                const response = await fetch(endpoint, {
                    method: 'POST',
                    credentials: 'same-origin',
                    signal: controller.signal,
                    headers: {
                        'Content-Type': 'application/json',
                        'Accept': 'text/event-stream, application/json',
                        'RequestVerificationToken': token()
                    },
                    body: JSON.stringify({ message: question, scope, loId })
                });
                if (response.redirected || response.status === 401)
                    throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');

                const contentType = response.headers.get('content-type') || '';
                if (contentType.includes('text/event-stream') && response.body) {
                    const reader = response.body.getReader();
                    const decoder = new TextDecoder('utf-8');
                    const contentEl = pending.querySelector('.ai-bubble-content');
                    let streamP = null;
                    let rawBuffer = '';
                    let streamedText = '';
                    let donePayload = null;
                    let streamError = null;

                    const processEventBlock = block => {
                        let eventName = 'message';
                        const dataLines = [];
                        for (const line of block.split(/\r?\n/)) {
                            if (line.startsWith('event:')) eventName = line.slice(6).trim();
                            else if (line.startsWith('data:')) dataLines.push(line.slice(5).trim());
                        }
                        if (!dataLines.length) return;
                        const payload = JSON.parse(dataLines.join('\n'));
                        if (eventName === 'delta' && payload.text) {
                            streamedText += payload.text;
                            if (!streamP && contentEl) {
                                contentEl.querySelector('.ai-typing-dots')?.remove();
                                streamP = document.createElement('p');
                                streamP.className = 'ai-streaming-text';
                                contentEl.append(streamP);
                            }
                            if (streamP) {
                                streamP.textContent = streamedText;
                                messages.scrollTop = messages.scrollHeight;
                            }
                        } else if (eventName === 'done') {
                            donePayload = payload;
                        } else if (eventName === 'error') {
                            streamError = payload.error || 'AI chưa trả lời được. Vui lòng thử lại.';
                        }
                    };

                    while (true) {
                        const { value, done } = await reader.read();
                        if (done) break;
                        rawBuffer += decoder.decode(value, { stream: true });
                        const parts = rawBuffer.split(/\r?\n\r?\n/);
                        rawBuffer = parts.pop() || '';
                        for (const part of parts) {
                            if (part.trim()) processEventBlock(part);
                        }
                    }
                    if (rawBuffer.trim()) processEventBlock(rawBuffer);

                    if (streamError) throw new Error(streamError);
                    if (!donePayload || !donePayload.answer)
                        throw new Error('AI chưa trả về câu trả lời hoàn chỉnh. Vui lòng thử lại.');

                    pending.remove();
                    createBubble('assistant', donePayload.answer, false, donePayload.at, donePayload.sources ?? []);
                } else {
                    const isJson = contentType.includes('application/json');
                    if (!isJson) {
                        if (response.status === 403)
                            throw new Error('Bạn không có quyền sử dụng phạm vi Trợ lý AI này.');
                        throw new Error('Không gửi được yêu cầu. Hãy tải lại trang rồi thử lại.');
                    }
                    const result = await response.json();
                    if (!response.ok || !result.answer) throw new Error(result.error || 'AI chưa trả lời được. Vui lòng thử lại.');

                    pending.remove();
                    createBubble('assistant', result.answer, false, result.at, result.sources ?? []);
                }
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

    // Chặn chuyển trang cho nút "Hỏi PigFarmAI" để mở thẳng widget nổi ngay tại trang hiện tại
    document.querySelectorAll('[data-ai-widget-ask]').forEach(trigger => {
        trigger.addEventListener('click', event => {
            const widgetRoot = panel?.querySelector('[data-ai-root="widget"]');
            if (!panel || !widgetRoot) return;
            event.preventDefault();
            const loId = Number(trigger.dataset.aiLoId) || null;
            const lotLabel = trigger.dataset.aiLotLabel || '';
            const prompt = trigger.dataset.aiPrompt || '';
            if (panel.hidden) {
                panel.hidden = false;
                panel.classList.add('is-open');
                panel.setAttribute('aria-hidden', 'false');
                toggleBtn?.setAttribute('aria-expanded', 'true');
                toggleBtn?.classList.add('is-active');
            }
            widgetRoot.dispatchEvent(new CustomEvent('ai-ask-lot', {
                detail: { loId, lotLabel, prompt }
            }));
        });
    });

    // Khối "AI nhận xét nhanh" nhúng trực tiếp trên Báo cáo (/BaoCao) và Nghiệm thu (/LoNuoi/Settlement)
    document.querySelectorAll('[data-ai-commentary]').forEach(box => {
        const trigger = document.querySelector(`[data-ai-commentary-trigger="${box.dataset.aiCommentary}"]`);
        const body = box.querySelector('.js-ai-commentary-body');
        const err = box.querySelector('.js-ai-commentary-error');
        const closeBtn = box.querySelector('.js-ai-commentary-close');
        if (!trigger || !body) return;

        let running = false;
        closeBtn?.addEventListener('click', () => { box.hidden = true; });

        trigger.addEventListener('click', async () => {
            if (running) return;
            running = true;
            trigger.disabled = true;
            box.hidden = false;
            if (err) err.hidden = true;
            body.replaceChildren();
            const streamP = document.createElement('p');
            streamP.className = 'ai-streaming-text mb-0 small';
            streamP.textContent = 'PigFarmAI đang phân tích số liệu...';
            body.append(streamP);

            const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';
            const scope = trigger.dataset.aiScope || 'HE_THONG';
            const loId = trigger.dataset.aiLoId ? Number(trigger.dataset.aiLoId) : null;
            const message = trigger.dataset.aiPrompt || 'Nhận xét nhanh báo cáo kỹ thuật hiện tại.';
            const streamUrl = trigger.dataset.aiStreamUrl || '/TroLyAI/AskStream';

            const controller = new AbortController();
            const timer = setTimeout(() => controller.abort(), 60000);
            try {
                const response = await fetch(streamUrl, {
                    method: 'POST',
                    credentials: 'same-origin',
                    signal: controller.signal,
                    headers: {
                        'Content-Type': 'application/json',
                        'Accept': 'text/event-stream, application/json',
                        'RequestVerificationToken': token
                    },
                    body: JSON.stringify({ message, scope, loId })
                });
                if (response.redirected || response.status === 401)
                    throw new Error('Phiên đăng nhập đã hết hạn.');
                const ct = response.headers.get('content-type') || '';
                if (ct.includes('text/event-stream') && response.body) {
                    const reader = response.body.getReader();
                    const decoder = new TextDecoder('utf-8');
                    let raw = '';
                    let acc = '';
                    let doneData = null;
                    let streamErr = null;
                    const parseBlock = blk => {
                        let ev = 'message';
                        const lines = [];
                        for (const l of blk.split(/\r?\n/)) {
                            if (l.startsWith('event:')) ev = l.slice(6).trim();
                            else if (l.startsWith('data:')) lines.push(l.slice(5).trim());
                        }
                        if (!lines.length) return;
                        const p = JSON.parse(lines.join('\n'));
                        if (ev === 'delta' && p.text) {
                            acc += p.text;
                            streamP.textContent = acc;
                        } else if (ev === 'done') doneData = p;
                        else if (ev === 'error') streamErr = p.error || 'AI chưa trả lời được.';
                    };
                    while (true) {
                        const { value, done } = await reader.read();
                        if (done) break;
                        raw += decoder.decode(value, { stream: true });
                        const parts = raw.split(/\r?\n\r?\n/);
                        raw = parts.pop() || '';
                        for (const part of parts) if (part.trim()) parseBlock(part);
                    }
                    if (raw.trim()) parseBlock(raw);
                    if (streamErr) throw new Error(streamErr);
                    if (!doneData?.answer) throw new Error('AI chưa trả về nhận xét hoàn chỉnh.');
                    body.replaceChildren();
                    renderSafeContent(body, doneData.answer, false);
                } else {
                    const res = await response.json();
                    if (!response.ok || !res.answer) throw new Error(res.error || 'Không thể lấy nhận xét AI.');
                    body.replaceChildren();
                    renderSafeContent(body, res.answer, false);
                }
            } catch (ex) {
                body.replaceChildren();
                if (err) {
                    err.textContent = ex.name === 'AbortError' ? 'Yêu cầu quá thời gian chờ.' : ex.message;
                    err.hidden = false;
                }
            } finally {
                clearTimeout(timer);
                running = false;
                trigger.disabled = false;
            }
        });
    });

    // AI Vision OCR điền nháp biểu mẫu phiếu Chăm sóc / Xuất bán (không tự gửi/lưu)
    document.querySelectorAll('[data-ai-ocr-ticket]').forEach(box => {
        const ticketType = box.dataset.aiOcrTicket;
        const ocrUrl = box.dataset.ocrUrl;
        const fileInput = box.querySelector('.js-ocr-file');
        const submitBtn = box.querySelector('.js-ocr-submit');
        const statusEl = box.querySelector('.js-ocr-status');
        if (!ticketType || !ocrUrl || !fileInput || !submitBtn || !statusEl) return;

        const setStatus = (text, kind) => {
            statusEl.textContent = text;
            statusEl.className = `small mt-2 js-ocr-status ${kind === 'error' ? 'text-danger fw-semibold' : (kind === 'success' ? 'text-success fw-semibold' : 'text-muted')}`;
            statusEl.hidden = false;
        };

        const fillField = (selector, val) => {
            if (val === null || val === undefined || val === '') return false;
            const el = document.querySelector(selector);
            if (!el) return false;
            el.value = String(val);
            el.dispatchEvent(new Event('input', { bubbles: true }));
            el.dispatchEvent(new Event('change', { bubbles: true }));
            return true;
        };

        submitBtn.addEventListener('click', async () => {
            const file = fileInput.files?.[0];
            if (!file) {
                setStatus('Vui lòng chọn một tệp ảnh phiếu trước khi bấm Đọc ảnh.', 'error');
                return;
            }
            if (file.size > 5 * 1024 * 1024) {
                setStatus('Ảnh vượt quá giới hạn 5 MB.', 'error');
                return;
            }

            const form = box.closest('form');
            const token = form?.querySelector('input[name="__RequestVerificationToken"]')?.value
                ?? document.querySelector('input[name="__RequestVerificationToken"]')?.value ?? '';

            const fd = new FormData();
            fd.append('image', file);
            fd.append('ticketType', ticketType);

            submitBtn.disabled = true;
            fileInput.disabled = true;
            setStatus('PigFarmAI đang đọc số liệu từ ảnh phiếu...', 'info');

            try {
                const resp = await fetch(ocrUrl, {
                    method: 'POST',
                    credentials: 'same-origin',
                    headers: { 'RequestVerificationToken': token },
                    body: fd
                });
                const isJson = resp.headers.get('content-type')?.includes('application/json');
                if (!isJson) throw new Error('Không thể gửi ảnh. Vui lòng tải lại trang và thử lại.');
                const data = await resp.json();
                if (!resp.ok || !data.fields) throw new Error(data.error || 'Không trích xuất được số liệu từ ảnh.');

                const f = data.fields;
                let filled = 0;
                if (ticketType === 'CHAM_SOC') {
                    if (fillField('#inputSoKgCam', f.soKgCam)) filled++;
                    if (fillField('#inputSoConChet', f.soConChet)) filled++;
                    if (fillField('#NguyenNhanChet', f.nguyenNhanChet)) filled++;
                    if (fillField('#txtBieuHienQuanSat', f.bieuHienQuanSat)) filled++;
                } else if (ticketType === 'XUAT_BAN') {
                    if (fillField('#inputXuatSoLuong', f.soLuongXuat)) filled++;
                    if (fillField('#inputXuatTongKg', f.tongKhoiLuongKg)) filled++;
                    if (fillField('#ThuongLai', f.thuongLai)) filled++;
                    if (fillField('#SoChungTu', f.soChungTu)) filled++;
                    if (fillField('#GhiChu', f.ghiChu)) filled++;
                }

                if (filled === 0) {
                    setStatus('AI không tìm thấy số liệu rõ ràng trong ảnh. Vui lòng chụp rõ hơn hoặc nhập tay.', 'error');
                } else {
                    setStatus(`${data.notice || 'Đã điền nháp từ ảnh.'} (Đã điền ${filled} trường — hãy kiểm tra kỹ trước khi lưu).`, 'success');
                }
            } catch (ex) {
                setStatus(ex.message || 'Lỗi khi đọc ảnh phiếu.', 'error');
            } finally {
                submitBtn.disabled = false;
                fileInput.disabled = false;
            }
        });
    });
});
