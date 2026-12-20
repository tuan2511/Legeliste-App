// Offline-Formular (Notion: "Offline-Formular")
// - Stammdaten (Ställe, Zyklus, letzte Licht- und Auslaufzeiten) werden bei Netz geladen und im Gerät gespeichert.
// - Gespeicherte Einträge kommen in eine Warteschlange im Gerät und werden gesendet, sobald Netz da ist.
// - Gibt es für Stall + Tag schon einen Eintrag, überschreibt der Server nichts; der Admin bekommt einen Hinweis.
(function () {
    'use strict';

    const KEY_DATEN = 'legeliste.offline.stammdaten';
    const KEY_WARTESCHLANGE = 'legeliste.offline.warteschlange';
    const MAX_ZEITEN = 4;

    const $ = id => document.getElementById(id);
    let stammdaten = null;
    let sendetGerade = false;

    // ---------- Speicher im Gerät ----------
    const lesen = (key, standard) => {
        try { return JSON.parse(localStorage.getItem(key)) ?? standard; } catch { return standard; }
    };
    const schreiben = (key, wert) => localStorage.setItem(key, JSON.stringify(wert));
    const warteschlange = () => lesen(KEY_WARTESCHLANGE, []);

    // ---------- Hilfen ----------
    const heute = () => isoDatum(new Date());
    function isoDatum(d) {
        const z = n => String(n).padStart(2, '0');
        return `${d.getFullYear()}-${z(d.getMonth() + 1)}-${z(d.getDate())}`;
    }
    const deDatum = iso => iso ? iso.split('-').reverse().join('.') : '';
    const kurzeZeit = t => t ? String(t).substring(0, 5) : '';
    const zahl = id => { const v = $(id).value.trim(); return v === '' ? null : Number(v.replace(',', '.')); };
    const neueId = () => (crypto.randomUUID ? crypto.randomUUID()
        : 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, c => {
            const r = Math.random() * 16 | 0; return (c === 'x' ? r : (r & 0x3 | 0x8)).toString(16);
        }));
    const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));

    function meldung(text, art) {
        const farben = {
            ok: 'border-emerald-200 bg-emerald-50 text-emerald-800',
            info: 'border-marke-200 bg-marke-50 text-marke-800',
            warnung: 'border-amber-200 bg-amber-50 text-amber-900',
            fehler: 'border-red-200 bg-red-50 text-red-800'
        };
        const el = $('meldung');
        el.className = 'rounded-xl border p-4 text-sm ' + (farben[art] || farben.info);
        el.innerHTML = text;
        el.classList.remove('hidden');
        el.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
    }

    function netzAnzeige() {
        const el = $('netz');
        if (navigator.onLine) {
            el.textContent = 'Online';
            el.className = 'rounded-full bg-emerald-100 px-3 py-1 text-xs font-semibold text-emerald-700';
        } else {
            el.textContent = 'Offline';
            el.className = 'rounded-full bg-slate-200 px-3 py-1 text-xs font-semibold text-slate-700';
        }
    }

    // ---------- Stammdaten ----------
    async function stammdatenLaden() {
        stammdaten = lesen(KEY_DATEN, null);
        if (!navigator.onLine) { anzeigen(); return; }
        // Mit Netz zuerst die Anmeldung prüfen, damit Abgemeldete das Formular gar nicht erst sehen.
        // Bei schwachem Netz nach 3 s die gespeicherten Daten zeigen (wie ohne Netz).
        const warten = setTimeout(anzeigen, 3000);
        try {
            const r = await fetch('/api/offline/stammdaten', { credentials: 'same-origin', cache: 'no-store' });
            if (r.status === 401) { clearTimeout(warten); zurAnmeldung(); return; }
            // 403: Start-Passwort muss erst geändert werden
            if (r.status === 403) { clearTimeout(warten); location.replace('/passwort-aendern'); return; }
            if (r.ok) {
                stammdaten = await r.json();
                schreiben(KEY_DATEN, stammdaten);
            }
        } catch { /* kein Netz: gespeicherte Daten nutzen */ }
        clearTimeout(warten);
        anzeigen();
    }

    // Nicht angemeldet: Stammdaten (Ställe, Benutzername) aus dem Gerät löschen und zur Anmeldung.
    // Noch nicht gesendete Einträge bleiben im Gerät und werden nach dem Anmelden gesendet.
    function zurAnmeldung() {
        localStorage.removeItem(KEY_DATEN);
        stammdaten = null;
        $('formular').classList.add('hidden');
        location.replace('/login');
    }

    function anzeigen() {
        if (!stammdaten) {
            $('formular').classList.add('hidden');
            $('keineDaten').classList.remove('hidden');
            return;
        }
        $('keineDaten').classList.add('hidden');
        $('formular').classList.remove('hidden');
        $('benutzer').textContent = stammdaten.benutzer ? 'Angemeldet: ' + stammdaten.benutzer : 'Offline-Formular';
        $('geladenAm').textContent = stammdaten.geladenAm ? new Date(stammdaten.geladenAm).toLocaleString('de-DE') : '–';
        staelleFuellen();
    }

    function staelleFuellen() {
        const sel = $('stall');
        const bisher = sel.value;
        const datum = $('datum').value || heute();
        const staelle = (stammdaten?.staelle || []).filter(s => !s.ausstallungsDatum || s.ausstallungsDatum > datum);
        sel.innerHTML = '<option value="">– Stall wählen –</option>' +
            staelle.map(s => `<option value="${s.id}">${esc(s.name)}</option>`).join('');
        if (staelle.some(s => String(s.id) === bisher)) sel.value = bisher;
        stallGewaehlt();
    }

    const aktuellerStall = () => (stammdaten?.staelle || []).find(s => String(s.id) === $('stall').value);

    function stallGewaehlt() {
        const s = aktuellerStall();
        const hinweis = $('zyklusHinweis');
        if (s && s.zyklusTage > 1) {
            const von = new Date($('datum').value || heute());
            const bis = new Date(von); bis.setDate(bis.getDate() + s.zyklusTage - 1);
            hinweis.textContent = `Mehrtages-Zyklus: Der Verbrauch gilt für ${deDatum(isoDatum(von))} bis ${deDatum(isoDatum(bis))}.`;
            hinweis.classList.remove('hidden');
        } else {
            hinweis.classList.add('hidden');
        }
        lichtSetzen(s);
        auslaufSetzen(s);
    }

    function lichtSetzen(s) {
        if (s && s.lichtVon && s.lichtBis) {
            $('lichtBisher').textContent = `${kurzeZeit(s.lichtVon)} – ${kurzeZeit(s.lichtBis)} Uhr`;
            $('lichtFrage').classList.remove('hidden');
            document.querySelector('input[name=lichtGleich][value=ja]').checked = true;
            $('lichtVon').value = kurzeZeit(s.lichtVon);
            $('lichtBis').value = kurzeZeit(s.lichtBis);
        } else {
            $('lichtFrage').classList.add('hidden');
        }
        lichtFelderAnzeigen();
    }

    function auslaufSetzen(s) {
        // Auslaufzeiten wie die Lichtzeit: vom letzten Eintrag übernehmen (auch "kein Auslauf")
        $('auslaufzeiten').innerHTML = '';
        if (s && Array.isArray(s.auslauf)) {
            $('auslaufBisher').innerHTML = s.auslauf.length === 0
                ? 'Zuletzt <strong>kein Auslauf</strong>. Bleibt es so?'
                : 'Bisherige Auslaufzeit' + (s.auslauf.length > 1 ? 'en' : '') + ': <strong>'
                    + s.auslauf.map(a => esc(kurzeZeit(a.von) || '?') + ' – ' + esc(kurzeZeit(a.bis) || '?') + ' Uhr').join(', ')
                    + '</strong>. Bleibt es so?';
            $('auslaufFrage').classList.remove('hidden');
            document.querySelector('input[name=auslaufGleich][value=ja]').checked = true;
            s.auslauf.forEach(a => {
                zeitZeile('auslaufzeiten', true);
                const zeile = $('auslaufzeiten').lastElementChild;
                zeile.querySelector('.von').value = kurzeZeit(a.von);
                zeile.querySelector('.bis').value = kurzeZeit(a.bis);
            });
        } else {
            $('auslaufFrage').classList.add('hidden');
        }
        plusKnoepfe();
        auslaufFelderAnzeigen();
    }

    function auslaufFelderAnzeigen() {
        const fragtNach = !$('auslaufFrage').classList.contains('hidden');
        const gleich = document.querySelector('input[name=auslaufGleich]:checked')?.value === 'ja';
        $('auslaufFelder').classList.toggle('hidden', fragtNach && gleich);
    }

    function lichtFelderAnzeigen() {
        const fragtNach = !$('lichtFrage').classList.contains('hidden');
        const gleich = document.querySelector('input[name=lichtGleich]:checked')?.value === 'ja';
        $('lichtFelder').classList.toggle('hidden', fragtNach && gleich);
    }

    // ---------- Zeit-Zeilen ----------
    function zeitZeile(container, mitBis) {
        const anzahl = $(container).children.length;
        if (anzahl >= MAX_ZEITEN) return;
        const zeile = document.createElement('div');
        zeile.className = 'flex items-center gap-2';
        zeile.innerHTML = mitBis
            ? '<input type="time" class="von block w-full rounded-lg border border-slate-200 px-3 py-3 text-base" aria-label="von" /><span class="text-slate-400">–</span><input type="time" class="bis block w-full rounded-lg border border-slate-200 px-3 py-3 text-base" aria-label="bis" />'
            : '<input type="time" class="von block w-full rounded-lg border border-slate-200 px-3 py-3 text-base" aria-label="Uhrzeit" />';
        const weg = document.createElement('button');
        weg.type = 'button';
        weg.className = 'flex h-11 w-11 shrink-0 items-center justify-center text-slate-400';
        weg.setAttribute('aria-label', 'Zeit entfernen');
        weg.textContent = '✕';
        weg.onclick = () => { zeile.remove(); plusKnoepfe(); };
        zeile.appendChild(weg);
        $(container).appendChild(zeile);
        plusKnoepfe();
    }

    function plusKnoepfe() {
        $('plusKontrolle').classList.toggle('hidden', $('kontrollzeiten').children.length >= MAX_ZEITEN);
        $('plusAuslauf').classList.toggle('hidden', $('auslaufzeiten').children.length >= MAX_ZEITEN);
    }

    const zeiten = (container, klasse) =>
        [...$(container).querySelectorAll('.' + klasse)].map(i => i.value || null);

    // ---------- Speichern ----------
    function eintragAusFormular() {
        const fehler = [];
        const datum = $('datum').value;
        const stall = aktuellerStall();
        if (!datum) fehler.push('Datum fehlt.');
        else if (datum > heute()) fehler.push('Datum darf nicht in der Zukunft liegen.');
        if (!stall) fehler.push('Bitte einen Stall wählen.');
        for (const [id, name] of [['verluste', 'Verluste'], ['eier1', 'Eier 1e Wahl'], ['futter', 'Futter'], ['wasser', 'Wasser']]) {
            if (zahl(id) === null) fehler.push(name + ' fehlt.');
        }
        const zahlen = ['verluste', 'zugaenge', 'eier1', 'eier2', 'futter', 'wasser', 'lieferung', 'eigewicht', 'koerpergewicht'].map(zahl);
        if (zahlen.some(v => v !== null && (isNaN(v) || v < 0))) fehler.push('Zahlenwerte dürfen nicht negativ sein.');
        const geliefert = document.querySelector('input[name=geliefert]:checked')?.value === 'ja';
        if (geliefert && !(zahl('lieferung') > 0)) fehler.push('Bitte die gelieferte Futtermenge eingeben oder bei der Futterlieferung „Nein“ wählen.');
        if (fehler.length) return { fehler };

        return {
            eintrag: {
                offlineId: neueId(),
                date: datum,
                stallId: stall.id,
                stallName: stall.name, // nur für die Anzeige im Gerät
                erfasstAm: new Date().toISOString(),
                verluste: zahl('verluste'),
                zugaengeTiere: zahl('zugaenge'),
                eier1Wahl: zahl('eier1'),
                eier2Wahl: zahl('eier2'),
                futterKg: zahl('futter'),
                wasserLiter: zahl('wasser'),
                futterlieferungKg: geliefert ? zahl('lieferung') : null,
                lichtVon: $('lichtVon').value || null,
                lichtBis: $('lichtBis').value || null,
                kontrollzeiten: zeiten('kontrollzeiten', 'von'),
                auslaufVon: zeiten('auslaufzeiten', 'von'),
                auslaufBis: zeiten('auslaufzeiten', 'bis'),
                eigewicht: zahl('eigewicht'),
                koerpergewichtKg: zahl('koerpergewicht'),
                bemerkungen: $('bemerkungen').value.trim() || null
            }
        };
    }

    function formularLeeren() {
        for (const id of ['verluste', 'zugaenge', 'eier1', 'eier2', 'futter', 'wasser', 'lieferung', 'eigewicht', 'koerpergewicht', 'bemerkungen']) $(id).value = '';
        document.querySelector('input[name=geliefert][value=nein]').checked = true;
        $('lieferung').classList.add('hidden');
        $('kontrollzeiten').innerHTML = '';
        $('auslaufzeiten').innerHTML = '';
        plusKnoepfe();
        stallGewaehlt();
    }

    async function speichern(ev) {
        ev.preventDefault();
        const { eintrag, fehler } = eintragAusFormular();
        if (fehler) { meldung(fehler.map(esc).join('<br>'), 'fehler'); return; }

        const liste = warteschlange();
        if (liste.some(e => e.stallId === eintrag.stallId && e.date === eintrag.date)) {
            meldung(`Für ${esc(eintrag.stallName)} am ${deDatum(eintrag.date)} wartet schon ein Eintrag im Handy. Nicht doppelt gespeichert.`, 'warnung');
            return;
        }
        liste.push(eintrag);
        schreiben(KEY_WARTESCHLANGE, liste);
        formularLeeren();
        warteschlangeAnzeigen();
        window.scrollTo({ top: 0, behavior: 'smooth' });

        if (navigator.onLine) {
            await senden();
        } else {
            meldung(`Eintrag für ${esc(eintrag.stallName)} am ${deDatum(eintrag.date)} im Handy gespeichert. Er wird gesendet, sobald Netz da ist.`, 'info');
        }
    }

    // ---------- Senden ----------
    async function senden() {
        if (sendetGerade || !navigator.onLine) return;
        const liste = warteschlange();
        if (!liste.length) return;
        sendetGerade = true;
        const ergebnisse = [];
        let abbruch = null;

        for (const eintrag of liste) {
            if (eintrag.fehler) continue; // vom Server abgelehnt; Mitarbeiter entscheidet
            let r;
            try {
                r = await fetch('/api/offline/eintraege', {
                    method: 'POST',
                    credentials: 'same-origin',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify(eintrag)
                });
            } catch {
                abbruch = 'netz';
                break;
            }
            if (r.status === 401) { abbruch = 'login'; break; }
            const antwort = await r.json().catch(() => ({}));
            const aktuell = warteschlange();
            const index = aktuell.findIndex(e => e.offlineId === eintrag.offlineId);
            if (r.ok) {
                if (index >= 0) aktuell.splice(index, 1);
                ergebnisse.push({ eintrag, status: antwort.status });
            } else if (r.status === 400) {
                if (index >= 0) aktuell[index].fehler = antwort.text || 'Vom Server abgelehnt.';
                ergebnisse.push({ eintrag, status: 'fehler', text: antwort.text });
            } else {
                abbruch = 'server';
                break;
            }
            schreiben(KEY_WARTESCHLANGE, aktuell);
        }
        sendetGerade = false;
        warteschlangeAnzeigen();

        const zeilen = ergebnisse.map(({ eintrag, status, text }) => {
            const wer = `${esc(eintrag.stallName)} am ${deDatum(eintrag.date)}`;
            if (status === 'gespeichert') return `✓ ${wer} gesendet, wartet auf Freigabe.`;
            if (status === 'konflikt') return `⚠ ${wer}: Es gab schon einen Eintrag. Nichts wurde überschrieben, der Chef bekommt einen Hinweis.`;
            return `✕ ${wer}: ${esc(text)}`;
        });
        if (abbruch === 'login') zeilen.push('Zum Senden bitte <a class="font-semibold underline" href="/login">anmelden</a> und dieses Formular wieder öffnen. Die Einträge bleiben im Handy.');
        if (abbruch === 'server') zeilen.push('Der Server antwortet gerade nicht richtig. Es wird später noch einmal versucht.');
        if (zeilen.length) {
            const art = abbruch === 'login' || ergebnisse.some(e => e.status !== 'gespeichert') ? 'warnung' : 'ok';
            meldung(zeilen.join('<br>'), art);
        }
    }

    function warteschlangeAnzeigen() {
        const liste = warteschlange();
        $('warteschlange').classList.toggle('hidden', liste.length === 0);
        $('anzahlWartend').textContent = liste.length === 1 ? '1 Eintrag' : liste.length + ' Einträge';
        $('listeWartend').innerHTML = liste.map(e => `
            <li class="flex items-center justify-between gap-2">
                <span>${esc(e.stallName)} · ${deDatum(e.date)}${e.fehler ? ' – <strong class="text-red-700">' + esc(e.fehler) + '</strong>' : ''}</span>
                ${e.fehler ? `<button type="button" data-loeschen="${esc(e.offlineId)}" class="rounded border border-red-200 px-2 py-1 text-red-700">Verwerfen</button>` : ''}
            </li>`).join('');
    }

    // ---------- Start ----------
    function start() {
        const jetzt = new Date();
        const vorschlag = new Date(jetzt);
        if (jetzt.getHours() < 12) vorschlag.setDate(vorschlag.getDate() - 1); // wie im normalen Formular
        $('datum').value = isoDatum(vorschlag);
        $('datum').max = heute();

        $('datum').addEventListener('change', staelleFuellen);
        $('stall').addEventListener('change', stallGewaehlt);
        document.querySelectorAll('input[name=lichtGleich]').forEach(r => r.addEventListener('change', () => {
            lichtFelderAnzeigen();
            if (document.querySelector('input[name=lichtGleich]:checked').value === 'ja') lichtSetzen(aktuellerStall());
        }));
        document.querySelectorAll('input[name=geliefert]').forEach(r => r.addEventListener('change', () => {
            const ja = document.querySelector('input[name=geliefert]:checked').value === 'ja';
            $('lieferung').classList.toggle('hidden', !ja);
            if (!ja) $('lieferung').value = '';
        }));
        document.querySelectorAll('input[name=auslaufGleich]').forEach(r => r.addEventListener('change', () => {
            // "Ja" setzt die bisherigen Zeiten wieder ein; "Nein" lässt sie zum Bearbeiten stehen
            if (document.querySelector('input[name=auslaufGleich]:checked').value === 'ja') auslaufSetzen(aktuellerStall());
            else auslaufFelderAnzeigen();
        }));
        $('plusKontrolle').onclick = () => zeitZeile('kontrollzeiten', false);
        $('plusAuslauf').onclick = () => zeitZeile('auslaufzeiten', true);
        $('formular').addEventListener('submit', speichern);
        $('jetztSenden').onclick = () => navigator.onLine ? senden() : meldung('Kein Netz. Die Einträge bleiben im Handy.', 'warnung');
        $('listeWartend').addEventListener('click', ev => {
            const id = ev.target?.dataset?.loeschen;
            if (!id || !confirm('Diesen abgelehnten Eintrag im Handy löschen?')) return;
            schreiben(KEY_WARTESCHLANGE, warteschlange().filter(e => e.offlineId !== id));
            warteschlangeAnzeigen();
        });

        window.addEventListener('online', () => { netzAnzeige(); stammdatenLaden().then(senden); });
        window.addEventListener('offline', netzAnzeige);
        // Seite kommt per "Zurück" aus dem Browser-Speicher: Anmeldung erneut prüfen
        window.addEventListener('pageshow', ev => { if (ev.persisted) stammdatenLaden(); });
        document.addEventListener('visibilitychange', () => { if (!document.hidden) senden(); });
        setInterval(senden, 60000);

        netzAnzeige();
        plusKnoepfe();
        warteschlangeAnzeigen();
        stammdatenLaden().then(senden);

        if ('serviceWorker' in navigator) {
            navigator.serviceWorker.register('/offline/sw.js', { scope: '/offline/' }).catch(() => { });
        }
    }

    start();
})();
