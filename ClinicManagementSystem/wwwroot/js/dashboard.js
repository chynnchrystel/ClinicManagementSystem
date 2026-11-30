/* Dashboard charts (Chart.js). Data is serialized from the database-backed view model. */
document.addEventListener('DOMContentLoaded', function () {
    'use strict';
    const d = window.dashboardData;
    if (!d || typeof Chart === 'undefined') return;

    Chart.defaults.font.family = 'Inter, system-ui, sans-serif';
    Chart.defaults.color = '#64748B';

    const monthly = document.getElementById('monthlyChart');
    if (monthly) {
        new Chart(monthly, {
            type: 'bar',
            data: {
                labels: d.labels,
                datasets: [
                    { label: 'All appointments', data: d.totals, backgroundColor: 'rgba(37, 99, 235, .85)', borderRadius: 6, maxBarThickness: 26 },
                    { label: 'Completed', data: d.completed, backgroundColor: 'rgba(13, 148, 136, .85)', borderRadius: 6, maxBarThickness: 26 }
                ]
            },
            options: {
                responsive: true,
                plugins: { legend: { position: 'bottom', labels: { usePointStyle: true, boxWidth: 8 } } },
                scales: {
                    x: { grid: { display: false } },
                    y: { beginAtZero: true, ticks: { precision: 0 }, grid: { color: '#F1F5F9' } }
                }
            }
        });
    }

    const status = document.getElementById('statusChart');
    if (status) {
        new Chart(status, {
            type: 'doughnut',
            data: {
                labels: d.status.labels,
                datasets: [{
                    data: d.status.values,
                    backgroundColor: ['#F59E0B', '#2563EB', '#0D9488', '#16A34A', '#DC2626'],
                    borderWidth: 3, borderColor: '#fff', hoverOffset: 6
                }]
            },
            options: {
                cutout: '68%',
                maintainAspectRatio: false,
                plugins: { legend: { display: false } } // the page lists the counts next to the chart
            }
        });
    }
});
