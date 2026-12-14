const gripSelector = "button[data-reorder-grip]";
const rowSelector = "[data-reorder-item]";

export function focusGrip(list, itemId) {
    list.querySelector(`[data-reorder-item="${itemId}"] ${gripSelector}`)?.focus({ preventScroll: true });
}

export function connect(list, callback) {
    const listeners = new AbortController();
    const options = { signal: listeners.signal };
    let press;
    let target;
    let suppressClick = false;

    function showTarget(row) {
        if (row === target) return;
        target?.removeAttribute("data-pointer-target");
        target = row;
        target?.setAttribute("data-pointer-target", "");
    }

    function hitTest(event, source) {
        const row = document.elementFromPoint(event.clientX, event.clientY)?.closest(rowSelector);
        return row && row !== source && row.parentElement === list
            && row.dataset.reorderGroup === source.dataset.reorderGroup
            && row.querySelector(`${gripSelector}:enabled`) ? row : null;
    }

    function finish(event, commit = false) {
        if (!press || (event && press.id !== event.pointerId)) return;
        const { id, grip, row, preview, listId, group } = press;
        const destination = commit && preview && !grip.disabled && row.parentElement === list
            && list.dataset.reorderList === listId && row.dataset.reorderGroup === group
            ? hitTest(event, row) : null;
        press = null;
        if (!commit) suppressClick = true;
        if (grip.hasPointerCapture(id)) grip.releasePointerCapture(id);
        preview?.remove();
        row.removeAttribute("data-pointer-held");
        list.removeAttribute("data-pointer-reordering");
        showTarget(null);
        if (destination) {
            return callback.invokeMethodAsync("CommitPointerReorder", Number(listId),
                Number(row.dataset.reorderItem), Number(destination.dataset.reorderItem));
        }
    }

    list.addEventListener("pointerdown", event => {
        const grip = event.target.closest(`${gripSelector}:enabled`);
        if (!grip || press || !event.isPrimary || event.button !== 0) return;
        const row = grip.closest(rowSelector);
        suppressClick = false;
        press = {
            id: event.pointerId, grip, row, listId: list.dataset.reorderList, group: row.dataset.reorderGroup,
            x: event.clientX, y: event.clientY
        };
        grip.setPointerCapture(event.pointerId);
    }, options);

    list.addEventListener("pointermove", event => {
        if (!press || press.id !== event.pointerId) return;
        const { clientX, clientY } = event;
        const { x, y, row, grip, listId, group } = press;
        if (grip.disabled || row.parentElement !== list || list.dataset.reorderList !== listId
            || row.dataset.reorderGroup !== group) {
            finish(event);
            return;
        }

        if (!press.preview) {
            if (Math.hypot(clientX - x, clientY - y) < 5) return;
            suppressClick = true;
            const rect = row.getBoundingClientRect();
            const preview = document.createElement("div");
            preview.className = row.className;
            preview.setAttribute("data-pointer-preview", "");
            preview.setAttribute("aria-hidden", "true");
            preview.inert = true;
            preview.append(row.firstElementChild.cloneNode(true));
            preview.style.width = `${rect.width}px`;
            document.body.append(preview);
            press.preview = preview;
            press.offsetX = x - rect.left;
            list.setAttribute("data-pointer-reordering", "");
            row.setAttribute("data-pointer-held", "");
        }

        const { width, height } = press.preview.getBoundingClientRect();
        const { clientWidth, clientHeight } = document.documentElement;
        const gap = event.pointerType === "touch" ? 24 : 8;
        const above = clientY - height - gap;
        const left = Math.max(8, Math.min(clientX - press.offsetX, clientWidth - width - 8));
        const top = Math.max(8, Math.min(above >= 8 ? above : clientY + gap, clientHeight - height - 8));
        press.preview.style.transform = `translate(${left}px, ${top}px)`;
        showTarget(hitTest(event, row));
    }, options);

    list.addEventListener("pointerup", event => finish(event, true), options);
    list.addEventListener("pointercancel", event => finish(event), options);
    document.addEventListener("lostpointercapture", event => finish(event), options);
    window.addEventListener("blur", () => finish(), options);
    document.addEventListener("keydown", event => {
        if (event.key === "Escape" && press) {
            event.preventDefault();
            finish();
        } else if ((event.key === "ArrowUp" || event.key === "ArrowDown")
            && list.contains(event.target) && event.target.matches(`${gripSelector}[aria-pressed="true"]`)) {
            event.preventDefault();
        }
    }, options);

    list.addEventListener("click", event => {
        if (suppressClick && event.detail > 0) {
            suppressClick = false;
            event.preventDefault();
            event.stopImmediatePropagation();
        }
    }, { ...options, capture: true });

    // Let subsequent pointer clicks elsewhere in the list behave normally even if release did not generate a click.
    list.addEventListener("pointerdown", () => { if (!press) suppressClick = false; }, { ...options, capture: true });

    return {
        disconnect() {
            finish();
            listeners.abort();
        }
    };
}
