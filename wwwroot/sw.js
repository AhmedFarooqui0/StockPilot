/* StockPilot service worker.
   - App files (css/js/icons) are cached so the app opens with no internet.
   - Main pages are network-first, with the last copy as the offline fallback.
   - /api/* is never cached. Offline bills are handled by offline.js, not here. */
const STATIC = 'sp-static-v1';
const PAGES = 'sp-pages-v1';
const SHELL = [
  '/offline.html', '/css/site.css', '/js/offline.js', '/js/pos.js',
  '/manifest.webmanifest', '/icons/icon.svg', '/icons/icon-192.png', '/icons/icon-512.png',
];
const CACHEABLE_PAGES = /^\/(billing|sales|products|dashboard)?\/?$/i;

self.addEventListener('install', (e) => {
  e.waitUntil(caches.open(STATIC).then((c) => c.addAll(SHELL)).then(() => self.skipWaiting()));
});

self.addEventListener('activate', (e) => {
  e.waitUntil(
    caches.keys()
      .then((keys) => Promise.all(keys.filter((k) => k !== STATIC && k !== PAGES).map((k) => caches.delete(k))))
      .then(() => self.clients.claim())
  );
});

self.addEventListener('fetch', (e) => {
  const req = e.request;
  if (req.method !== 'GET') return;
  const url = new URL(req.url);
  if (url.origin !== location.origin || url.pathname.startsWith('/api/')) return;

  if (req.mode === 'navigate') {
    e.respondWith(pageFetch(req, url));
  } else if (/^\/(css|js|icons)\//.test(url.pathname) || url.pathname.endsWith('.webmanifest')) {
    e.respondWith(staticFetch(req));
  }
});

async function pageFetch(req, url) {
  try {
    const res = await fetch(req);
    if (res.ok && !res.redirected && CACHEABLE_PAGES.test(url.pathname)) {
      const copy = res.clone();
      caches.open(PAGES).then((c) => c.put(req, copy));
    }
    return res;
  } catch (_) {
    return (await caches.match(req, { ignoreSearch: true })) || (await caches.match('/offline.html'));
  }
}

async function staticFetch(req) {
  const cache = await caches.open(STATIC);
  const hit = (await cache.match(req)) || (await cache.match(req, { ignoreSearch: true }));
  const fresh = fetch(req)
    .then((res) => { if (res.ok) cache.put(req, res.clone()); return res; })
    .catch(() => hit);
  return hit || fresh;
}
