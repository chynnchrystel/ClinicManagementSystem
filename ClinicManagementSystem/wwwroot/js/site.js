/* ==========================================================================
   CareWell – shared client-side behaviour
   - App.toast / App.post / App.loading helpers used by page scripts
   - Responsive sidebar
   - Confirmation dialogs for any <form data-confirm="...">
   - AJAX pagination for containers that opt in
   - AI Appointment Assistant chat widget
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
        if (!res.ok) throw { status: res.status, message: body.message || body.answer || 'The request could not be completed (' + res.status + ').' };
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
            let ok = false;
            const onOk = () => { ok = true; modal.hide(); };
            okBtn.addEventListener('click', onOk, { once: true });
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
            remarks: form.dataset.confirmRemarks === 'true'
        });
        if (!result.ok) return;
        if (form.dataset.confirmRemarks === 'true') {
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

    // ---------------- AI Appointment Assistant ----------------
    const fab = document.getElementById('assistantFab');
    const panel = document.getElementById('assistantPanel');
    if (fab && panel) {
        const messages = document.getElementById('assistantMessages');
        const form = document.getElementById('assistantForm');
        const input = document.getElementById('assistantText');

        const addMessage = (text, who, source) => {
            const div = document.createElement('div');
            div.className = 'msg ' + who;
            div.textContent = text;
            if (source) {
                const s = document.createElement('span');
                s.className = 'src';
                s.textContent = source === 'AI' ? 'AI assistant' : 'Clinic FAQ';
                div.appendChild(s);
            }
            messages.appendChild(div);
            messages.scrollTop = messages.scrollHeight;
            return div;
        };

        const ask = async (question) => {
            if (!question) return;
            addMessage(question, 'user');
            const typing = addMessage('Typing…', 'bot typing');
            input.disabled = true;
            try {
                const res = await App.post('/Assistant/Ask', { message: question });
                typing.remove();
                addMessage(res.answer, 'bot', res.source);
            } catch (err) {
                typing.remove();
                addMessage(err.message || 'Sorry, something went wrong. Please try again.', 'bot');
            } finally {
                input.disabled = false;
                input.focus();
            }
        };

        fab.addEventListener('click', () => { panel.classList.toggle('open'); if (panel.classList.contains('open')) input.focus(); });
        document.getElementById('assistantClose').addEventListener('click', () => panel.classList.remove('open'));
        form.addEventListener('submit', e => { e.preventDefault(); const q = input.value.trim(); input.value = ''; ask(q); });
        messages.addEventListener('click', e => { const chip = e.target.closest('.chip'); if (chip) ask(chip.dataset.q); });
    }
});
