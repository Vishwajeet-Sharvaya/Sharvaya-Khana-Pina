window.exportTableToCsv = function (tableSelector, filePrefix) {
    const table = typeof tableSelector === 'string' ? document.querySelector(tableSelector) : tableSelector;
    if (!table) return;
    const rows = Array.from(table.querySelectorAll('tr')).filter(r => !r.classList.contains('d-none') && r.dataset.filterHidden !== '1');
    const lastHeader = (table.querySelector('thead tr th:last-child')?.textContent || '').trim();
    const skipLast = /^(actions?|slip)$/i.test(lastHeader);
    const csv = rows.map(row => {
        const cols = Array.from(row.querySelectorAll('th, td'));
        const limit = (cols.length > 1 && skipLast) ? cols.length - 1 : cols.length;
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

// ================= UNIVERSAL EXPORT TO EXCEL (.xls) ACROSS ALL MODULES =================
window.exportTableToExcel = function (tableSelectorOrEl, filePrefix) {
    const table = typeof tableSelectorOrEl === 'string'
        ? document.querySelector(tableSelectorOrEl)
        : tableSelectorOrEl;
    if (!table) return;

    const cleanName = (filePrefix
        || document.querySelector('.topbar-title')?.textContent
        || document.title.split('-')[0]
        || 'Export')
        .trim()
        .replace(/[^A-Za-z0-9]+/g, '_')
        .replace(/^_+|_+$/g, '') || 'Export';

    const esc = s => String(s ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');

    const lastHeader = (table.querySelector('thead tr th:last-child')?.textContent || '').trim();
    const skipLast = /^(actions?|slip)$/i.test(lastHeader);

    const headRows = Array.from(table.querySelectorAll('thead tr'));
    const bodyRows = Array.from(table.querySelectorAll('tbody tr'))
        .filter(r => !r.classList.contains('d-none') && r.dataset.filterHidden !== '1');

    if (bodyRows.length === 0) {
        if (typeof window.showPosToast === 'function') {
            window.showPosToast('No rows available to export.', 'warning', null, 'Nothing to Export');
        }
        return;
    }

    const renderRow = (row, isHeader) => {
        const cols = Array.from(row.querySelectorAll('th, td'));
        const limit = (cols.length > 1 && skipLast) ? cols.length - 1 : cols.length;
        const tag = isHeader ? 'th' : 'td';
        const style = isHeader
            ? 'background:#0369A1;color:#FFFFFF;font-weight:bold;border:1px solid #CBD5E1;padding:6px 10px;text-align:left;'
            : 'border:1px solid #E2E8F0;padding:5px 10px;vertical-align:middle;';
        const cells = cols.slice(0, limit).map(c => {
            const text = (c.innerText || c.textContent || '').replace(/\s+/g, ' ').trim();
            return `<${tag} style="${style}">${esc(text)}</${tag}>`;
        }).join('');
        return `<tr>${cells}</tr>`;
    };

    const today = new Date().toISOString().slice(0, 10);
    const sheetTitle = esc(cleanName.replace(/_/g, ' '));
    const excelHtml =
        `<html xmlns:o="urn:schemas-microsoft-com:office:office" xmlns:x="urn:schemas-microsoft-com:office:excel" xmlns="http://www.w3.org/TR/REC-html40">` +
        `<head><meta charset="utf-8" /><!--[if gte mso 9]><xml><x:ExcelWorkbook><x:ExcelWorksheets><x:ExcelWorksheet>` +
        `<x:Name>${sheetTitle.slice(0, 31)}</x:Name><x:WorksheetOptions><x:DisplayGridlines/></x:WorksheetOptions>` +
        `</x:ExcelWorksheet></x:ExcelWorksheets></x:ExcelWorkbook></xml><![endif]--></head>` +
        `<body style="font-family:Segoe UI,Arial,sans-serif;font-size:11pt;">` +
        `<table cellspacing="0" cellpadding="0" style="border-collapse:collapse;">` +
        `<thead>${headRows.map(r => renderRow(r, true)).join('')}</thead>` +
        `<tbody>${bodyRows.map(r => renderRow(r, false)).join('')}</tbody>` +
        `</table></body></html>`;

    const blob = new Blob(['\uFEFF' + excelHtml], { type: 'application/vnd.ms-excel;charset=utf-8;' });
    const url = URL.createObjectURL(blob);
    const a = document.createElement('a');
    a.href = url;
    a.download = `${cleanName}_${today}.xls`;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);

    if (typeof window.showPosToast === 'function') {
        window.showPosToast(`Exported ${bodyRows.length} row(s) to ${cleanName}_${today}.xls`, 'success', null, 'Excel Exported');
    }
};

window.initUniversalExcelExport = function (root) {
    const scope = root || document.querySelector('.page-content') || document;
    scope.querySelectorAll('table.table').forEach((tbl, idx) => {
        if (tbl.dataset.excelBound === '1' || tbl.dataset.noExport === 'true') return;
        if (tbl.id === 'itemsTable' || tbl.closest('.modal') || tbl.classList.contains('table-borderless')) return;
        const tbody = tbl.querySelector('tbody');
        if (!tbody || tbody.querySelectorAll(':scope > tr').length === 0) return;

        tbl.dataset.excelBound = '1';
        const container = tbl.closest('.table-responsive') || tbl;
        const nextEl = container.nextElementSibling;

        const btn = document.createElement('button');
        btn.type = 'button';
        btn.className = 'btn btn-outline-success btn-sm rounded-pill px-3 fw-semibold d-inline-flex align-items-center gap-1 sp-excel-export-btn';
        btn.title = 'Export all filtered rows to Microsoft Excel (.xls)';
        btn.innerHTML = '<i class="bi bi-file-earmark-excel-fill"></i><span>Export Excel</span>';
        btn.addEventListener('click', () => {
            const prefix = tbl.getAttribute('data-export-name')
                || (document.querySelector('.topbar-title')?.textContent || 'Report') + (idx > 0 ? '_' + (idx + 1) : '');
            window.exportTableToExcel(tbl, prefix);
        });

        if (nextEl && nextEl.classList.contains('sp-pagination-bar')) {
            const controls = nextEl.querySelector('.sp-page-controls');
            if (controls) controls.appendChild(btn);
            else nextEl.appendChild(btn);
        } else {
            const bar = document.createElement('div');
            bar.className = 'sp-excel-bar d-flex align-items-center justify-content-end px-3 py-2 border-top bg-body-tertiary rounded-bottom-4';
            bar.appendChild(btn);
            container.insertAdjacentElement('afterend', bar);
        }
    });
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

        window.initUniversalExcelExport && window.initUniversalExcelExport(document);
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
            if (typeof window.spSubmitPjaxForm === 'function') {
                window.spSubmitPjaxForm(form);
            } else {
                form.submit();
            }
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

    // ================= SHELL-PRESERVING INSTANT NAVIGATION (ZERO FLICKER PJAX) =================
    (function () {
        let trackDepth = 0;
        let pjaxSwapping = false;
        let pjaxDomReadyQueue = [];
        const pageIntervals = new Set();
        const pageTimeouts = new Set();
        const pageListeners = [];
        const loadedExternalScripts = new Set();
        let activeAbortController = null;

        // Track already-loaded external scripts
        document.querySelectorAll('script[src]').forEach(s => {
            try { loadedExternalScripts.add(new URL(s.src, window.location.origin).pathname); } catch { }
        });

        const origSetInterval = window.setInterval.bind(window);
        const origClearInterval = window.clearInterval.bind(window);
        const origSetTimeout = window.setTimeout.bind(window);
        const origClearTimeout = window.clearTimeout.bind(window);
        const origDocAdd = Document.prototype.addEventListener;
        const origWinAdd = Window.prototype.addEventListener;

        window.setInterval = function () {
            const id = origSetInterval.apply(window, arguments);
            if (trackDepth > 0) pageIntervals.add(id);
            return id;
        };

        window.clearInterval = function (id) {
            pageIntervals.delete(id);
            return origClearInterval(id);
        };

        window.setTimeout = function (fn, delay) {
            const id = origSetTimeout.apply(window, arguments);
            if (trackDepth > 0 && (delay || 0) >= 2000) pageTimeouts.add(id);
            return id;
        };

        window.clearTimeout = function (id) {
            pageTimeouts.delete(id);
            return origClearTimeout(id);
        };

        Document.prototype.addEventListener = function (type, listener, options) {
            if (type === 'DOMContentLoaded' && typeof listener === 'function') {
                if (pjaxSwapping) {
                    pjaxDomReadyQueue.push(listener);
                    return;
                }
                if (trackDepth > 0) {
                    const wrapped = function (ev) {
                        trackDepth++;
                        try { return listener.call(this, ev); } finally { trackDepth--; }
                    };
                    return origDocAdd.call(this, type, wrapped, options);
                }
            }
            if (trackDepth > 0 && typeof listener === 'function') {
                pageListeners.push({ target: this, type, listener, options });
            }
            return origDocAdd.call(this, type, listener, options);
        };

        Window.prototype.addEventListener = function (type, listener, options) {
            if (trackDepth > 0 && typeof listener === 'function') {
                pageListeners.push({ target: this, type, listener, options });
            }
            return origWinAdd.call(this, type, listener, options);
        };

        window.__spStartPageTrack = function () { trackDepth++; };
        window.__spStopPageTrack = function () { if (trackDepth > 0) trackDepth--; };

        function cleanupPreviousPage() {
            pageIntervals.forEach(id => origClearInterval(id));
            pageIntervals.clear();
            pageTimeouts.forEach(id => origClearTimeout(id));
            pageTimeouts.clear();

            while (pageListeners.length > 0) {
                const item = pageListeners.pop();
                try { item.target.removeEventListener(item.type, item.listener, item.options); } catch { }
            }

            // Close open Bootstrap modals, offcanvases, dropdowns & lingering backdrops
            if (typeof bootstrap !== 'undefined') {
                document.querySelectorAll('.modal.show').forEach(m => {
                    try { bootstrap.Modal.getInstance(m)?.hide(); } catch { }
                });
                document.querySelectorAll('.offcanvas.show').forEach(o => {
                    try { bootstrap.Offcanvas.getInstance(o)?.hide(); } catch { }
                });
                document.querySelectorAll('[data-bs-toggle="dropdown"].show').forEach(d => {
                    try { bootstrap.Dropdown.getInstance(d)?.hide(); } catch { }
                });
            }
            document.querySelectorAll('.modal-backdrop, .offcanvas-backdrop').forEach(b => b.remove());
            document.body.classList.remove('modal-open');
            document.body.style.removeProperty('overflow');
            document.body.style.removeProperty('padding-right');

            const flyout = document.getElementById('sidebarFlyout');
            if (flyout) {
                flyout.classList.remove('show');
                flyout.setAttribute('aria-hidden', 'true');
            }

            if (window.innerWidth < 992) {
                document.getElementById('sidebar')?.classList.remove('show');
            }
        }

        function syncNavigationState(newDoc) {
            // Sync topbar quick-nav active pill
            const curPills = document.querySelectorAll('.topbar-quick-nav .topbar-nav-pill');
            const newPills = newDoc.querySelectorAll('.topbar-quick-nav .topbar-nav-pill');
            if (curPills.length === newPills.length) {
                curPills.forEach((el, i) => {
                    el.classList.toggle('active', newPills[i].classList.contains('active'));
                });
            }

            // Sync sidebar rail icons active state
            const curRail = document.querySelectorAll('#sidebarRailGroups .rail-group-btn');
            const newRail = newDoc.querySelectorAll('#sidebarRailGroups .rail-group-btn');
            if (curRail.length === newRail.length) {
                curRail.forEach((el, i) => {
                    el.classList.toggle('active', newRail[i].classList.contains('active'));
                });
            }

            // Sync sidebar nav links active state
            const curLinks = document.querySelectorAll('#sidebar .nav-link');
            const newLinks = newDoc.querySelectorAll('#sidebar .nav-link');
            if (curLinks.length === newLinks.length) {
                curLinks.forEach((el, i) => {
                    el.classList.toggle('active', newLinks[i].classList.contains('active'));
                });
            }

            // Sync sidebar accordion groups
            const curGroups = document.querySelectorAll('#sidebar .sidebar-group-collapse');
            const newGroups = newDoc.querySelectorAll('#sidebar .sidebar-group-collapse');
            if (curGroups.length === newGroups.length) {
                curGroups.forEach((el, i) => {
                    const shouldShow = newGroups[i].classList.contains('show');
                    el.classList.toggle('show', shouldShow);
                    const toggleBtn = document.querySelector(`#sidebar [data-bs-target="#${el.id}"]`);
                    if (toggleBtn) {
                        toggleBtn.classList.toggle('collapsed', !shouldShow);
                        toggleBtn.setAttribute('aria-expanded', shouldShow ? 'true' : 'false');
                    }
                });
            }
        }

        function swapHeadStyles(newDoc) {
            const marker = document.head.querySelector('meta[name="sp-layout-head-end"]');
            const newMarker = newDoc.head.querySelector('meta[name="sp-layout-head-end"]');
            if (!marker || !newMarker) return;

            while (marker.nextSibling) {
                marker.nextSibling.remove();
            }
            let node = newMarker.nextSibling;
            while (node) {
                const next = node.nextSibling;
                if (node.nodeType === 1 && (node.tagName === 'STYLE' || node.tagName === 'LINK')) {
                    document.head.appendChild(document.importNode(node, true));
                }
                node = next;
            }
        }

        function loadExternalScript(src) {
            return new Promise((resolve, reject) => {
                let pathKey = src;
                try { pathKey = new URL(src, window.location.origin).pathname; } catch { }
                if (loadedExternalScripts.has(pathKey)) {
                    resolve();
                    return;
                }
                const s = document.createElement('script');
                s.src = src;
                s.onload = () => { loadedExternalScripts.add(pathKey); resolve(); };
                s.onerror = () => reject(new Error('Failed to load script: ' + src));
                document.head.appendChild(s);
            });
        }

        function extractTopLevelFunctionNames(code) {
            // Find function / async function declarations so inline onclick="..." handlers stay bound on window
            const names = new Set();
            const re = /(?:^|[;\r\n{]\s*)(?:async\s+)?function\s+([A-Za-z_$][\w$]*)\s*\(/g;
            let m;
            while ((m = re.exec(code)) !== null) {
                names.add(m[1]);
            }
            return Array.from(names);
        }

        async function executePageScripts(scriptNodes) {
            const externalSrcs = [];
            const inlineChunks = [];

            scriptNodes.forEach(s => {
                const t = (s.getAttribute('type') || '').trim().toLowerCase();
                if (t && t !== 'text/javascript' && t !== 'application/javascript') return;
                const src = s.getAttribute('src');
                if (src) {
                    externalSrcs.push(src);
                } else if (s.textContent && s.textContent.trim()) {
                    inlineChunks.push(s.textContent);
                }
            });

            for (const src of externalSrcs) {
                await loadExternalScript(src);
            }

            if (inlineChunks.length === 0) return;

            const combined = inlineChunks.join('\n;\n');
            const fnNames = extractTopLevelFunctionNames(combined);
            const exportsCode = fnNames.map(n => `try { if (typeof ${n} === 'function') window.${n} = ${n}; } catch {}`).join('\n');
            const wrapped = `(function(){\n${combined}\n;\n${exportsCode}\n})();`;

            pjaxDomReadyQueue = [];
            pjaxSwapping = true;
            trackDepth++;
            try {
                (0, eval)(wrapped);
                while (pjaxDomReadyQueue.length > 0) {
                    const cb = pjaxDomReadyQueue.shift();
                    try { cb.call(document, new Event('DOMContentLoaded')); } catch (err) { console.error('[PJAX DOMReady]', err); }
                }
            } finally {
                trackDepth--;
                pjaxSwapping = false;
                pjaxDomReadyQueue = [];
            }
        }

        function reinitUniversalWidgets(container) {
            if (!container) return;
            container.querySelectorAll('table.table').forEach(tbl => {
                if (tbl.id === 'itemsTable' || tbl.closest('.modal') || tbl.classList.contains('table-borderless')) return;
                window.initTablePagination && window.initTablePagination(tbl, 10);
            });
            container.querySelectorAll('[data-paginate-grid]').forEach(grid => {
                const sz = parseInt(grid.getAttribute('data-paginate-grid'), 10) || 6;
                window.initGridPagination && window.initGridPagination(grid, sz);
            });
            window.initUniversalExcelExport && window.initUniversalExcelExport(container);
            container.querySelectorAll('.alert.alert-dismissible.show').forEach(al => {
                setTimeout(() => {
                    if (!al.isConnected) return;
                    al.style.transition = 'opacity 0.3s ease';
                    al.style.opacity = '0';
                    setTimeout(() => al.remove(), 300);
                }, 4000);
            });
        }

        function shouldInterceptLink(a) {
            if (!a || !a.href) return false;
            if (a.target && a.target !== '_self') return false;
            if (a.hasAttribute('download') || a.hasAttribute('data-no-pjax')) return false;
            const rawHref = a.getAttribute('href') || '';
            if (!rawHref || rawHref.startsWith('#') || rawHref.startsWith('javascript:') || rawHref.startsWith('mailto:') || rawHref.startsWith('tel:')) return false;

            let url;
            try { url = new URL(a.href, window.location.origin); } catch { return false; }
            if (url.origin !== window.location.origin) return false;

            const pathLower = url.pathname.toLowerCase();
            if (pathLower.startsWith('/account/') || pathLower.startsWith('/qrorder/') || pathLower.includes('export') || pathLower.includes('print')) {
                return false;
            }
            return true;
        }

        async function applyFetchedHtml(resp, fallbackUrl, pushHistory, preserveScroll) {
            const pageContent = document.querySelector('.page-content');
            if (!pageContent) {
                window.location.href = fallbackUrl;
                return;
            }

            const contentType = (resp.headers.get('content-type') || '').toLowerCase();
            if (!resp.ok || !contentType.includes('text/html')) {
                window.location.href = fallbackUrl;
                return;
            }

            const finalUrl = resp.url || fallbackUrl;
            const finalPath = new URL(finalUrl, window.location.origin).pathname.toLowerCase();
            if (finalPath.startsWith('/account/')) {
                window.location.href = finalUrl;
                return;
            }

            const html = await resp.text();
            const doc = new DOMParser().parseFromString(html, 'text/html');
            const newContent = doc.querySelector('.page-content');
            if (!newContent) {
                window.location.href = finalUrl;
                return;
            }

            const savedScrollY = preserveScroll ? window.scrollY : 0;

            // Collect scripts from inside new .page-content and #pjaxPageScripts
            const pageScripts = [
                ...Array.from(newContent.querySelectorAll('script')),
                ...Array.from(doc.querySelectorAll('#pjaxPageScripts script'))
            ];
            newContent.querySelectorAll('script').forEach(s => s.remove());

            cleanupPreviousPage();

            // Atomic DOM swap (sidebar & topbar remain 100% untouched!)
            document.title = doc.title || document.title;
            const newTitle = doc.querySelector('.topbar-title');
            const curTitle = document.querySelector('.topbar-title');
            if (newTitle && curTitle) curTitle.textContent = newTitle.textContent;

            syncNavigationState(doc);
            swapHeadStyles(doc);

            const newCsrf = doc.getElementById('globalCsrfForm');
            const curCsrf = document.getElementById('globalCsrfForm');
            if (newCsrf && curCsrf) curCsrf.innerHTML = newCsrf.innerHTML;

            pageContent.innerHTML = newContent.innerHTML;

            if (pushHistory) {
                history.pushState({ spPjax: true, url: finalUrl }, '', finalUrl);
            }

            window.scrollTo(0, savedScrollY);

            await executePageScripts(pageScripts);
            reinitUniversalWidgets(pageContent);
        }

        async function navigatePjax(urlStr, pushHistory, preserveScroll) {
            const pageContent = document.querySelector('.page-content');
            if (!pageContent) {
                window.location.href = urlStr;
                return;
            }

            if (activeAbortController) {
                try { activeAbortController.abort(); } catch { }
            }
            const controller = new AbortController();
            activeAbortController = controller;

            try {
                const resp = await window.fetch(urlStr, {
                    method: 'GET',
                    credentials: 'same-origin',
                    headers: { 'X-Requested-With': 'SP-PJAX' },
                    signal: controller.signal
                });

                if (activeAbortController !== controller) return;
                await applyFetchedHtml(resp, urlStr, pushHistory, !!preserveScroll);
            } catch (err) {
                if (err && err.name === 'AbortError') return;
                console.error('[PJAX fallback]', err);
                window.location.href = urlStr;
            }
        }

        function shouldInterceptForm(form) {
            if (!form || form.tagName !== 'FORM') return false;
            if (form.id === 'globalCsrfForm') return false;
            if (form.hasAttribute('data-no-pjax')) return false;
            if (form.target && form.target !== '_self') return false;

            const actionAttr = form.getAttribute('action') || window.location.href;
            let url;
            try { url = new URL(actionAttr, window.location.origin); } catch { return false; }
            if (url.origin !== window.location.origin) return false;

            const pathLower = url.pathname.toLowerCase();
            if (pathLower.startsWith('/account/') || pathLower.startsWith('/admin/switchoutlet') || pathLower.startsWith('/qrorder/') || pathLower.includes('export') || pathLower.includes('print')) {
                return false;
            }
            return true;
        }

        async function submitPjaxForm(form, submitter) {
            if (!shouldInterceptForm(form)) {
                form.submit();
                return;
            }

            const method = (form.getAttribute('method') || 'GET').toUpperCase();
            const actionUrl = new URL(form.getAttribute('action') || window.location.href, window.location.origin);
            const fd = new FormData(form);
            if (submitter && submitter.name) {
                fd.append(submitter.name, submitter.value || '');
            }

            if (method === 'GET') {
                const params = new URLSearchParams();
                for (const [k, v] of fd.entries()) {
                    if (typeof v === 'string') params.append(k, v);
                }
                actionUrl.search = params.toString();
                await navigatePjax(actionUrl.toString(), true, false);
                return;
            }

            if (activeAbortController) {
                try { activeAbortController.abort(); } catch { }
            }
            const controller = new AbortController();
            activeAbortController = controller;

            const btn = submitter || form.querySelector('button[type="submit"], input[type="submit"]');
            if (btn) btn.disabled = true;

            try {
                const resp = await window.fetch(actionUrl.toString(), {
                    method: 'POST',
                    body: fd,
                    credentials: 'same-origin',
                    headers: { 'X-Requested-With': 'SP-PJAX' },
                    signal: controller.signal
                });

                if (activeAbortController !== controller) return;
                await applyFetchedHtml(resp, resp.url || window.location.href, resp.url && resp.url !== window.location.href, true);
            } catch (err) {
                if (err && err.name === 'AbortError') return;
                console.error('[PJAX form fallback]', err);
                form.submit();
            } finally {
                if (btn && btn.isConnected) btn.disabled = false;
            }
        }

        window.spSoftReload = function () {
            if (document.getElementById('sidebar') && document.querySelector('.page-content')) {
                return navigatePjax(window.location.href, false, true);
            }
            window.location.reload();
        };

        window.spNavigate = function (urlStr, pushHistory) {
            if (!urlStr) return;
            if (document.getElementById('sidebar') && document.querySelector('.page-content')) {
                return navigatePjax(urlStr, pushHistory !== false, false);
            }
            window.location.href = urlStr;
        };

        window.spSubmitPjaxForm = function (form, submitter) {
            if (document.getElementById('sidebar') && document.querySelector('.page-content')) {
                return submitPjaxForm(form, submitter);
            }
            form.submit();
        };

        // Only enable PJAX inside the authenticated app shell
        if (document.getElementById('sidebar') && document.querySelector('.page-content')) {
            history.replaceState({ spPjax: true, url: window.location.href }, '', window.location.href);

            document.addEventListener('click', function (e) {
                if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
                const a = e.target.closest('a[href]');
                if (!shouldInterceptLink(a)) return;
                e.preventDefault();
                navigatePjax(a.href, true, false);
            });

            document.addEventListener('submit', function (e) {
                if (e.defaultPrevented) return;
                const form = e.target;
                if (!shouldInterceptForm(form)) return;
                e.preventDefault();
                submitPjaxForm(form, e.submitter || null);
            });

            window.addEventListener('popstate', function () {
                navigatePjax(window.location.href, false, false);
            });
        }
    })();
})();
