/* Calendar-style appointment interface: month grid filled from /Appointments/CalendarEvents (JSON). */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const grid = document.getElementById('calGrid');
    if (!grid) return;
    const title = document.getElementById('calTitle');
    const spinner = document.getElementById('calSpinner');
    const MAX_PER_DAY = 3;
    let current = new Date(); current.setDate(1);

    const iso = d => new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10);

    async function render() {
        const year = current.getFullYear(), month = current.getMonth();
        title.textContent = current.toLocaleDateString(undefined, { month: 'long', year: 'numeric' });

        // Grid starts on the Sunday on/before the 1st and spans 6 weeks.
        const start = new Date(year, month, 1);
        start.setDate(start.getDate() - start.getDay());
        const end = new Date(start); end.setDate(start.getDate() + 41);

        spinner.classList.remove('d-none');
        let events = [];
        try {
            events = await App.get('/Appointments/CalendarEvents?start=' + iso(start) + '&end=' + iso(end), true);
        } catch (e) { App.toast(e.message, 'danger'); }
        spinner.classList.add('d-none');

        const byDate = {};
        events.forEach(ev => (byDate[ev.date] = byDate[ev.date] || []).push(ev));

        const todayIso = iso(new Date());
        let html = ['Sun', 'Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat'].map(d => '<div class="cal-head">' + d + '</div>').join('');
        for (let i = 0; i < 42; i++) {
            const day = new Date(start); day.setDate(start.getDate() + i);
            const key = iso(day);
            const list = byDate[key] || [];
            const cls = ['cal-cell', day.getMonth() !== month ? 'other' : '', key === todayIso ? 'today' : ''].join(' ');
            html += '<div class="' + cls + '"><div class="cal-date">' + day.getDate() + '</div>';
            list.slice(0, MAX_PER_DAY).forEach(ev => {
                html += '<a class="cal-event" href="' + ev.url + '" style="background:' + ev.color + '" title="' +
                    App.escapeHtml(ev.time + ' · ' + ev.title + ' (' + ev.status + ')') + '">' +
                    App.escapeHtml(ev.time + ' ' + ev.title) + '</a>';
            });
            if (list.length > MAX_PER_DAY) {
                html += '<a class="cal-more" href="/Appointments?dateFrom=' + key + '&dateTo=' + key + '">+' + (list.length - MAX_PER_DAY) + ' more</a>';
            }
            html += '</div>';
        }
        grid.innerHTML = html;
    }

    document.getElementById('calPrev').addEventListener('click', () => { current.setMonth(current.getMonth() - 1); render(); });
    document.getElementById('calNext').addEventListener('click', () => { current.setMonth(current.getMonth() + 1); render(); });
    document.getElementById('calToday').addEventListener('click', () => { current = new Date(); current.setDate(1); render(); });
    render();
});
