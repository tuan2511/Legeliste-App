// Service Worker für das Offline-Formular (Notion: "Offline-Formular").
// Hält Seite, Skript und Styles im Gerät, damit das Formular ohne Netz startet.
// Bei Änderungen an index.html/offline.js die Nummer erhöhen, damit alte Caches verschwinden
const CACHE = 'legeliste-offline-v4';
const DATEIEN = [
    '/offline/index.html',
    '/offline/offline.js',
    '/offline/manifest.webmanifest',
    '/css/tailwind.css',
    '/js/theme.js',
    '/fonts/inter/inter-latin-wght-normal.woff2',
    '/favicon.png'
];

self.addEventListener('install', event => {
    event.waitUntil(caches.open(CACHE).then(c => c.addAll(DATEIEN)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', event => {
    event.waitUntil(
        caches.keys()
            .then(keys => Promise.all(keys.filter(k => k !== CACHE).map(k => caches.delete(k))))
            .then(() => self.clients.claim()));
});

self.addEventListener('fetch', event => {
    const url = new URL(event.request.url);
    // API-Aufrufe nie aus dem Cache beantworten
    if (event.request.method !== 'GET' || url.origin !== location.origin || url.pathname.startsWith('/api/')) return;
    if (!DATEIEN.includes(url.pathname)) return;

    // Erst Netz (neueste Version). Ohne Netz oder bei schwachem Netz (> 3 s) aus dem Cache.
    event.respondWith((async () => {
        const ausCache = await caches.match(url.pathname);
        const ausNetz = fetch(event.request).then(antwort => {
            if (antwort.ok) {
                const kopie = antwort.clone();
                caches.open(CACHE).then(c => c.put(url.pathname, kopie));
            }
            return antwort;
        });
        if (!ausCache) return ausNetz;
        const zeitUm = new Promise(resolve => setTimeout(() => resolve(ausCache), 3000));
        return Promise.race([ausNetz.catch(() => ausCache), zeitUm]);
    })());
});
