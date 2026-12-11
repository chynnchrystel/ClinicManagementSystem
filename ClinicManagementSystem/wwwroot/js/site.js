/* ==========================================================================
   Paayo Clinic – shared client-side behaviour
   - App.toast / App.post / App.loading helpers used by page scripts
   - Responsive sidebar
   - Confirmation dialogs for any <form data-confirm="...">
   - AJAX pagination for containers that opt in
   ========================================================================== */
window.App = (function () {
    'use strict';

    /** Anti-forgery token rendered once in _Layout; sent with every AJAX POST. */
    function token() {
        const input = document.querySelector('#__ajaxAntiForgery input[name="__RequestVerificationToken"]');
        return input ? input.value : '';
    }

    function escapeHtml(text) {
        const div = document.createElement('div');
        div.textContent = text == null ? '' : String(text);
        return div.innerHTML;
    }

    /** Show a Bootstrap toast. type: success | danger | warning | info */
    function toast(message, type) {
        type = type || 'success';
        const icons = { success: 'bi-check-circle-fill', danger: 'bi-x-circle-fill', warning: 'bi-exclamation-triangle-fill', info: 'bi-info-circle-fill' };
        const el = document.createElement('div');
        el.className = 'toast app-toast toast-' + type;
        el.setAttribute('role', 'alert');
        el.innerHTML = '<div class="d-flex align-items-start p-3 gap-2"><i class="bi ' + (icons[type] || icons.info) +
            ' toast-icon"></i><div class="toast-body p-0 flex-grow-1">' + escapeHtml(message) +
            '</div><button type="button" class="btn-close btn-close-sm" data-bs-dismiss="toast" aria-label="Close"></button></div>';
        document.getElementById('toastContainer').appendChild(el);
        const t = new bootstrap.Toast(el, { delay: 5000 });
        el.addEventListener('hidden.bs.toast', () => el.remove());
        t.show();
    }

    function loading(show) {
        const o = document.getElementById('loadingOverlay');
        if (o) o.classList.toggle('show', !!show);
    }

    /** POST JSON with the anti-forgery header. Resolves with parsed JSON; rejects with {message}. */
    async function post(url, data) {
        const res = await fetch(url, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token(), 'X-Requested-With': 'XMLHttpRequest' },
            body: JSON.stringify(data || {})
        });
        let body = {};
        try { body = await res.json(); } catch { /* non-JSON error page */ }
        if (!res.ok) throw { status: res.status, message: body.message ||'The request could not be completed (' + res.status + ').' };
        return body;
    }

    /** GET returning HTML (partial views) or JSON. */
    async function get(url, asJson) {
        const res = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' } });
        if (res.status === 401 || res.redirected && res.url.includes('/Account/Login')) { window.location.reload(); return; }
        if (!res.ok) throw { status: res.status, message: 'Could not load data (' + res.status + ').' };
        return asJson ? res.json() : res.text();
    }

    function debounce(fn, ms) {
        let t;
        return function () { const args = arguments, ctx = this; clearTimeout(t); t = setTimeout(() => fn.apply(ctx, args), ms); };
    }

    /** Opens the shared confirmation modal; resolves {ok, remarks}. */
    function confirmDialog(opts) {
        return new Promise(resolve => {
            const modalEl = document.getElementById('confirmModal');
            if (!modalEl) { resolve({ ok: window.confirm(opts.message), remarks: '' }); return; }
            const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
            const okBtn = document.getElementById('confirmModalOk');
            const remarksWrap = document.getElementById('confirmRemarksWrap');
            const remarks = document.getElementById('confirmRemarks');
            const icon = document.getElementById('confirmIcon');
            document.getElementById('confirmModalTitle').textContent = opts.title || 'Are you sure?';
            document.getElementById('confirmModalMessage').textContent = opts.message || '';
            okBtn.textContent = opts.okText || 'Confirm';
            okBtn.className = 'btn btn-' + (opts.variant || 'primary');
            icon.className = 'confirm-icon ' + (opts.variant === 'danger' ? 'danger' : opts.variant === 'success' ? 'success' : '');
            remarksWrap.classList.toggle('d-none', !opts.remarks);
            remarks.value = '';
            remarks.classList.remove('is-invalid');
            // remarks: 'required' makes the reason mandatory (OK stays disabled-in-effect until filled in).
            const required = opts.remarks === 'required';
            const label = document.getElementById('confirmRemarksLabel');
            if (label) label.textContent = required ? 'Reason (required)' : 'Remarks (optional)';
            let ok = false;
            const onOk = () => {
                if (required && !remarks.value.trim()) {
                    remarks.classList.add('is-invalid');
                    remarks.focus();
                    return;
                }
                ok = true; modal.hide();
            };
            okBtn.addEventListener('click', onOk);
            modalEl.addEventListener('hidden.bs.modal', () => {
                okBtn.removeEventListener('click', onOk);
                resolve({ ok, remarks: remarks.value.trim() });
            }, { once: true });
            modal.show();
        });
    }

    return { token, toast, post, get, loading, debounce, confirm: confirmDialog, escapeHtml };
})();

