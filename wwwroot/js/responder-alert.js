// New-assignment alert for the responder pages.

// a modal opens with the location, type and details.
// "View ticket" and "Dismiss" both mark it as seen.
(function () {
    var cfgEl = document.getElementById('alert-config');
    var modal = document.getElementById('alert-modal');
    var tokenEl = document.querySelector('#alert-token input[name="__RequestVerificationToken"]');
    if (!cfgEl || !modal || !tokenEl) return;

    var cfg = cfgEl.dataset;
    var els = {
        more: document.getElementById('alert-more'),
        type: document.getElementById('alert-type'),
        code: document.getElementById('alert-code'),
        location: document.getElementById('alert-location'),
        reporter: document.getElementById('alert-reporter'),
        desc: document.getElementById('alert-desc'),
        view: document.getElementById('alert-view'),
        dismiss: document.getElementById('alert-dismiss')
    };

    var queue = [];
    var current = null;
    var closing = false;

    function show(item) {
        current = item;

        // textContent only (never innerHTML): report text comes from the public
        els.type.textContent = item.emergencyType;
        els.code.textContent = item.referenceCode;
        els.location.textContent = item.location;
        els.reporter.textContent = (item.reporterName || 'Name not given') +
            (item.contactNumber ? ' · ' + item.contactNumber : '');
        els.desc.textContent = item.description;

        if (queue.length > 0) {
            els.more.textContent = '+' + queue.length + ' more waiting';
            els.more.hidden = false;
        } else {
            els.more.hidden = true;
        }

        modal.hidden = false;
        els.view.focus();
        if (navigator.vibrate) navigator.vibrate([200, 100, 200]);
    }

    function acknowledge(id) {
        var body = new URLSearchParams();
        body.append('__RequestVerificationToken', tokenEl.value);
        return fetch(cfg.ackUrl + '/' + id, { method: 'POST', credentials: 'same-origin', body: body })
            .catch(function () { /* if this fails the alert simply shows again on the next poll */ });
    }

    function onList() {
        return location.pathname.toLowerCase() === cfg.listUrl.toLowerCase();
    }

    async function dismiss() {
        if (!current || closing) return;
        closing = true;
        var id = current.id;
        await acknowledge(id);
        closing = false;
        current = null;

        if (queue.length > 0) {
            show(queue.shift());
        } else {
            modal.hidden = true;
            if (onList()) location.reload(); 
        }
    }

    async function view() {
        if (!current || closing) return;
        closing = true;
        var id = current.id;
        await acknowledge(id);
        location.href = cfg.viewUrl + '/' + id;
    }

    async function poll() {
        if (current || closing) return;
        try {
            var r = await fetch(cfg.pollUrl, { credentials: 'same-origin', headers: { 'Accept': 'application/json' } });
            if (r.redirected) { location.reload(); return; } // session expired
            if (!r.ok) return;
            var list = await r.json();
            if (list.length > 0) {
                queue = list;
                show(queue.shift());
            }
        } catch (e) { /* offline: try again next time */ }
    }

    els.view.addEventListener('click', view);
    els.dismiss.addEventListener('click', dismiss);
    document.addEventListener('keydown', function (e) {
        if (e.key === 'Escape' && !modal.hidden) dismiss();
    });

    poll();
    setInterval(poll, 5000);
})();