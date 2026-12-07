/* StockPilot offline layer. */
(function () {
    const SP = (window.SP = {});

    /* ---------- IndexedDB helpers ---------- */
    let dbp;
    const open = () =>
        dbp ||
        (dbp = new Promise((res, rej) => {
            const r = indexedDB.open('stockpilot', 2);
            r.onupgradeneeded = () => {
                const d = r.result;
                if (!d.objectStoreNames.contains('products')) d.createObjectStore('products', { keyPath: 'id' });
                if (!d.objectStoreNames.contains('outbox')) d.createObjectStore('outbox', { keyPath: 'clientId' });
                if (!d.objectStoreNames.contains('customers')) d.createObjectStore('customers', { keyPath: 'id' });
            };
            r.onsuccess = () => res(r.result);
            r.onerror = () => rej(r.error);
        }));

    async function tx(store, mode, fn) {
        const d = await open();
        return new Promise((res, rej) => {
            const t = d.transaction(store, mode);
            const out = fn(t.objectStore(store));
            t.oncomplete = () => res(out && out.result !== undefined ? out.result : undefined);
            t.onerror = () => rej(t.error);
            t.onabort = () => rej(t.error);
        });
    }
    const all = (s) => tx(s, 'readonly', (st) => st.getAll());
    const put = (s, v) => tx(s, 'readwrite', (st) => st.put(v));
    const del = (s, k) => tx(s, 'readwrite', (st) => st.delete(k));
    const replaceAll = (s, list) =>
        tx(s, 'readwrite', (st) => {
            st.clear();
            list.forEach((v) => st.put(v));
        });

    /* ---------- Network helpers ---------- */
    const tfetch = (url, opts = {}) =>
        fetch(url, {
            credentials: 'same-origin',
            signal: AbortSignal.timeout ? AbortSignal.timeout(8000) : undefined,
            ...opts,
        });

    const authError = () => Object.assign(new Error('auth'), { auth: true });

    async function postSales(list) {
        const t = await tfetch('/api/sync/token');
        if (t.status === 401) throw authError();
        if (!t.ok) throw new Error('token');
        const { token } = await t.json();
        const r = await tfetch('/api/sync/sales', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json', 'X-CSRF-TOKEN': token },
            body: JSON.stringify(list),
        });
        if (r.status === 401) throw authError();
        if (!r.ok) throw new Error('http ' + r.status);
        return (await r.json()).results;
    }

    /* ---------- UI helpers ---------- */
    SP.toast = function (msg, kind, href, linkText) {
        const t = document.getElementById('toast');
        if (!t) return;
        t.textContent = msg;
        t.dataset.kind = kind || '';
        if (href) {
            const a = document.createElement('a');
            a.href = href;
            a.textContent = linkText || 'Open';
            t.appendChild(a);
        }
        t.classList.add('show');
        clearTimeout(SP._t);
        SP._t = setTimeout(() => t.classList.remove('show'), 5000);
    };

    SP.refreshStatus = async function () {
        const el = document.getElementById('net');
        if (!el) return;
        let items = [];
        try { items = await all('outbox'); } catch (e) { }
        const pending = items.filter((x) => !x.rejected).length;
        const bad = items.length - pending;
        const online = navigator.onLine;
        el.dataset.state = online ? 'online' : 'offline';
        el.querySelector('.txt').textContent =
            (online ? 'Online' : 'Offline') +
            (pending ? `, ${pending} to sync` : '') +
            (bad ? `, ${bad} need review` : '');
    };

    /* ---------- Products & Customers (cached for offline billing) ---------- */
    SP.loadProducts = async function () {
        try {
            const r = await tfetch('/api/sync/products');
            if (!r.ok) throw new Error('http ' + r.status);
            const list = await r.json();
            await replaceAll('products', list);
            return list;
        } catch (e) {
            const list = await all('products');
            if (!list.length) SP.toast('No offline data yet. Open Billing once while online.', 'warn');
            return list.sort((a, b) => a.name.localeCompare(b.name));
        }
    };
    SP.saveProducts = (list) => replaceAll('products', list);

    SP.loadCustomers = async function () {
        try {
            const r = await tfetch('/api/sync/customers');
            if (!r.ok) throw new Error('http ' + r.status);
            const list = await r.json();
            await replaceAll('customers', list);
            return list;
        } catch (e) {
            const list = await all('customers');
            return list.sort((a, b) => a.name.localeCompare(b.name));
        }
    };

    /* ---------- Bills ---------- */
    SP.newId = () =>
        crypto.randomUUID
            ? crypto.randomUUID()
            : 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
                const r = (Math.random() * 16) | 0;
                return (c === 'x' ? r : (r & 3) | 8).toString(16);
            });

    SP.submitSale = async function (sale) {
        if (navigator.onLine) {
            try {
                const [r] = await postSales([{ ...sale, offline: false }]);
                if (r.status === 'ok' || r.status === 'duplicate')
                    return { mode: 'online', invoiceNo: r.invoiceNo, saleId: r.saleId };
                return { mode: 'rejected', error: r.error || 'The server rejected this bill.' };
            } catch (e) { }
        }
        await put('outbox', { ...sale, offline: true, queuedAt: Date.now() });
        await SP.refreshStatus();
        return { mode: 'offline' };
    };

    let flushing = false;
    SP.flush = async function () {
        if (flushing || !navigator.onLine) return;
        flushing = true;
        try {
            const items = (await all('outbox')).filter((x) => !x.rejected);
            if (!items.length) return;
            const payload = items.map(({ queuedAt, rejected, ...s }) => s);
            const results = await postSales(payload);
            let done = 0;
            for (const r of results) {
                if (r.status === 'ok' || r.status === 'duplicate') {
                    await del('outbox', r.clientId);
                    done++;
                } else {
                    const it = items.find((i) => i.clientId === r.clientId);
                    if (it) await put('outbox', { ...it, rejected: r.error || 'Rejected' });
                }
            }
            if (done) SP.toast(`${done} offline ${done > 1 ? 'bills' : 'bill'} synced`, 'ok');
        } catch (e) {
            if (e.auth) SP.toast('Sign in again to sync your offline bills.', 'warn');
        } finally {
            flushing = false;
            await SP.refreshStatus();
        }
    };

    SP.onLogout = function () {
        if (window.caches) caches.delete('sp-pages-v1');
    };

    window.addEventListener('online', () => { SP.refreshStatus(); SP.flush(); });
    window.addEventListener('offline', () => SP.refreshStatus());
    setInterval(SP.flush, 30000);
    SP.refreshStatus();
    SP.flush();

    if ('serviceWorker' in navigator)
        window.addEventListener('load', () => navigator.serviceWorker.register('/sw.js').catch(() => { }));
})();