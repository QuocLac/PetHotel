const page = document.querySelector('[data-booking-page]');

if (page) {
    setupMotion(page);
    setupDates(page.querySelector('[data-stay-dates]'));
    setupPetPicker(page.querySelector('[data-pet-picker]'));
    setupPetPreviews(page);
    setupRoomGallery(page);
    setupPhotoFallbacks(page);
}

function setupMotion(root) {
    const preference = window.matchMedia('(prefers-reduced-motion: reduce)');
    if (preference.matches || !Element.prototype.animate) return;

    const enter = element => {
        if (preference.matches || element.contains(document.activeElement)) return;
        element.animate(
            [{ opacity: .35, translate: '0 14px' }, { opacity: 1, translate: '0 0' }],
            { duration: 460, easing: 'cubic-bezier(.2,.75,.25,1)' }
        );
    };
    root.querySelectorAll('[data-booking-enter]').forEach(enter);
    if (!('IntersectionObserver' in window)) return;

    const observer = new IntersectionObserver(entries => {
        for (const entry of entries) {
            if (!entry.isIntersecting) continue;
            observer.unobserve(entry.target);
            enter(entry.target);
        }
    }, { threshold: .12 });
    root.querySelectorAll('[data-booking-reveal]').forEach(element => observer.observe(element));
}

function setupDates(form) {
    if (!form) return;
    const arrival = form.querySelector('[name="from"]');
    const departure = form.querySelector('[name="to"]');
    const dropOff = form.querySelector('[name="dropOff"]');
    const pickUp = form.querySelector('[name="pickUp"]');
    const duration = form.querySelector('[data-stay-duration]');
    const minutesOfDay = value => {
        const [hours, minutes] = value.split(':').map(Number);
        return hours * 60 + minutes;
    };
    let customPickUp = Boolean(pickUp.value && pickUp.value !== dropOff.value);
    const sync = (suggestDate = false) => {
        departure.min = arrival.value;
        if (suggestDate && arrival.value && (!departure.value || departure.value < arrival.value))
            departure.value = new Date(arrival.valueAsNumber + 86400000).toISOString().slice(0, 10);
        if (!customPickUp && dropOff.value) pickUp.value = dropOff.value;
        const invalidTime = arrival.value && departure.value === arrival.value && dropOff.value && pickUp.value &&
            pickUp.value <= dropOff.value;
        pickUp.setCustomValidity(invalidTime ? 'Giờ đón phải sau giờ gửi nếu gửi và đón cùng ngày.' : '');
        const minutes = (departure.valueAsNumber - arrival.valueAsNumber) / 60000 +
            minutesOfDay(pickUp.value) - minutesOfDay(dropOff.value);
        duration.hidden = !(minutes > 0);
        if (minutes > 0) {
            const days = Math.floor(minutes / 1440);
            const hours = Math.floor(minutes % 1440 / 60);
            const tail = minutes % 60;
            duration.textContent = ['Thời lượng dự kiến ·', days ? days + ' ngày' : '',
                hours ? hours + ' giờ' : '', tail ? tail + ' phút' : ''].filter(Boolean).join(' ');
        }
    };
    sync();
    arrival.addEventListener('change', () => sync(true));
    departure.addEventListener('change', () => sync());
    dropOff.addEventListener('input', () => sync());
    pickUp.addEventListener('input', () => {
        customPickUp = Boolean(pickUp.value);
        sync();
    });
}

