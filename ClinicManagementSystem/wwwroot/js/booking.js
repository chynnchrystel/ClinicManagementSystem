/*
 * Booking / rescheduling: loads doctors and time slots dynamically (Fetch API).
 * Used by Appointments/Create and Appointments/Reschedule.
 * The server validates everything again on submit – this script only improves the experience.
 */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const spec = document.getElementById('SpecializationId');
    const doctor = document.getElementById('DoctorId');           // <select> (create) or hidden input (reschedule)
    const date = document.getElementById('AppointmentDate') || document.getElementById('NewDate');
    const time = document.getElementById('AppointmentTime') || document.getElementById('NewTime');
    const grid = document.getElementById('slotGrid');
    const message = document.getElementById('slotMessage');
    const daysHint = document.getElementById('doctorDays');
    const spinner = document.getElementById('doctorSpinner');
    const excludeId = grid?.dataset.excludeId || '';
    if (!doctor || !date || !grid) return;

    const dayNames = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'];
    let doctorDays = {}; // doctorId -> [dayOfWeek]
    // Request counters: when the user changes fields quickly, only the newest response is applied.
    let doctorRequest = 0, slotRequest = 0;

    const setText = (id, text) => { const el = document.getElementById(id); if (el) el.textContent = text || '—'; };
    const formatDate = (iso) => iso ? new Date(iso + 'T00:00:00').toLocaleDateString(undefined, { weekday: 'short', month: 'short', day: 'numeric', year: 'numeric' }) : '';

    function updateSummary() {
        if (doctor.tagName === 'SELECT') setText('sumDoctor', doctor.value ? doctor.options[doctor.selectedIndex].text : '');
        setText('sumDate', formatDate(date.value));
        const sel = grid.querySelector('.slot-btn.selected');
        setText('sumTime', sel ? sel.textContent : '');
    }

    function showDays() {
        if (!daysHint) return;
        const days = doctorDays[doctor.value];
        daysHint.textContent = days && days.length ? 'Available on: ' + days.sort().map(d => dayNames[d]).join(', ') : '';
    }

    // Step 1: specialization → doctors currently accepting appointments
    async function loadDoctors() {
        if (!spec || doctor.tagName !== 'SELECT') return;
        const keep = doctor.value;
        const request = ++doctorRequest;
        spinner?.classList.remove('d-none');
        try {
            const list = await App.get('/Appointments/AvailableDoctors' + (spec.value ? '?specializationId=' + spec.value : ''), true);
            if (request !== doctorRequest) return; // a newer request superseded this one
            doctor.innerHTML = '<option value="">' + (list.length ? 'Select a doctor…' : 'No doctors available') + '</option>';
            doctorDays = {};
            list.forEach(d => {
                doctorDays[d.id] = d.days;
                const opt = document.createElement('option');
                opt.value = d.id;
                opt.textContent = d.name + (spec.value ? '' : ' — ' + d.specialization);
                doctor.appendChild(opt);
            });
            if (list.some(d => String(d.id) === keep)) doctor.value = keep;
            showDays();
            loadSlots();
        } catch (err) { App.toast(err.message, 'danger'); }
        finally { spinner?.classList.add('d-none'); }
    }

    // Step 2: doctor + date → time slots (taken / past slots are disabled)
    async function loadSlots() {
        time.value = time.dataset.keep || '';
        updateSummary();
        grid.innerHTML = '';
        if (!doctor.value || !date.value) { message.textContent = 'Select a doctor and date to see available times.'; return; }
        message.innerHTML = '<span class="spinner-border spinner-border-sm text-primary me-1"></span>Loading slots…';
        const request = ++slotRequest;
        try {
            const url = '/Appointments/AvailableSlots?doctorId=' + doctor.value + '&date=' + date.value + (excludeId ? '&excludeAppointmentId=' + excludeId : '');
            const data = await App.get(url, true);
            if (request !== slotRequest) return; // stale response
            grid.innerHTML = '';
            const free = data.slots.filter(s => s.available).length;
            message.textContent = data.message || (free + ' slot(s) available');
            data.slots.forEach(s => {
                const b = document.createElement('button');
                b.type = 'button';
                b.className = 'slot-btn';
                b.textContent = s.label;
                b.dataset.value = s.value;
                b.disabled = !s.available;
                b.title = s.available ? 'Available' : 'Not available';
                if (s.available && s.value === time.dataset.keep) b.classList.add('selected');
                b.addEventListener('click', () => {
                    grid.querySelectorAll('.slot-btn').forEach(x => x.classList.remove('selected'));
                    b.classList.add('selected');
                    time.value = s.value;
                    if (window.jQuery && jQuery(time).closest('form').data('validator')) jQuery(time).valid();
                    updateSummary();
                });
                grid.appendChild(b);
            });
            if (!grid.querySelector('.slot-btn.selected')) time.value = '';
            time.dataset.keep = '';
            updateSummary();
        } catch (err) {
            message.textContent = '';
            App.toast(err.message, 'danger');
        }
    }

    // Hidden field must be validated even though it is hidden (jQuery Validate ignores hidden by default)
    if (window.jQuery && jQuery.validator) {
        const v = jQuery(time).closest('form').data('validator');
        if (v) v.settings.ignore = ':hidden:not(#' + time.id + ')';
    }

    time.dataset.keep = time.value; // re-select after a server-side validation error
    spec?.addEventListener('change', loadDoctors);
    if (doctor.tagName === 'SELECT') doctor.addEventListener('change', () => { showDays(); loadSlots(); });
    date.addEventListener('change', loadSlots);

    if (spec && doctor.tagName === 'SELECT') loadDoctors(); else loadSlots();
});
