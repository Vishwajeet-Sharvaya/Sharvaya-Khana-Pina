window.exportTableToCsv = function (tableSelector, filePrefix) {
    const table = document.querySelector(tableSelector);
    if (!table) return;
    const rows = Array.from(table.querySelectorAll('tr'));
    const csv = rows.map(row => {
        const cols = Array.from(row.querySelectorAll('th, td'));
        // Skip last Actions column if header says Actions/Action
        const limit = cols.length > 1 && /action/i.test(table.querySelector('thead tr th:last-child')?.textContent || '') ? cols.length - 1 : cols.length;
        return cols.slice(0, limit).map(c => {
            const text = (c.innerText || c.textContent || '').replace(/\s+/g, ' ').trim();
            return '"' + text.replace(/"/g, '""') + '"';
        }).join(',');
    }).join('\r\n');

    const blob = new Blob(['\uFEFF' + csv], { type: 'text/csv;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    const today = new Date().toISOString().slice(0, 10);
    a.href = url;
    a.download = `${filePrefix}_${today}.csv`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
    if (typeof window.showPosToast === 'function') {
        window.showPosToast(`Exported ${filePrefix}_${today}.csv`, 'success', null, 'Export Complete');
    }
};

// Reusable Client-Side Table Pagination across all modules
window.initTablePagination = function (tableEl, defaultPageSize = 10) {
    if (!tableEl || tableEl.dataset.paginated === '1') return;
    const tbody = tableEl.querySelector('tbody');
    if (!tbody) return;
    const allRows = Array.from(tbody.querySelectorAll('tr'));
    // Skip empty-state single-row tables or tiny tables
    if (allRows.length <= 1) return;

    tableEl.dataset.paginated = '1';
    let currentPage = 1;
    let pageSize = defaultPageSize;

    const wrap = document.createElement('div');
    wrap.className = 'sp-pagination-bar d-flex flex-wrap align-items-center justify-content-between gap-2 px-3 py-2 border-top bg-body-tertiary small';
    wrap.innerHTML = `
        <div class="d-flex align-items-center gap-2 text-muted">
            <span>Rows:</span>
            <select class="form-select form-select-sm bg-body sp-page-size" style="width: auto;">
                <option value="10" selected>10</option>
                <option value="25">25</option>
                <option value="50">50</option>
                <option value="100">100</option>
            </select>
            <span class="sp-page-info"></span>
        </div>
        <nav aria-label="Table pagination">
            <ul class="pagination pagination-sm mb-0 sp-page-links"></ul>
        </nav>
    `;

    const container = tableEl.closest('.table-responsive') || tableEl.parentElement;
    container.insertAdjacentElement('afterend', wrap);

    const sizeSel = wrap.querySelector('.sp-page-size');
    const infoEl = wrap.querySelector('.sp-page-info');
    const linksEl = wrap.querySelector('.sp-page-links');

    function renderPage() {
        const total = allRows.length;
        const totalPages = Math.max(1, Math.ceil(total / pageSize));
        if (currentPage > totalPages) currentPage = totalPages;

        const start = (currentPage - 1) * pageSize;
        const end = Math.min(start + pageSize, total);

        allRows.forEach((tr, idx) => {
            tr.style.display = (idx >= start && idx < end) ? '' : 'none';
        });

        infoEl.textContent = `Showing ${start + 1}–${end} of ${total}`;

        let html = `<li class="page-item ${currentPage === 1 ? 'disabled' : ''}">
            <button type="button" class="page-link" data-page="${currentPage - 1}">&laquo;</button></li>`;

        const maxButtons = 5;
        let pStart = Math.max(1, currentPage - 2);
        let pEnd = Math.min(totalPages, pStart + maxButtons - 1);
        if (pEnd - pStart < maxButtons - 1) pStart = Math.max(1, pEnd - maxButtons + 1);

        for (let p = pStart; p <= pEnd; p++) {
            html += `<li class="page-item ${p === currentPage ? 'active' : ''}">
                <button type="button" class="page-link" data-page="${p}">${p}</button></li>`;
        }

        html += `<li class="page-item ${currentPage === totalPages ? 'disabled' : ''}">
            <button type="button" class="page-link" data-page="${currentPage + 1}">&raquo;</button></li>`;

        linksEl.innerHTML = html;
        linksEl.querySelectorAll('button.page-link').forEach(btn => {
            btn.addEventListener('click', () => {
                const target = parseInt(btn.getAttribute('data-page'));
                if (!isNaN(target) && target >= 1 && target <= totalPages && target !== currentPage) {
                    currentPage = target;
                    renderPage();
                }
            });
        });
    }

    sizeSel.addEventListener('change', () => {
        pageSize = parseInt(sizeSel.value) || 10;
        currentPage = 1;
        renderPage();
    });

    renderPage();
};

document.addEventListener('DOMContentLoaded', () => {
    document.querySelectorAll('.table-responsive table.table').forEach(tbl => {
        if (tbl.id === 'itemsTable' || tbl.closest('.modal')) return;
        window.initTablePagination(tbl, 10);
    });
});

(function () {
    const meta = {
        danger:  { title: 'Validation Required', icon: 'bi-exclamation-circle-fill' },
        warning: { title: 'Attention Needed',    icon: 'bi-exclamation-triangle-fill' },
        success: { title: 'Success',             icon: 'bi-check-circle-fill' },
        info:    { title: 'Notice',              icon: 'bi-info-circle-fill' }
    };

    function resolveEl(target) {
        if (!target) return null;
        if (typeof target === 'string') {
            return document.getElementById(target.replace(/^#/, '')) || document.querySelector(target);
        }
        return target;
    }

    function escapeHtml(str) {
        const div = document.createElement('div');
        div.textContent = str ?? '';
        return div.innerHTML;
    }

    window.markFieldInvalid = function (target) {
        const el = resolveEl(target);
        if (!el) return;
        el.classList.add('is-invalid');
        const clear = () => el.classList.remove('is-invalid');
        el.addEventListener('input', clear, { once: true });
        el.addEventListener('change', clear, { once: true });
        el.focus();
    };

    window.showPosToast = function (message, type = 'danger', focusTarget = null, customTitle = null) {
        const container = document.getElementById('posToastContainer');
        const cfg = meta[type] || meta.danger;

        if (focusTarget) {
            window.markFieldInvalid(focusTarget);
        }

        if (!container) return;

        // Avoid duplicate identical toasts stacked on rapid clicks
        container.innerHTML = '';

        const toast = document.createElement('div');
        toast.className = `pos-toast pos-toast-${type}`;
        toast.setAttribute('role', 'alert');
        toast.innerHTML = `
            <span class="pos-toast-icon"><i class="bi ${cfg.icon}"></i></span>
            <div class="flex-grow-1 min-w-0">
                <div class="pos-toast-title">${escapeHtml(customTitle || cfg.title)}</div>
                <div class="pos-toast-msg">${escapeHtml(message)}</div>
            </div>
            <button type="button" class="btn-close btn-sm ms-2 flex-shrink-0" aria-label="Close"></button>
        `;

        const dismiss = () => {
            if (!toast.parentNode) return;
            toast.style.transition = 'opacity 0.18s ease, transform 0.18s ease';
            toast.style.opacity = '0';
            toast.style.transform = 'translateY(-6px)';
            setTimeout(() => toast.remove(), 180);
        };

        toast.querySelector('.btn-close')?.addEventListener('click', dismiss);
        container.appendChild(toast);
        setTimeout(dismiss, 4500);
    };

    window.showInlineValidation = function (containerId, message, focusTarget = null, type = 'danger') {
        const box = resolveEl(containerId);
        if (focusTarget) {
            window.markFieldInvalid(focusTarget);
        }
        if (box) {
            const icon = type === 'success' ? 'bi-check-circle-fill' : type === 'info' ? 'bi-info-circle-fill' : 'bi-exclamation-circle-fill';
            box.className = type === 'danger'
                ? 'pos-inline-error'
                : `alert alert-${type} py-2 px-3 d-flex align-items-center gap-2 mb-0 small fw-semibold`;
            box.innerHTML = `<i class="bi ${icon} flex-shrink-0"></i><span>${escapeHtml(message)}</span>`;
            box.classList.remove('d-none');
        } else {
            window.showPosToast(message, type, focusTarget);
        }
    };

    window.clearInlineValidation = function (containerId, ...targets) {
        const box = resolveEl(containerId);
        if (box) {
            box.classList.add('d-none');
            box.textContent = '';
        }
        targets.forEach(t => resolveEl(t)?.classList.remove('is-invalid'));
    };

    window.confirmPosAction = function (formOrEvent, message, confirmLabel = 'Confirm', variant = 'danger') {
        const form = formOrEvent && formOrEvent.tagName === 'FORM'
            ? formOrEvent
            : (formOrEvent?.target?.closest ? formOrEvent.target.closest('form') : null);

        const modalEl = document.getElementById('posConfirmModal');
        if (!modalEl || !form || typeof bootstrap === 'undefined') {
            return true;
        }

        document.getElementById('posConfirmMessage').textContent = message || 'Are you sure you want to continue?';
        const okBtn = document.getElementById('posConfirmOkBtn');
        okBtn.className = `btn rounded-pill px-4 fw-bold ${variant === 'success' ? 'btn-saffron' : 'btn-danger'}`;
        okBtn.textContent = confirmLabel;

        okBtn.onclick = function () {
            bootstrap.Modal.getInstance(modalEl)?.hide();
            form.submit();
        };

        bootstrap.Modal.getOrCreateInstance(modalEl).show();
        return false;
    };

    // ================= MODULE TRANSITION LOADER =================
    let loaderHideTimer = null;

    window.showModuleLoader = function (label) {
        const ov = document.getElementById('moduleLoaderOverlay');
        const st = document.getElementById('moduleLoaderStatus');
        if (!ov) return;
        const text = label ? `Loading ${label}...` : 'Loading...';
        if (st) st.textContent = text;
        try { sessionStorage.setItem('spSwitchingModule', text); } catch { }
        ov.classList.add('active');
        clearTimeout(loaderHideTimer);
        loaderHideTimer = setTimeout(() => window.hideModuleLoader(true), 8000);
    };

    window.hideModuleLoader = function (clearStorage = true) {
        clearTimeout(loaderHideTimer);
        if (clearStorage) {
            try { sessionStorage.removeItem('spSwitchingModule'); } catch { }
        }
        document.getElementById('moduleLoaderOverlay')?.classList.remove('active');
    };

    document.addEventListener('click', function (e) {
        if (e.defaultPrevented || e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
        const link = e.target.closest('a[href]');
        if (!link) return;

        const href = link.getAttribute('href') || '';
        if (!href || href.startsWith('#') || href.startsWith('javascript:') || href.startsWith('mailto:')) return;
        if (link.hasAttribute('download') || link.getAttribute('target') === '_blank' || link.dataset.bsToggle || link.hasAttribute('data-no-loader')) return;

        // Show loader when navigating between same-origin modules
        try {
            const url = new URL(link.href, window.location.origin);
            if (url.origin !== window.location.origin) return;
            if (url.pathname === window.location.pathname && url.search === window.location.search) return;

            const spanText = link.querySelector('span')?.textContent?.trim();
            const rawText = (spanText || link.textContent || '').replace(/\s+/g, ' ').trim();
            const label = rawText && rawText.length <= 28 ? rawText : '';
            window.showModuleLoader(label);
        } catch { }
    });

    function settleLoaderOnReady() {
        try {
            const pending = sessionStorage.getItem('spSwitchingModule');
            if (pending) {
                sessionStorage.removeItem('spSwitchingModule');
                setTimeout(() => window.hideModuleLoader(true), 280);
                return;
            }
        } catch { }
        window.hideModuleLoader(true);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', settleLoaderOnReady);
    } else {
        settleLoaderOnReady();
    }

    window.addEventListener('pageshow', function (e) {
        if (e.persisted) {
            window.hideModuleLoader(true);
        }
    });
})();
