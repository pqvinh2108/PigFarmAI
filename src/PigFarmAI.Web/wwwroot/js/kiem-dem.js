(() => {
    const form = document.querySelector("[data-count-preview]");
    if (!form) return;

    const batch = form.elements.LoId;
    const time = form.elements.PhatSinhLuc;
    const actual = form.elements.SoThucTe;
    const message = form.querySelector("[data-count-message]");
    const values = form.querySelector("[data-count-values]");
    const tickets = form.querySelector("[data-count-tickets]");
    const number = new Intl.NumberFormat("vi-VN");
    const pigs = value => `${number.format(value)} con`;
    let comparison;
    let request;

    function updateMessage() {
        if (!comparison) return;
        if (actual.value === "" || !actual.validity.valid) {
            message.textContent = "Nhập số con thực tế để xem chênh lệch.";
            return;
        }
        const difference = actual.valueAsNumber - comparison.tonDuKien;
        if (difference === 0) {
            message.textContent = comparison.haoHutChoDuyet
                ? "Số đếm khớp tồn dự kiến. Gửi kết quả để quản lý xem cùng phiếu hao hụt đã có."
                : "Số đếm khớp tồn sổ. Bạn có thể gửi kết quả.";
            return;
        }
        message.textContent = `Còn ${difference < 0 ? "thiếu" : "thừa"} ${pigs(Math.abs(difference))} so với tồn dự kiến. Gửi kết quả để người duyệt kiểm tra chênh lệch.`;
    }

    async function loadComparison() {
        request?.abort();
        comparison = null;
        values.hidden = true;
        tickets.hidden = true;
        if (!batch.value || !time.value) {
            message.textContent = "Chọn lô và thời điểm để xem tồn đàn.";
            return;
        }

        const controller = new AbortController();
        request = controller;
        const url = new URL(form.dataset.countPreview, location.href);
        url.search = new URLSearchParams({ loId: batch.value, phatSinhLuc: time.value });
        message.textContent = "Đang đọc tồn đàn…";
        try {
            const response = await fetch(url, { signal: controller.signal });
            if (!response.ok) throw new Error();
            const result = await response.json();
            if (controller.signal.aborted) return;
            comparison = result;
            form.querySelector("[data-count-book]").textContent = pigs(result.tonSo);
            form.querySelector("[data-count-pending]").textContent = pigs(result.haoHutChoDuyet);
            form.querySelector("[data-count-estimate]").textContent = pigs(result.tonDuKien);
            values.hidden = false;
            if (result.phieuHaoHut.length) {
                tickets.textContent = "Phiếu chờ duyệt: " + result.phieuHaoHut.map(t => t.maPhieu).join(", ");
                tickets.hidden = false;
            }
            updateMessage();
        } catch {
            if (!controller.signal.aborted) {
                message.textContent = "Chưa xem được tồn đàn. Kiểm tra lại lô và thời điểm kiểm đếm.";
            }
        }
    }

    batch.addEventListener("change", loadComparison);
    time.addEventListener("change", loadComparison);
    actual.addEventListener("input", updateMessage);
    loadComparison();
})();
