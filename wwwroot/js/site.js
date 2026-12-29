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

// ================= UNIVERSAL CLIENT-SIDE PAGINATION (TABLES & CARD GRIDS) =================
(function () {
    function buildPaginationBar(labelText, sizes, defaultSize) {
        const wrap = document.createElement('div');
        wrap.className = 'sp-pagination-bar d-flex flex-wrap align-items-center justify-content-between gap-2 px-3 py-2 border-top bg-body-tertiary small rounded-bottom-4';
        const opts = sizes.map(s => `<option value="${s}" ${s === defaultSize ? 'selected' : ''}>${s}</option>`).join('');
        wrap.innerHTML = `
            <div class="d-flex align-items-center gap-2 text-muted sp-page-controls">
                <span>${labelText}:</span>
                <select class="form-select form-select-sm bg-body sp-page-size" style="width:auto;min-width:64px;">${opts}</select>
                <span class="sp-page-info text-nowrap"></span>
            </div>
            <nav aria-label="Module pagination">
                <ul class="pagination pagination-sm mb-0 sp-page-links"></ul>
            </nav>
        `;
        return wrap;
    }

    function renderPagerButtons(linksEl, currentPage, totalPages, onNavigate) {
        const maxButtons = window.innerWidth < 576 ? 3 : 5;
        let pStart = Math.max(1, currentPage - Math.floor(maxButtons / 2));
        let pEnd = Math.min(totalPages, pStart + maxButtons - 1);
        if (pEnd - pStart < maxButtons - 1) pStart = Math.max(1, pEnd - maxButtons + 1);

        let html = `
            <li class="page-item ${currentPage === 1 ? 'disabled' : ''}">
                <button type="button" class="page-link" data-page="${currentPage - 1}" aria-label="Previous">&laquo;</button>
            </li>`;

        if (pStart > 1) {
            html += `<li class="page-item"><button type="button" class="page-link" data-page="1">1</button></li>`;
            if (pStart > 2) html += `<li class="page-item disabled"><span class="page-link">&hellip;</span></li>`;
        }

        for (let p = pStart; p <= pEnd; p++) {
            html += `<li class="page-item ${p === currentPage ? 'active' : ''}">
                <button type="button" class="page-link" data-page="${p}">${p}</button>
            </li>`;
        }

        if (pEnd < totalPages) {
            if (pEnd < totalPages - 1) html += `<li class="page-item disabled"><span class="page-link">&hellip;</span></li>`;
            html += `<li class="page-item"><button type="button" class="page-link" data-page="${totalPages}">${totalPages}</button></li>`;
        }

        html += `
            <li class="page-item ${currentPage === totalPages ? 'disabled' : ''}">
                <button type="button" class="page-link" data-page="${currentPage + 1}" aria-label="Next">&raquo;</button>
            </li>`;

        linksEl.innerHTML = html;
        linksEl.querySelectorAll('button.page-link').forEach(btn => {
            btn.addEventListener('click', () => {
                const target = parseInt(btn.getAttribute('data-page'), 10);
                if (!isNaN(target) && target >= 1 && target <= totalPages && target !== currentPage) {
                    onNavigate(target);
                }
            });
        });
    }

    // Reusable Table Pagination across all modules
    window.initTablePagination = function (tableEl, defaultPageSize = 10) {
        if (!tableEl || tableEl.dataset.paginated === '1' || tableEl.dataset.noPagination === 'true') return;
        const tbody = tableEl.querySelector('tbody');
        if (!tbody) return;
        const allRows = Array.from(tbody.querySelectorAll(':scope > tr'));
        if (allRows.length <= 1) return;

        // Ensure every table is mobile-scrollable inside .table-responsive
        let container = tableEl.closest('.table-responsive');
        if (!container) {
            container = document.createElement('div');
            container.className = 'table-responsive';
            tableEl.parentNode.insertBefore(container, tableEl);
            container.appendChild(tableEl);
        }

        tableEl.dataset.paginated = '1';
        let currentPage = 1;
        let pageSize = parseInt(tableEl.dataset.pageSize || defaultPageSize, 10) || 10;

        const wrap = buildPaginationBar('Rows', [5, 10, 25, 50, 100], pageSize);
        container.insertAdjacentElement('afterend', wrap);

        const sizeSel = wrap.querySelector('.sp-page-size');
        const infoEl = wrap.querySelector('.sp-page-info');
        const linksEl = wrap.querySelector('.sp-page-links');

        function renderPage() {
            const activeRows = Array.from(tbody.querySelectorAll(':scope > tr')).filter(tr => !tr.classList.contains('d-none') && tr.dataset.filterHidden !== '1');
            const total = activeRows.length;
            const totalPages = Math.max(1, Math.ceil(total / pageSize));
            if (currentPage > totalPages) currentPage = totalPages;

            const start = (currentPage - 1) * pageSize;
            const end = Math.min(start + pageSize, total);

            activeRows.forEach((tr, idx) => {
                tr.style.display = (idx >= start && idx < end) ? '' : 'none';
            });

            infoEl.textContent = total === 0 ? 'Showing 0 of 0' : `Showing ${start + 1}–${end} of ${total}`;
            renderPagerButtons(linksEl, currentPage, totalPages, target => {
                currentPage = target;
                renderPage();
            });
        }

        sizeSel.addEventListener('change', () => {
            pageSize = parseInt(sizeSel.value, 10) || 10;
            currentPage = 1;
            renderPage();
        });

        tableEl._spPaginateRefresh = (resetToFirst = false) => {
            if (resetToFirst) currentPage = 1;
            renderPage();
        };

        renderPage();
    };

    // Reusable Card-Grid Pagination (KDS, Running KOTs, Live Reviews, etc.)
    window.initGridPagination = function (gridEl, defaultPageSize = 6) {
        if (!gridEl || gridEl.dataset.paginated === '1') return;
        const itemSelector = gridEl.dataset.paginateItem || ':scope > [class*="col-"]';
        const items = Array.from(gridEl.querySelectorAll(itemSelector)).filter(el => el.id !== 'kdsFilterNoMatches' && el.id !== 'kdsEmptyState');
        if (items.length <= 1) return;

        gridEl.dataset.paginated = '1';
        let currentPage = 1;
        let pageSize = parseInt(gridEl.dataset.paginateGrid || defaultPageSize, 10) || 6;

        const wrap = buildPaginationBar('Items', [6, 12, 24, 48], pageSize);
        wrap.classList.add('border', 'rounded-4', 'mt-3', 'shadow-sm');
        wrap.classList.remove('rounded-bottom-4');
        gridEl.insertAdjacentElement('afterend', wrap);

        const sizeSel = wrap.querySelector('.sp-page-size');
        const infoEl = wrap.querySelector('.sp-page-info');
        const linksEl = wrap.querySelector('.sp-page-links');

        function renderPage() {
            const allCards = Array.from(gridEl.querySelectorAll(itemSelector))
                .filter(el => el.id !== 'kdsFilterNoMatches' && el.id !== 'kdsEmptyState');
            const activeCards = allCards.filter(el => el.dataset.filterHidden !== '1');

            const total = activeCards.length;
            const totalPages = Math.max(1, Math.ceil(total / pageSize));
            if (currentPage > totalPages) currentPage = totalPages;

            const start = (currentPage - 1) * pageSize;
            const end = Math.min(start + pageSize, total);

            allCards.forEach(el => {
                if (el.dataset.filterHidden === '1') {
                    el.style.display = 'none';
                }
            });

            activeCards.forEach((el, idx) => {
                el.style.display = (idx >= start && idx < end) ? '' : 'none';
            });

            wrap.classList.toggle('d-none', total === 0);
            infoEl.textContent = total === 0 ? 'Showing 0 of 0' : `Showing ${start + 1}–${end} of ${total}`;
            renderPagerButtons(linksEl, currentPage, totalPages, target => {
                currentPage = target;
                renderPage();
                gridEl.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
            });
        }

        sizeSel.addEventListener('change', () => {
            pageSize = parseInt(sizeSel.value, 10) || 6;
            currentPage = 1;
            renderPage();
        });

        gridEl._spPaginateRefresh = (resetToFirst = false) => {
            if (resetToFirst) currentPage = 1;
            renderPage();
        };

        renderPage();
    };

    document.addEventListener('DOMContentLoaded', () => {
        document.querySelectorAll('table.table').forEach(tbl => {
            if (tbl.id === 'itemsTable' || tbl.closest('.modal') || tbl.classList.contains('table-borderless')) return;
            window.initTablePagination(tbl, 10);
        });

        document.querySelectorAll('[data-paginate-grid]').forEach(grid => {
            const sz = parseInt(grid.getAttribute('data-paginate-grid'), 10) || 6;
            window.initGridPagination(grid, sz);
        });
    });
})();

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

    // Module transition loader disabled for instant, flicker-free navigation
    try {
        sessionStorage.removeItem('spSwitchingModule');
        sessionStorage.removeItem('tbl_status_filter');
        sessionStorage.removeItem('tbl_area_filter');
        sessionStorage.removeItem('kds_filter');
    } catch { }
    window.showModuleLoader = function () { };
    window.hideModuleLoader = function () { };

    // Ensure returning to any module via browser back/forward cache resets filter inputs cleanly
    window.addEventListener('pageshow', function (e) {
        if (!e.persisted) return;
        // If current page had a URL query filter (e.g. ?search=...&status=...), navigate cleanly without query on bfcache return is avoided to prevent flicker;
        // reset in-page search boxes for instant zero-filter view.
        document.querySelectorAll('input[type="search"], input[id$="SearchInput"], input[id$="Search"]').forEach(function (inp) {
            if (inp.closest('.modal, .offcanvas')) return;
            if (inp.value) {
                inp.value = '';
                inp.dispatchEvent(new Event('input', { bubbles: true }));
            }
        });
    });

    // Auto-dismiss any page-level dismissible alerts cleanly after 4 seconds
    document.addEventListener('DOMContentLoaded', function () {
        document.querySelectorAll('.alert.alert-dismissible.show').forEach(function (al) {
            setTimeout(function () {
                if (!al.isConnected) return;
                al.style.transition = 'opacity 0.3s ease';
                al.style.opacity = '0';
                setTimeout(function () { al.remove(); }, 300);
            }, 4000);
        });
    });

    // Global CSRF Anti-Forgery Header Auto-Injector for same-origin AJAX POST/PUT/DELETE
    (function () {
        const origFetch = window.fetch;
        if (!origFetch) return;
        window.fetch = function (input, init) {
            try {
                const method = ((init && init.method) || 'GET').toUpperCase();
                if (method === 'POST' || method === 'PUT' || method === 'DELETE') {
                    const urlStr = typeof input === 'string' ? input : (input && input.url) || '';
                    const isSameOrigin = !urlStr || urlStr.startsWith('/') || urlStr.startsWith(window.location.origin);
                    if (isSameOrigin) {
                        const tokenEl = document.querySelector('input[name="__RequestVerificationToken"]');
                        if (tokenEl && tokenEl.value) {
                            init = Object.assign({}, init);
                            const headers = new Headers(init.headers || {});
                            if (!headers.has('RequestVerificationToken')) {
                                headers.set('RequestVerificationToken', tokenEl.value);
                            }
                            init.headers = headers;
                        }
                    }
                }
            } catch { }
            return origFetch.call(this, input, init);
        };
    })();
})();
