// Diagramme (Chart.js). Farben für hell/dunkel setzt js/theme.js (legelisteDiagrammeAnpassen).

(function () {
    const schrift = "'Inter', sans-serif";
    const zahl = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 1 });
    const ganzzahl = new Intl.NumberFormat('de-DE', { maximumFractionDigits: 0 });

    // Auf dem Handy: kleinere Punkte, dünnere Linien, kompakte Legende.
    function istHandy() {
        return window.matchMedia('(max-width: 639px)').matches;
    }

    function vorhandenesEntfernen(ctx) {
        const alt = Chart.getChart(ctx);
        if (alt) alt.destroy();
    }

    function legende(handy) {
        return {
            position: handy ? 'bottom' : 'top',
            labels: {
                usePointStyle: true,
                boxWidth: 8,
                boxHeight: 8,
                padding: handy ? 12 : 20,
                font: { family: schrift, size: handy ? 12 : 13, weight: '500' }
            }
        };
    }

    function tooltip(titel, wert) {
        return {
            padding: 10,
            boxPadding: 4,
            usePointStyle: true,
            borderWidth: 1,
            titleFont: { family: schrift, size: 13, weight: 'bold' },
            bodyFont: { family: schrift, size: 13 },
            callbacks: { title: titel, label: wert }
        };
    }

    function achse(handy, extra) {
        return Object.assign({
            border: { display: false },
            grid: { color: '#f1f5f9' },
            ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 6 },
        }, extra);
    }

    function achsenTitel(text, handy) {
        return { display: true, text: text, font: { family: schrift, size: handy ? 11 : 12, weight: '600' } };
    }

    // Kurzform für große Mengen: 12.500 -> "12,5 t"
    function kgKurz(v) {
        return Math.abs(v) >= 1000 ? zahl.format(v / 1000) + ' t' : ganzzahl.format(v) + ' kg';
    }

    function fertig() {
        if (window.legelisteDiagrammeAnpassen) window.legelisteDiagrammeAnpassen();
    }

    // ---- Futter- und Wasserverbrauch (Dashboard) ----------------------------------------
    window.renderConsumptionChart = (canvasId, labels, foodData, waterData) => {
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        vorhandenesEntfernen(ctx);
        const handy = istHandy();

        const linie = (label, daten, farbe, flaeche) => ({
            label: label,
            data: daten,
            borderColor: farbe,
            backgroundColor: flaeche,
            borderWidth: handy ? 2 : 2.5,
            pointRadius: handy ? 3 : 4,
            pointHoverRadius: 6,
            pointBackgroundColor: farbe,
            tension: 0.3,
            fill: true
        });

        new Chart(ctx, {
            type: 'line',
            data: {
                labels: labels,
                datasets: [
                    Object.assign(linie('Futter (kg)', foodData, '#e11d48', 'rgba(225, 29, 72, 0.08)'), { einheit: 'kg' }),
                    Object.assign(linie('Wasser (Liter)', waterData, '#0284c7', 'rgba(2, 132, 199, 0.08)'), { einheit: 'Liter' })
                ]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: {
                    legend: legende(handy),
                    tooltip: tooltip(
                        c => c[0].label,
                        c => ' ' + c.dataset.label.split(' (')[0] + ': ' + zahl.format(c.parsed.y) + ' ' + c.dataset.einheit)
                },
                scales: {
                    y: achse(handy, {
                        beginAtZero: true,
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 6, maxTicksLimit: 6, callback: v => ganzzahl.format(v) }
                    }),
                    x: achse(handy, {
                        grid: { display: false },
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 6, maxRotation: 0, autoSkip: true, maxTicksLimit: handy ? 4 : 7 }
                    })
                }
            }
        });
        fertig();
    };

    // ---- Futterbestand-Verlauf (Dashboard) ----------------------------------------------
    window.renderInventoryChart = (canvasId, labels, values) => {
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        vorhandenesEntfernen(ctx);
        const handy = istHandy();

        const letzter = values.length ? values[values.length - 1] : 0;
        const farbe = letzter < 1000 ? '#dc2626' : letzter < 3000 ? '#d97706' : '#059669';
        const flaeche = letzter < 1000 ? 'rgba(220, 38, 38, 0.10)' : letzter < 3000 ? 'rgba(217, 119, 6, 0.10)' : 'rgba(5, 150, 105, 0.10)';
        const negativ = values.some(v => v < 0);

        const datasets = [{
            label: 'Futterbestand',
            data: values,
            borderColor: farbe,
            backgroundColor: flaeche,
            borderWidth: handy ? 2 : 2.5,
            // Nur der letzte Punkt wird betont, die übrigen erscheinen beim Antippen.
            pointRadius: values.map((_, i) => i === values.length - 1 ? 4 : 0),
            pointHoverRadius: 6,
            pointBackgroundColor: farbe,
            tension: 0.2,
            fill: 'origin'
        }];
        if (negativ) {
            datasets.push({
                label: 'Null',
                data: values.map(() => 0),
                borderColor: '#dc2626',
                borderWidth: 1,
                borderDash: [4, 3],
                pointRadius: 0,
                pointHoverRadius: 0,
                fill: false
            });
        }

        new Chart(ctx, {
            type: 'line',
            data: { labels: labels, datasets: datasets },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: {
                    legend: { display: false },
                    tooltip: Object.assign(tooltip(
                        c => c[0].label,
                        c => ' Bestand: ' + ganzzahl.format(c.parsed.y) + ' kg'), {
                        filter: item => item.dataset.label !== 'Null'
                    })
                },
                scales: {
                    y: achse(handy, {
                        beginAtZero: true,
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 6, maxTicksLimit: 5, callback: v => kgKurz(v) }
                    }),
                    x: achse(handy, {
                        grid: { display: false },
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 6, maxRotation: 0, autoSkip: true, maxTicksLimit: handy ? 4 : 8 }
                    })
                }
            }
        });
        fertig();
    };

    // ---- Leistungskurve -----------------------------------------------------------------
    window.renderPerformanceCurve = (canvasId, labels, datasets) => {
        const ctx = document.getElementById(canvasId);
        if (!ctx) return;
        vorhandenesEntfernen(ctx);
        const handy = istHandy();
        const zeichen = ctx.getContext('2d');

        function verlauf(rgb) {
            const g = zeichen.createLinearGradient(0, 0, 0, 400);
            g.addColorStop(0, 'rgba(' + rgb + ', 0.22)');
            g.addColorStop(1, 'rgba(' + rgb + ', 0)');
            return g;
        }

        // IST kräftig, NORM in derselben Farbe gestrichelt, damit die Paare erkennbar sind.
        const art = {
            layActual:    { farbe: '#677239', rgb: '103, 114, 57',  achse: 'y',     einheit: '%' },
            layNorm:      { farbe: '#a7b16d',                       achse: 'y',     einheit: '%', norm: true },
            weightActual: { farbe: '#b45309', rgb: '180, 83, 9',    achse: 'y',     einheit: 'g' },
            weightNorm:   { farbe: '#e0a96d',                       achse: 'y',     einheit: 'g', norm: true },
            lossActual:   { farbe: '#0f766e', rgb: '15, 118, 110',  achse: 'yLoss', einheit: '%' },
            lossNorm:     { farbe: '#5eead4',                       achse: 'yLoss', einheit: '%', norm: true }
        };

        // Bis zur letzten Woche mit echten Daten plus 4 Wochen Ausblick anzeigen.
        let letzterIndex = 0;
        datasets.forEach(ds => {
            if (ds.type.includes('Norm')) return;
            for (let i = ds.data.length - 1; i >= 0; i--) {
                if (ds.data[i] !== null && ds.data[i] !== undefined) { letzterIndex = Math.max(letzterIndex, i); break; }
            }
        });
        const bisIndex = Math.min(labels.length - 1, letzterIndex + 4);

        // Achsen wachsen mit, falls Werte über dem üblichen Bereich liegen (z. B. Eigewicht > 100 g).
        const werte = filter => datasets.filter(filter).flatMap(ds => ds.data.slice(0, bisIndex + 1)).filter(v => v !== null && v !== undefined);
        const linksMax = Math.max(100, Math.ceil(Math.max(0, ...werte(ds => !ds.type.startsWith('loss'))) / 10) * 10);
        const rechtsMax = Math.max(10, Math.ceil(Math.max(0, ...werte(ds => ds.type.startsWith('loss'))) + 1));

        // Eine einzelne Woche als Punkt zeigen, damit schon nach der ersten Woche etwas zu sehen ist.
        const punkte = handy ? 2.5 : 3.5;

        const formatted = datasets.map(ds => {
            const a = art[ds.type] || { farbe: '#94a3b8', achse: 'y', einheit: '' };
            return {
                label: ds.label,
                data: ds.data,
                einheit: a.einheit,
                borderColor: a.farbe,
                backgroundColor: a.rgb ? verlauf(a.rgb) : 'transparent',
                fill: !a.norm && ds.type === 'layActual',
                borderWidth: a.norm ? (handy ? 1.5 : 2) : (handy ? 2.5 : 3),
                borderDash: a.norm ? [6, 4] : [],
                pointRadius: a.norm ? 0 : punkte,
                pointHoverRadius: a.norm ? 3 : 6,
                pointBackgroundColor: a.farbe,
                pointBorderWidth: 0,
                pointStyle: a.norm ? 'line' : 'circle',
                spanGaps: true,
                yAxisID: a.achse,
                tension: 0.3,
                order: a.norm ? 2 : 1
            };
        });

        new Chart(ctx, {
            type: 'line',
            data: { labels: labels, datasets: formatted },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                interaction: { intersect: false, mode: 'index' },
                plugins: {
                    legend: Object.assign(legende(handy), {
                        labels: Object.assign(legende(handy).labels, {
                            boxWidth: 18,
                            generateLabels: chart => chart.data.datasets.map((ds, i) => {
                                const norm = ds.borderDash && ds.borderDash.length > 0;
                                return {
                                    text: ds.label,
                                    datasetIndex: i,
                                    hidden: !chart.isDatasetVisible(i),
                                    fillStyle: ds.borderColor,
                                    strokeStyle: ds.borderColor,
                                    fontColor: chart.options.plugins.legend.labels.color,
                                    lineWidth: norm ? 2.5 : 0,
                                    lineDash: norm ? [4, 3] : [],
                                    pointStyle: norm ? 'line' : 'circle'
                                };
                            })
                        })
                    }),
                    tooltip: Object.assign(tooltip(
                        c => 'Lebenswoche ' + c[0].label,
                        c => c.parsed.y === null ? null : ' ' + c.dataset.label + ': ' + zahl.format(c.parsed.y) + ' ' + c.dataset.einheit), {
                        filter: item => item.parsed.y !== null && item.parsed.y !== undefined
                    })
                },
                scales: {
                    y: achse(handy, {
                        position: 'left',
                        min: 0,
                        max: linksMax,
                        title: achsenTitel(handy ? '% / g' : 'Legeleistung % · Eigewicht g', handy),
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 4, stepSize: 20 }
                    }),
                    yLoss: achse(handy, {
                        position: 'right',
                        min: 0,
                        max: rechtsMax,
                        title: achsenTitel(handy ? 'Verl. %' : 'Verluste %', handy),
                        grid: { display: false },
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 4, maxTicksLimit: 6, callback: v => zahl.format(v) }
                    }),
                    x: achse(handy, {
                        max: labels[bisIndex],
                        title: achsenTitel('Lebenswoche', handy),
                        grid: { display: false },
                        ticks: { font: { family: schrift, size: handy ? 11 : 12 }, padding: 4, maxRotation: 0, autoSkip: true, maxTicksLimit: handy ? 7 : 14 }
                    })
                }
            }
        });
        fertig();
    };
})();