document.addEventListener('DOMContentLoaded', function () {
    'use strict';

    // Server-side toasts (TempData) rendered by _Toasts
    document.querySelectorAll('.toast[data-autoshow]').forEach(el => new bootstrap.Toast(el).show());

    // Responsive sidebar
    const sidebar = document.getElementById('sidebar');
    const backdrop = document.getElementById('sidebarBackdrop');
    const toggle = document.getElementById('sidebarToggle');
    const closeSidebar = () => { sidebar?.classList.remove('show'); backdrop?.classList.remove('show'); };
    toggle?.addEventListener('click', () => { sidebar.classList.toggle('show'); backdrop.classList.toggle('show'); });
    backdrop?.addEventListener('click', closeSidebar);

    const root = document.documentElement;
    const collapseBtn = document.getElementById('sidebarCollapse');
    const syncRail = () => {
        const collapsed = root.classList.contains('sidebar-collapsed');
        // Collapsed links show only icons, so give them a tooltip with the label.
        document.querySelectorAll('.sidebar .nav-link').forEach(a => {
            const label = a.querySelector('.nav-label')?.textContent.trim();
            if (!label) return;
            if (collapsed) a.title = label; else a.removeAttribute('title');
        });
        collapseBtn?.setAttribute('aria-expanded', String(!collapsed));
        collapseBtn?.setAttribute('aria-label', collapsed ? 'Expand menu' : 'Collapse menu');
    };
    collapseBtn?.addEventListener('click', () => {
        const collapsed = root.classList.toggle('sidebar-collapsed');
        try { localStorage.setItem('paayo.sidebar', collapsed ? 'collapsed' : 'expanded'); } catch { /* storage blocked */ }
        syncRail();
    });
    syncRail();

    // Menu groups (Front desk, Clinic, Help): open the one that holds the current page, toggle on click.
    document.querySelectorAll('.sidebar .nav-group').forEach(group => {
        const toggleBtn = group.querySelector('.nav-group-toggle');
        if (group.querySelector('.nav-sub .active')) group.classList.add('open', 'has-active');
        toggleBtn?.setAttribute('aria-expanded', String(group.classList.contains('open')));
        toggleBtn?.addEventListener('click', () => {
            const open = group.classList.toggle('open');
            toggleBtn.setAttribute('aria-expanded', String(open));
        });
    });

    //end new update

    // Confirmation dialogs: <form data-confirm="Message" data-confirm-title data-confirm-variant data-confirm-ok data-confirm-remarks>
    document.addEventListener('submit', async function (e) {
        const form = e.target;
        if (!(form instanceof HTMLFormElement) || !form.dataset.confirm || form.dataset.confirmed === 'true') return;
        e.preventDefault();
        const result = await App.confirm({
            title: form.dataset.confirmTitle,
            message: form.dataset.confirm,
            variant: form.dataset.confirmVariant,
            okText: form.dataset.confirmOk,
            remarks: form.dataset.confirmRemarks === 'required' ? 'required' : form.dataset.confirmRemarks === 'true'
        });
        if (!result.ok) return;
        if (form.dataset.confirmRemarks === 'true' || form.dataset.confirmRemarks === 'required') {
            let field = form.querySelector('[name="remarks"]');
            if (!field) { field = document.createElement('input'); field.type = 'hidden'; field.name = 'remarks'; form.appendChild(field); }
            field.value = result.remarks;
        }
        form.dataset.confirmed = 'true';
        App.loading(true);
        form.submit();
    });

    // Show loading indicator on normal form submits (after client validation passes)
    document.querySelectorAll('form[data-loading]').forEach(form => {
        form.addEventListener('submit', () => {
            if (window.jQuery && jQuery(form).valid && !jQuery(form).valid()) return;
            const btn = form.querySelector('[type="submit"]');
            if (btn) { btn.disabled = true; btn.insertAdjacentHTML('afterbegin', '<span class="spinner-border spinner-border-sm me-2"></span>'); }
        });
    });

    // AJAX pagination: pagers inside containers with data-ajax-target load into that container.
    document.addEventListener('click', async function (e) {
        const link = e.target.closest('.pagination[data-ajax-target] a.page-link');
        if (!link) return;
        e.preventDefault();
        const target = document.querySelector(link.closest('.pagination').dataset.ajaxTarget);
        if (!target || link.closest('.page-item').classList.contains('disabled')) return;
        target.classList.add('results-loading');
        try {
            target.innerHTML = await App.get(link.href);
            history.replaceState(null, '', link.href);
        } catch (err) { App.toast(err.message, 'danger'); }
        finally { target.classList.remove('results-loading'); }
    });

    // Generic AJAX filter forms: <form data-ajax-filter="#resultsContainer"> reloads only the results
    // partial whenever a field changes (text inputs are debounced).
    document.querySelectorAll('form[data-ajax-filter]').forEach(form => {
        const target = document.querySelector(form.dataset.ajaxFilter);
        if (!target) return;
        let controller = null;
        const load = async () => {
            const params = new URLSearchParams(new FormData(form));
            [...params.keys()].forEach(k => { if (!params.get(k)) params.delete(k); });
            const url = form.action + (params.toString() ? '?' + params : '');
            if (controller) controller.abort();
            controller = new AbortController();
            target.classList.add('results-loading');
            try {
                const res = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, signal: controller.signal });
                if (!res.ok) throw new Error('Could not load results (' + res.status + ')');
                target.innerHTML = await res.text();
                history.replaceState(null, '', url);
                form.dispatchEvent(new CustomEvent('ajax-filter:loaded'));
            } catch (err) {
                if (err.name !== 'AbortError') App.toast(err.message, 'danger');
            } finally { target.classList.remove('results-loading'); }
        };
        form.addEventListener('submit', e => { e.preventDefault(); load(); });
        form.querySelectorAll('input[type="search"], input[type="text"]').forEach(i => i.addEventListener('input', App.debounce(load, 300)));
        form.querySelectorAll('select, input[type="date"], input[type="hidden"]').forEach(i => i.addEventListener('change', load));
        form.ajaxReload = load;
    });

    // Password show/hide toggles
    document.querySelectorAll('[data-toggle-password]').forEach(btn => {
        btn.addEventListener('click', () => {
            const input = document.querySelector(btn.dataset.togglePassword);
            if (!input) return;
            input.type = input.type === 'password' ? 'text' : 'password';
            btn.querySelector('i')?.classList.toggle('bi-eye');
            btn.querySelector('i')?.classList.toggle('bi-eye-slash');
        });
    });
});
