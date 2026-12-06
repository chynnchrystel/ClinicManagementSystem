/*
 * Appointment actions:
 *  - status tabs / quick filters on the appointment list
 *  - Approve / Decline / Complete / Cancel buttons (any element with data-status-action),
 *    used on the appointment list AND on the dashboard. Status is updated asynchronously.
 */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const form = document.getElementById('appointmentFilters');
    const statusInput = document.getElementById('statusFilter');

    if (form) {
        // Status tabs → hidden "status" field → AJAX reload (generic data-ajax-filter in site.js)
        form.querySelectorAll('.status-tab').forEach(tab => {
            tab.addEventListener('click', () => {
                form.querySelectorAll('.status-tab').forEach(t => t.classList.remove('active'));
                tab.classList.add('active');
                statusInput.value = tab.dataset.status;
                form.ajaxReload();
            });
        });

        // Upcoming / Past / All switch
form.querySelectorAll('[data-when]').forEach(btn => {
    btn.addEventListener('click', () => {
        form.querySelectorAll('[data-when]').forEach(b => b.classList.replace('btn-primary', 'btn-light'));
        btn.classList.replace('btn-light', 'btn-primary');
        document.getElementById('whenFilter').value = btn.dataset.when;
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
    }

    const prompts = {
        approve: { title: 'Approve this appointment?', message: 'The patient will see it as confirmed.', ok: 'Approve', variant: 'success' },
        reject: { title: 'Decline this request?', message: 'The time slot will be freed. You can add a reason for the patient.', ok: 'Decline', variant: 'danger', remarks: true },
        cancel: { title: 'Cancel this appointment?', message: 'This cannot be undone. The time slot will be freed.', ok: 'Cancel appointment', variant: 'danger', remarks: true },
        complete: { title: 'Mark as completed?', message: 'Confirm the patient has been seen.', ok: 'Mark completed', variant: 'success' },
        noshow: { title: 'Patient did not come?', message: 'The visit will be closed as a no-show. The patient will see that they did not attend.', ok: 'Mark no-show', variant: 'danger', remarks: true },
        'accept-time': { title: 'Accept the new time?', message: 'Your appointment will be confirmed for the time your doctor proposed.', ok: 'Accept new time', variant: 'success' },
        'decline-time': { title: 'Decline the new time?', message: 'The appointment will be cancelled and the slot freed. You can book again anytime.', ok: 'Decline', variant: 'danger', remarks: true }
    };

    // Event delegation on the whole page: also works for rows loaded later via AJAX.
    document.addEventListener('click', async (e) => {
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
            const row = btn.closest('[data-appointment-row]');
            const badge = row?.querySelector('[data-status-badge]');
            if (badge) { badge.className = 'badge rounded-pill ' + res.badgeClass; badge.textContent = res.status; }
            // Refresh so counts and the available buttons stay accurate.
            setTimeout(() => form?.ajaxReload ? form.ajaxReload() : window.location.reload(), 700);
        } catch (err) {
            App.toast(err.message, 'danger');
            btn.disabled = false;
            btn.innerHTML = original;
        }
    });
});
