/* Appointment list: status tabs, quick filters and asynchronous status updates. */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const form = document.getElementById('appointmentFilters');
    const statusInput = document.getElementById('statusFilter');
    const results = document.getElementById('appointmentResults');
    if (!form) return;

    // Status tabs → hidden "status" field → AJAX reload (handled by the generic data-ajax-filter in site.js)
    form.querySelectorAll('.status-tab').forEach(tab => {
        tab.addEventListener('click', () => {
            form.querySelectorAll('.status-tab').forEach(t => t.classList.remove('active'));
            tab.classList.add('active');
            statusInput.value = tab.dataset.status;
            form.ajaxReload();
        });
    });

    document.getElementById('todayFilter')?.addEventListener('click', () => {
        const today = new Date();
        const iso = new Date(today.getTime() - today.getTimezoneOffset() * 60000).toISOString().slice(0, 10);
        form.querySelector('[name="dateFrom"]').value = iso;
        form.querySelector('[name="dateTo"]').value = iso;
        form.ajaxReload();
    });

    const prompts = {
        approve: { title: 'Approve appointment?', message: 'The patient will see this appointment as confirmed.', ok: 'Approve', variant: 'success' },
        reject: { title: 'Reject this request?', message: 'The request will be declined and the time slot released.', ok: 'Reject', variant: 'danger', remarks: true },
        cancel: { title: 'Cancel appointment?', message: 'This cannot be undone. The time slot will be released.', ok: 'Cancel appointment', variant: 'danger', remarks: true },
        complete: { title: 'Mark as completed?', message: 'Confirm the patient has been seen. You can add a consultation record afterwards.', ok: 'Mark completed', variant: 'success' }
    };

    // Event delegation: works for rows loaded later via AJAX too
    results.addEventListener('click', async (e) => {
        const btn = e.target.closest('[data-status-action]');
        if (!btn) return;
        const action = btn.dataset.statusAction;
        const p = prompts[action];
        const answer = await App.confirm({ title: p.title, message: p.message, okText: p.ok, variant: p.variant, remarks: p.remarks });
        if (!answer.ok) return;

        btn.disabled = true;
        const original = btn.innerHTML;
        btn.innerHTML = '<span class="spinner-border spinner-border-sm"></span>';
        try {
            const res = await App.post('/Appointments/UpdateStatus', { id: Number(btn.dataset.id), action, remarks: answer.remarks });
            App.toast(res.message, 'success');
            // Update the badge in place, then refresh the list so counts and actions stay accurate
            const row = btn.closest('tr');
            const badge = row?.querySelector('[data-status-badge]');
            if (badge) { badge.className = 'badge rounded-pill ' + res.badgeClass; badge.textContent = res.status; }
            setTimeout(() => form.ajaxReload(), 600);
        } catch (err) {
            App.toast(err.message, 'danger');
            btn.disabled = false;
            btn.innerHTML = original;
        }
    });
});
