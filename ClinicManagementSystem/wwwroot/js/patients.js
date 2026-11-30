/* Patient module: live search + asynchronous record loading (no page reload). */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const form = document.getElementById('patientFilters');
    const results = document.getElementById('patientResults');
    const spinner = document.getElementById('patientSpinner');
    if (!form || !results) return;

    let controller = null;

    async function load() {
        const params = new URLSearchParams(new FormData(form));
        // Drop empty filters to keep URLs clean
        [...params.keys()].forEach(k => { if (!params.get(k)) params.delete(k); });
        const url = form.action + (params.toString() ? '?' + params : '');

        // Cancel the previous request if the user is still typing
        if (controller) controller.abort();
        controller = new AbortController();

        spinner.classList.remove('d-none');
        results.classList.add('results-loading');
        try {
            const res = await fetch(url, { headers: { 'X-Requested-With': 'XMLHttpRequest' }, signal: controller.signal });
            if (!res.ok) throw new Error('Search failed (' + res.status + ')');
            results.innerHTML = await res.text();
            history.replaceState(null, '', url);
        } catch (err) {
            if (err.name !== 'AbortError') App.toast(err.message, 'danger');
        } finally {
            spinner.classList.add('d-none');
            results.classList.remove('results-loading');
        }
    }

    form.querySelector('input[name="search"]').addEventListener('input', App.debounce(load, 300));
    form.querySelectorAll('select').forEach(s => s.addEventListener('change', load));
    form.addEventListener('submit', e => { e.preventDefault(); load(); });
});
