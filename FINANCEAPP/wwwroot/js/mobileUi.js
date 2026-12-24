// Vistas del móvil (SPEC-27-01, RF-9 a RF-15). Todo actúa solo dentro de .platform-android (Android o «Ver como móvil»):
// en el PC estos manejadores no hacen nada. Sin librerías ni cálculos de dinero: solo presentación.
window.mobileUi = (function () {
    'use strict';

    const isMobile = (el) => !!(el && el.closest && el.closest('.platform-android'));
    const tabMemory = {};

    // ---------------------------------------------------------------- Filas compactas (RF-9)
    // Tocar una fila de una tabla .mobile-rows la abre o la cierra; solo una abierta por tabla. Las tablas .m-inline
    // (uno o dos botones en la propia fila) no se abren. Si la fila tiene un botón [data-m-expand] (el que enseña sus
    // movimientos), se pulsa a la vez para que el detalle se abra y se cierre con la fila.
    const setOpen = (tr, open) => {
        tr.classList.toggle('is-open', open);
        const expand = tr.querySelector('[data-m-expand]');
        if (!expand) return;
        const current = expand.hasAttribute('aria-expanded') ? expand.getAttribute('aria-expanded') === 'true' : !!tr._mExpanded;
        tr._mExpanded = open;
        if (current !== open) expand.click();
    };
    document.addEventListener('click', (e) => {
        const tr = e.target.closest && e.target.closest('table.mobile-rows > tbody > tr');
        if (!tr || !isMobile(tr) || tr.closest('table.m-inline')) return;
        if (e.target.closest('a, button, input, select, textarea, label, .breakdown-name, [data-m-noopen]')) return;
        if (tr.querySelector(':scope > td[colspan]')) return;
        const open = !tr.classList.contains('is-open');
        tr.parentElement.querySelectorAll(':scope > tr.is-open').forEach((x) => { if (x !== tr) setOpen(x, false); });
        setOpen(tr, open);
    });

    // ---------------------------------------------------------------- Apartados plegables (RF-14)
    document.addEventListener('click', (e) => {
        const head = e.target.closest && e.target.closest('[data-m-collapsible] > .card-header, [data-m-collapsible] > .card-body > :first-child');
        if (!head || !isMobile(head)) return;
        if (e.target.closest('a, button, input, select, textarea, label')) return;
        const card = head.closest('[data-m-collapsible]');
        const open = card.classList.contains('m-open') || (card.hasAttribute('data-m-open') && !card.classList.contains('m-closed'));
        card.classList.toggle('m-open', !open);
        card.classList.toggle('m-closed', open);
    });

    // ---------------------------------------------------------------- Mantener pulsado = nombre del botón (RF-13)
    let pressTimer = null;
    let pressFired = false;
    const toast = (text) => {
        if (!text) return;
        let box = document.querySelector('.m-toast');
        if (!box) {
            box = document.createElement('div');
            box.className = 'm-toast';
            box.setAttribute('role', 'status');
            document.body.appendChild(box);
        }
        box.textContent = text;
        box.classList.add('is-visible');
        clearTimeout(box._hide);
        box._hide = setTimeout(() => box.classList.remove('is-visible'), 1600);
    };
    document.addEventListener('touchstart', (e) => {
        const el = e.target.closest && e.target.closest('button[title], a[title], .btn[title]');
        pressFired = false;
        if (!el || !isMobile(el)) return;
        clearTimeout(pressTimer);
        pressTimer = setTimeout(() => { pressFired = true; toast(el.getAttribute('title')); }, 500);
    }, { passive: true });
    ['touchend', 'touchmove', 'touchcancel'].forEach((type) =>
        document.addEventListener(type, () => clearTimeout(pressTimer), { passive: true }));
    // Tras mantener pulsado no se ejecuta el botón: solo se ha querido ver su nombre
    window.addEventListener('click', (e) => {
        if (pressFired) {
            pressFired = false;
            e.preventDefault();
            e.stopImmediatePropagation();
        }
    }, true);
    document.addEventListener('contextmenu', (e) => {
        if (isMobile(e.target) && e.target.closest('[title]')) e.preventDefault();
    });

    // ---------------------------------------------------------------- Pestañas (RF-11)
    function initTabs(root, dotnet) {
        if (!root || root._mobileTabs) return;
        root._mobileTabs = true;
        const bar = root.querySelector(':scope > .m-tabs-bar');
        const track = root.querySelector(':scope > .m-tabs-track');
        const key = root.dataset.key || '';
        // En el orden del móvil (data-order), que puede no ser el del PC
        const panels = () => Array.from(track.children)
            .filter((el) => el.classList.contains('m-tab'))
            .map((el, i) => ({ el, i, order: Number(el.dataset.order || 0) }))
            .sort((a, b) => a.order - b.order || a.i - b.i)
            .map((x) => x.el);
        // En el PC (RF-20) las pestañas no se deslizan: se enseña un bloque y los demás se ocultan sin perder su ancho
        const pcMode = () => root.classList.contains('pc-tabs') && !isMobile(root);
        const active = () => pcMode() ? (root._pcIndex || 0) : Math.round(track.scrollLeft / (track.clientWidth || 1));
        const isSwiping = () => getComputedStyle(track).display === 'flex';

        const sync = () => {
            const list = panels();
            const index = Math.min(active(), Math.max(list.length - 1, 0));
            Array.from(bar.children).forEach((b, i) => {
                b.classList.toggle('active', i === index);
                b.setAttribute('aria-selected', i === index ? 'true' : 'false');
            });
            if (key) tabMemory[key] = index;
            if (dotnet && root._lastIndex !== index) {
                root._lastIndex = index;
                dotnet.invokeMethodAsync('TabChanged', index).catch(() => { });
            }
            // La pista mide lo que la pestaña visible, no lo que la más alta
            track.style.height = isSwiping() && list[index] ? list[index].offsetHeight + 'px' : '';
        };

        const showPc = (index) => {
            const list = panels();
            root._pcIndex = Math.min(Math.max(index, 0), Math.max(list.length - 1, 0));
            list.forEach((p, i) => p.classList.toggle('pc-active', i === root._pcIndex));
            sync();
            // Los gráficos del bloque recién visible recalculan su tamaño
            requestAnimationFrame(() => window.dispatchEvent(new Event('resize')));
        };

        const go = (index, smooth) => {
            if (pcMode()) { showPc(index); return; }
            track.scrollTo({ left: index * track.clientWidth, behavior: smooth ? 'smooth' : 'auto' });
            if (!smooth) sync();
        };

        const build = () => {
            const list = panels();
            bar.textContent = '';
            list.forEach((panel, i) => {
                const button = document.createElement('button');
                button.type = 'button';
                button.className = 'm-tabs-btn';
                button.setAttribute('role', 'tab');
                button.textContent = panel.dataset.title || ('Bloque ' + (i + 1));
                button.addEventListener('click', () => go(i, true));
                bar.appendChild(button);
            });
            root.classList.toggle('m-tabs--single', list.length < 2);
            if (pcMode()) showPc(root._pcIndex !== undefined ? root._pcIndex : (key && tabMemory[key]) || 0);
            else sync();
        };

        let frame = 0;
        track.addEventListener('scroll', () => {
            cancelAnimationFrame(frame);
            frame = requestAnimationFrame(sync);
        }, { passive: true });

        const resize = new ResizeObserver(() => {
            cancelAnimationFrame(frame);
            frame = requestAnimationFrame(sync);
        });
        const watch = () => panels().forEach((p) => resize.observe(p));
        resize.observe(track);
        watch();

        new MutationObserver(() => { build(); watch(); }).observe(track, { childList: true });

        build();
        if (key && tabMemory[key]) requestAnimationFrame(() => go(tabMemory[key], false));
    }

    // ---------------------------------------------------------------- Atrás y menú (RF-12)
    function back() {
        const state = history.state;
        const index = state && typeof state._index === 'number' ? state._index : null;
        const canGoBack = index === null ? history.length > 1 : index > 0;
        if (canGoBack) {
            history.back();
        } else if (window.Blazor && window.Blazor.navigateTo) {
            window.Blazor.navigateTo('/');
        }
    }

    // Menú «Capas» del gráfico en el PC (RF-19): se cierra al hacer clic fuera
    document.addEventListener('click', (e) => {
        if (isMobile(e.target) || !e.target.closest) return;
        if (e.target.closest('.chart-layers, .chart-layers-toggle')) return;
        document.querySelectorAll('.chart-layers.m-open').forEach((m) => m.classList.remove('m-open'));
    });

    // Alt+← en el PC (RF-18, cambio 24/12/2026): como el botón «Atrás»
    document.addEventListener('keydown', (e) => {
        if (e.altKey && !e.ctrlKey && !e.shiftKey && e.key === 'ArrowLeft') {
            e.preventDefault();
            back();
        }
    });

    function toggleMenu() {
        const toggler = document.querySelector('.navbar-toggler');
        if (toggler) {
            toggler.click();
            window.scrollTo({ top: 0 });
        }
    }

    return { initTabs, back, toggleMenu };
})();
