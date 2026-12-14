// Local previews only: never upload before explicit form submission.
for (const form of document.querySelectorAll(".rv-form")) {
    const input = form.querySelector('input[type=file][name=Photos]');
    const preview = form.querySelector("[data-review-previews]");
    if (!input || !preview) continue;
    let urls = [];
    const clear = () => { for (const url of urls) URL.revokeObjectURL(url); urls = []; preview.replaceChildren(); };
    input.addEventListener("change", () => {
        clear(); const files = Array.from(input.files ?? []);
        if (files.length > 5 || files.some(f => f.size > 2 * 1024 * 1024 || f.size === 0)) {
            input.setCustomValidity("Chọn tối đa 5 ảnh, mỗi ảnh không vượt 2 MB."); input.reportValidity(); return;
        }
        input.setCustomValidity("");
        for (const file of files) {
            const url = URL.createObjectURL(file); urls.push(url);
            const image = document.createElement("img"); image.src = url; image.alt = "Ảnh xem trước";
            image.width = 96; image.height = 96; preview.append(image);
        }
    });
    window.addEventListener("pagehide", clear, { once: true });
}
