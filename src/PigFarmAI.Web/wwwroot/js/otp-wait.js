(() => {
    const button = document.querySelector('button[data-wait]');
    if (!button || !Number(button.dataset.wait)) return;
    const end = Date.now() + Number(button.dataset.wait) * 1000;
    function tick() {
        const seconds = Math.max(0, Math.ceil((end - Date.now()) / 1000));
        button.disabled = seconds > 0;
        button.textContent = seconds ? 'Gửi lại sau ' + seconds + ' giây' : 'Gửi lại mã';
        if (seconds) setTimeout(tick, 1000);
    }
    tick();
})();

(() => {
    const timer = document.querySelector('[data-expiry]');
    if (!timer) return;
    const end = Date.now() + Number(timer.dataset.expiry) * 1000;
    function tick() {
        const seconds = Math.max(0, Math.ceil((end - Date.now()) / 1000));
        const time = [Math.floor(seconds / 60), seconds % 60].map(n => String(n).padStart(2, '0')).join(':');
        timer.textContent = seconds ? 'Mã hết hạn sau ' + time : 'Mã đã hết hạn. Hãy yêu cầu mã mới.';
        if (seconds) setTimeout(tick, 1000);
    }
    tick();
})();

const digits = document.querySelector('.otp-digits');
digits?.addEventListener('input', () => {
    const clean = digits.value.replace(/[\s-]/g, '');
    if (/^[0-9]{6}$/.test(clean)) digits.value = clean;
});
