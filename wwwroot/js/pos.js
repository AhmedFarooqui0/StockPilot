/* Billing screen. Works from the local product & customer cache, so it keeps working offline. */
(function () {
    const $ = (id) => document.getElementById(id);
    const nf = new Intl.NumberFormat('en-IN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    const money = (v) => '₹' + nf.format(v);
    const el = (tag, cls, text) => {
        const e = document.createElement(tag);
        if (cls) e.className = cls;
        if (text !== undefined) e.textContent = text;
        return e;
    };

    let products = [];
    let customers = [];
    const cart = new Map();

    function renderCustomers() {
        const sel = $('custSel');
        const prev = sel.value;
        sel.replaceChildren(el('option', '', '-- Walk-in customer --'));
        sel.options[0].value = '';
        customers.forEach((c) => {
            const opt = el('option', '', `${c.name}${c.phone ? ' (' + c.phone + ')' : ''}${c.balance > 0 ? ' — Due ₹' + nf.format(c.balance) : ''}`);
            opt.value = String(c.id);
            sel.appendChild(opt);
        });
        sel.value = prev;
        syncCustUI();
    }

    function syncCustUI() {
        const isWalkIn = !$('custSel').value;
        $('walkinBox').style.display = isWalkIn ? 'block' : 'none';
    }

    function matches() {
        const t = $('q').value.trim().toLowerCase();
        if (!t) return products.slice(0, 60);
        return products
            .filter(
                (p) =>
                    p.name.toLowerCase().includes(t) ||
                    (p.sku || '').toLowerCase().includes(t) ||
                    (p.barcode || '') === $('q').value.trim()
            )
            .slice(0, 60);
    }

    function renderList() {
        const box = $('plist');
        box.replaceChildren();
        const rows = matches();
        if (!rows.length) {
            box.appendChild(el('p', 'empty', products.length ? 'No product matches. Check the spelling or barcode.' : 'No products to show yet.'));
            return;
        }
        rows.forEach((p) => {
            const b = el('button', 'prow');
            b.type = 'button';
            const left = el('div');
            left.appendChild(el('b', '', p.name));
            left.appendChild(el('small', '', (p.sku || 'No SKU') + ', ' + p.stock + ' ' + p.unit + ' in stock'));
            b.appendChild(left);
            b.appendChild(el('span', 'pr', money(p.price)));
            b.addEventListener('click', () => add(p));
            box.appendChild(b);
        });
    }

    function add(p) {
        const line = cart.get(p.id);
        if (line) line.qty++;
        else cart.set(p.id, { p, qty: 1 });
        renderCart();
    }

    function renderCart() {
        const box = $('cart');
        box.replaceChildren();
        if (!cart.size) box.appendChild(el('p', 'empty', 'Pick a product on the left to start a bill.'));

        cart.forEach((line, id) => {
            const row = el('div', 'crow');
            row.appendChild(el('div', 'nm', line.p.name));

            const q = el('div', 'qty');
            const minus = el('button', '', '−'); minus.type = 'button';
            const plus = el('button', '', '+'); plus.type = 'button';
            minus.onclick = () => { if (--line.qty <= 0) cart.delete(id); renderCart(); };
            plus.onclick = () => { line.qty++; renderCart(); };
            q.append(minus, el('span', '', String(line.qty)), plus);
            row.appendChild(q);

            row.appendChild(el('div', 'lt', money(line.qty * line.p.price)));
            const x = el('button', 'x', '×'); x.type = 'button';
            x.onclick = () => { cart.delete(id); renderCart(); };
            row.appendChild(x);
            row.style.gridTemplateColumns = '1fr auto auto auto';
            box.appendChild(row);
        });
        totals();
    }

    function totals() {
        let gross = 0, tax = 0, items = 0;
        cart.forEach((l) => {
            const amt = l.qty * l.p.price;
            gross += amt;
            tax += (amt * l.p.gst) / (100 + l.p.gst);
            items += l.qty;
        });
        const disc = Math.min(Math.max(parseFloat($('disc').value) || 0, 0), gross);
        const total = gross - disc;
        const taxAfter = gross ? tax * (total / gross) : 0;
        $('sItems').textContent = items;
        $('sGross').textContent = money(gross);
        $('sTax').textContent = money(taxAfter);
        $('sTotal').textContent = money(total);
        return { gross, disc, total };
    }

    function reset() {
        cart.clear();
        $('disc').value = 0;
        $('cust').value = '';
        $('custSel').value = '';
        $('mode').value = 'Cash';
        $('q').value = '';
        syncCustUI();
        renderCart();
        renderList();
        $('q').focus();
    }

    async function complete() {
        if (!cart.size) return SP.toast('Add at least one product to the bill.', 'warn');
        const mode = $('mode').value;
        const custIdStr = $('custSel').value;
        const custId = custIdStr ? parseInt(custIdStr, 10) : null;

        if (mode === 'Credit' && !custId) {
            $('custSel').focus();
            return SP.toast('Select a Khata customer for Credit (Udhaar) payment.', 'warn');
        }

        const btn = $('done');
        btn.disabled = true;
        const selectedCust = custId ? customers.find((c) => c.id === custId) : null;
        const sale = {
            clientId: SP.newId(),
            createdAtUtc: new Date().toISOString(),
            paymentMode: mode,
            customerId: custId,
            customerName: selectedCust ? selectedCust.name : ($('cust').value.trim() || null),
            discount: totals().disc,
            items: [...cart.values()].map((l) => ({ productId: l.p.id, qty: l.qty, unitPrice: l.p.price })),
        };

        try {
            const r = await SP.submitSale(sale);
            if (r.mode === 'online') {
                SP.toast('Bill ' + r.invoiceNo + ' saved.', 'ok', '/Sales/Details/' + r.saleId, 'View invoice');
                products = await SP.loadProducts();
                customers = await SP.loadCustomers();
                renderCustomers();
                reset();
            } else if (r.mode === 'offline') {
                cart.forEach((l) => { const p = products.find((x) => x.id === l.p.id); if (p) p.stock -= l.qty; });
                await SP.saveProducts(products);
                SP.toast('No connection. Bill saved on this device and will sync automatically.', 'warn');
                reset();
            } else {
                SP.toast(r.error, 'warn');
            }
        } finally {
            btn.disabled = false;
        }
    }

    $('custSel').addEventListener('change', syncCustUI);
    $('q').addEventListener('input', renderList);
    $('q').addEventListener('keydown', (e) => {
        if (e.key !== 'Enter') return;
        e.preventDefault();
        const code = $('q').value.trim();
        const exact = products.find((p) => p.barcode === code || (p.sku || '').toLowerCase() === code.toLowerCase());
        const pick = exact || matches()[0];
        if (pick) { add(pick); $('q').value = ''; renderList(); }
    });
    $('disc').addEventListener('input', totals);
    $('clear').addEventListener('click', reset);
    $('done').addEventListener('click', complete);
    document.addEventListener('keydown', (e) => { if (e.key === 'F9') { e.preventDefault(); complete(); } });

    (async function init() {
        [products, customers] = await Promise.all([SP.loadProducts(), SP.loadCustomers()]);
        renderCustomers();
        renderList();
        renderCart();
    })();
})();