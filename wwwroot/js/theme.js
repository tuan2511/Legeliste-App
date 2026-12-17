// Dunkelmodus: "system" (Standard, folgt dem Gerät), "hell" oder "dunkel".
// Wird im <head> geladen, damit die Seite nicht kurz hell aufblitzt.
(function () {
    var KEY = 'legeliste.theme';
    var media = window.matchMedia ? window.matchMedia('(prefers-color-scheme: dark)') : null;

    function modus() {
        try { return localStorage.getItem(KEY) || 'system'; } catch (e) { return 'system'; }
    }
    function istDunkel() {
        var m = modus();
        return m === 'dunkel' || (m === 'system' && !!(media && media.matches));
    }
    function anwenden() {
        var dunkel = istDunkel();
        document.documentElement.classList.toggle('dark', dunkel);
        var meta = document.querySelector('meta[name="theme-color"]');
        if (meta) meta.setAttribute('content', dunkel ? '#0b1120' : '#ffffff');
        // Beschriftung des Umschalters per CSS (html[data-theme]), damit Blazor-Neuaufbau sie nicht zurücksetzt
        document.documentElement.setAttribute('data-theme', modus());
        diagrammeAnpassen(dunkel);
    }

    // Farben für Chart.js-Diagramme (Achsen, Gitter, Tooltip)
    window.legelisteChartFarben = function () {
        var d = istDunkel();
        return {
            text: d ? '#94a3b8' : '#64748b',
            gitter: d ? '#1e293b' : '#f1f5f9',
            tooltipBg: d ? 'rgba(19, 28, 46, 0.95)' : 'rgba(255, 255, 255, 0.9)',
            tooltipText: d ? '#f1f5f9' : '#1e293b',
            tooltipRand: d ? '#334155' : '#e2e8f0'
        };
    };
    function diagrammeAnpassen() {
        if (!window.Chart || !window.Chart.instances) return;
        var f = window.legelisteChartFarben();
        Object.values(window.Chart.instances).forEach(function (c) {
            var o = c.options;
            Object.values(o.scales || {}).forEach(function (s) {
                if (s.ticks) s.ticks.color = f.text;
                if (s.grid) s.grid.color = f.gitter;
                if (s.title) s.title.color = f.text;
            });
            if (o.plugins && o.plugins.legend && o.plugins.legend.labels) o.plugins.legend.labels.color = f.text;
            if (o.plugins && o.plugins.tooltip) {
                o.plugins.tooltip.backgroundColor = f.tooltipBg;
                o.plugins.tooltip.titleColor = f.tooltipText;
                o.plugins.tooltip.bodyColor = f.tooltipText;
                o.plugins.tooltip.borderColor = f.tooltipRand;
            }
            c.update('none');
        });
    }

    // Reihenfolge beim Klicken: automatisch -> hell -> dunkel -> automatisch
    window.legelisteDiagrammeAnpassen = diagrammeAnpassen;

    window.legelisteThemeWechseln = function () {
        var naechster = { system: 'hell', hell: 'dunkel', dunkel: 'system' }[modus()];
        try { localStorage.setItem(KEY, naechster); } catch (e) { }
        anwenden();
    };

    anwenden();
    if (media && media.addEventListener) media.addEventListener('change', anwenden);
    document.addEventListener('DOMContentLoaded', anwenden);
    // Blazor ersetzt bei Seitenwechseln Teile des DOM
    window.addEventListener('load', function () {
        if (window.Blazor && window.Blazor.addEventListener) window.Blazor.addEventListener('enhancedload', anwenden);
    });
})();

// Tatsächlich sichtbare Höhe für Dialoge. Chrome auf Android zählt bei 100dvh teils die
// eigene Leiste unten mit, dann wird ein hoher Dialog oben/unten abgeschnitten.
(function () {
    var vv = window.visualViewport;
    function setzen() {
        var h = vv ? vv.height : window.innerHeight;
        var t = vv ? vv.offsetTop : 0;
        document.documentElement.style.setProperty('--vvh', Math.round(h) + 'px');
        document.documentElement.style.setProperty('--vvt', Math.round(t) + 'px');
    }
    setzen();
    if (vv) { vv.addEventListener('resize', setzen); vv.addEventListener('scroll', setzen); }
    window.addEventListener('resize', setzen);
    window.addEventListener('orientationchange', function () { setTimeout(setzen, 300); });
})();
