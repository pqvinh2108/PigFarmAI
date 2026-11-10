'use strict';
document.addEventListener('DOMContentLoaded', () => {
    const form = document.getElementById('aiForm');
    if (!form) return;
    const input = document.getElementById('aiQuestion');
    const send = document.getElementById('aiSubmit');
    const reset = document.getElementById('newConversation');
    const messages = document.getElementById('aiMessages');
    const error = document.getElementById('aiError');
    const count = document.getElementById('aiLength');
    const enabled = form.dataset.configured === 'true';
    let history = [];
    let busy = false;
    const welcome = messages.firstElementChild.cloneNode(true);
    function append(role, text) {
        const article = document.createElement('article');
        article.className = `ai-message ${role === 'user' ? 'ai-message-user' : ''}`;
        const label = document.createElement('span'); label.className = 'ai-speaker';
        label.textContent = role === 'user' ? 'BẠN' : 'PIGFARM COPILOT';
        const paragraph = document.createElement('p'); paragraph.textContent = text;
        article.append(label, paragraph); messages.append(article); messages.scrollTop = messages.scrollHeight;
        return article;
    }
    function setBusy(value) {
        busy = value; input.disabled = value || !enabled; send.disabled = value || !enabled; reset.disabled = value;
        send.textContent = value ? 'Đang trả lời…' : 'Gửi câu hỏi';
        form.setAttribute('aria-busy', String(value));
        document.querySelectorAll('.ai-suggestion').forEach(button => { button.disabled = value || !enabled; });
    }
    input.addEventListener('input', () => { count.textContent = String(input.value.length); });
    document.querySelectorAll('.ai-suggestion').forEach(button => button.addEventListener('click', () => {
        input.value = button.textContent.trim(); input.dispatchEvent(new Event('input')); input.focus();
    }));
    reset.addEventListener('click', () => {
        if (busy) return;
        history = []; messages.replaceChildren(welcome.cloneNode(true)); error.hidden = true;
        input.value = ''; count.textContent = '0'; if (enabled) input.focus();
    });
    form.addEventListener('submit', async event => {
        event.preventDefault();
        const question = input.value.trim();
        if (busy || !enabled || !question || question.length > 2000) return;
        error.hidden = true; setBusy(true);
        append('user', question);
        const pending = append('assistant', 'Đang chờ phản hồi từ OpenAI…');
        const controller = new AbortController(); const timer = setTimeout(() => controller.abort(), 60000);
        try {
            const response = await fetch(form.action, {
                method: 'POST', credentials: 'same-origin', signal: controller.signal,
                headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': form.querySelector('[name="__RequestVerificationToken"]').value },
                body: JSON.stringify({ message: question, history })
            });
            if (response.redirected || response.status === 401 || response.status === 403)
                throw new Error('Phiên đăng nhập đã hết hạn hoặc bạn chưa có quyền. Vui lòng đăng nhập lại.');
            if (!response.headers.get('content-type')?.includes('application/json'))
                throw new Error('Không gửi được yêu cầu. Hãy tải lại trang rồi thử lại.');
            const result = await response.json();
            if (!response.ok || !result.answer) throw new Error(result.error || 'AI chưa trả lời được. Vui lòng thử lại.');
            pending.remove(); append('assistant', result.answer);
            history.push({ role: 'user', content: question }, { role: 'assistant', content: result.answer.slice(0, 6000) });
            while (history.length > 6 || history.reduce((total, turn) => total + turn.content.length, 0) > 10000) history.splice(0, 2);
            input.value = ''; count.textContent = '0';
        } catch (failure) {
            pending.remove(); error.textContent = failure.name === 'AbortError' ? 'Yêu cầu quá thời gian chờ. Vui lòng thử lại.' : failure.message;
            error.hidden = false;
        } finally {
            clearTimeout(timer); setBusy(false); input.focus();
        }
    });
});