function setupPetPicker(form) {
    if (!form) return;
    const choices = Array.from(form.querySelectorAll('[name="PetIds"]:enabled'));
    if (!choices.length) return;
    const countLabel = form.querySelector('[data-pet-count]');
    const feedback = form.querySelector('[data-pet-feedback]');
    const maxPets = Math.min(10, Number(form.dataset.maxPets));
    const maxWeight = Number(form.dataset.maxWeight) * 100;

    function selected() {
        return choices.filter(choice => choice.checked);
    }

    function exceedsLimit(selection) {
        if (selection.length > maxPets) return 'Phòng này chỉ nhận tối đa ' + maxPets + ' bé.';
        const weight = selection.reduce((total, choice) => total + Math.round(Number(choice.dataset.petWeight) * 100), 0);
        return maxWeight && weight > Math.round(maxWeight)
            ? 'Các bé đã chọn vượt tổng cân nặng của phòng. Bạn hãy bớt một bé hoặc chọn phòng khác.'
            : '';
    }

    function update() {
        countLabel.textContent = 'Đã chọn ' + selected().length + ' bé';
    }

    form.addEventListener('change', event => {
        if (!choices.includes(event.target)) return;
        const message = event.target.checked ? exceedsLimit(selected()) : '';
        if (message) event.target.checked = false;
        feedback.textContent = message;
        update();
    });

    form.addEventListener('submit', event => {
        const selection = selected();
        const message = selection.length ? exceedsLimit(selection) : 'Hãy chọn ít nhất một bé để xem tổng tiền.';
        if (!message) return;
        event.preventDefault();
        feedback.textContent = message;
        choices[0].focus();
    });
    update();
}

function setupPetPreviews(root) {
    const triggers = root.querySelectorAll('[data-pet-preview]');
    for (const trigger of triggers) {
        const dialog = document.getElementById(trigger.dataset.petPreview);
        if (!dialog || typeof dialog.showModal !== 'function') continue;
        trigger.setAttribute('aria-haspopup', 'dialog');
        trigger.addEventListener('click', event => {
            if (event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
            event.preventDefault();
            dialog.showModal();
            dialog.addEventListener('close', () => trigger.focus(), { once: true });
        });
    }
}

function setupRoomGallery(root) {
    const gallery = root.querySelector('.booking-gallery');
    const main = gallery?.querySelector('.booking-room-photo img');
    if (!main) return;
    const note = gallery.querySelector('[data-room-photo-note]');
    const thumbnails = Array.from(gallery.querySelectorAll('[data-booking-photo]'));
    const photoField = root.querySelector('input[name="photo"]');
    gallery.addEventListener('click', event => {
        const link = event.target.closest('[data-booking-photo]');
        if (!link || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        if (link.hasAttribute('aria-current')) return;
        for (const thumbnail of thumbnails) thumbnail.removeAttribute('aria-current');
        link.setAttribute('aria-current', 'true');
        note.textContent = link.dataset.photoLabel || '';
        note.hidden = !note.textContent;
        main.alt = link.dataset.photoCaption;
        main.hidden = false;
        delete main.dataset.roomAttempts;
        main.src = link.dataset.bookingPhoto;
        if (photoField) photoField.value = link.dataset.photoId;
    });
}

function setupPhotoFallbacks(root) {
    for (const image of root.querySelectorAll('.booking-pet-portrait img, .booking-room-photo img, .booking-thumbnails img')) {
        const fallback = () => {
            const cover = image.closest('.booking-room-photo');
            const note = cover?.querySelector('[data-room-photo-note]');
            const failed = image.getAttribute('src');
            const attempted = (image.dataset.roomAttempts || '').split('|');
            attempted.push(failed);
            image.dataset.roomAttempts = attempted.join('|');
            const reference = [image.dataset.roomFallback, image.dataset.roomSecondaryFallback]
                .find(url => url && !attempted.includes(url));
            if (reference) {
                image.alt = image.dataset.roomFallbackAlt || '';
                image.src = reference;
                if (note) { note.textContent = 'Ảnh gợi ý không gian'; note.hidden = false; }
                return;
            }
            const thumbnail = image.closest('[data-booking-photo]');
            if (thumbnail) {
                thumbnail.hidden = true;
                const list = thumbnail.closest('.booking-thumbnails');
                list.hidden = !list.querySelector('[data-booking-photo]:not([hidden])');
            }
            image.hidden = true;
            if (note) {
                note.textContent = 'Ảnh tạm thời chưa có';
                note.hidden = false;
            }
        };
        image.addEventListener('error', fallback);
        if (image.complete && image.naturalWidth === 0) fallback();
    }
}
