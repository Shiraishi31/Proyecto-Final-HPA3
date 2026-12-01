/* Sistema Financiero - interacciones de la interfaz (JavaScript sin dependencias) */
(function () {
  'use strict';

  const $ = (sel, ctx = document) => ctx.querySelector(sel);
  const $$ = (sel, ctx = document) => Array.from(ctx.querySelectorAll(sel));

  // ---------- Menú en pantallas pequeñas ----------
  $$('[data-alternar-menu]').forEach((btn) =>
    btn.addEventListener('click', () => $('#menu-principal')?.classList.toggle('abierta'))
  );

  // ---------- Cerrar alertas ----------
  $$('[data-cerrar-alerta]').forEach((btn) =>
    btn.addEventListener('click', () => btn.closest('.alerta')?.remove())
  );

  // ---------- Confirmación antes de acciones delicadas ----------
  $$('form[data-confirmar]').forEach((form) =>
    form.addEventListener('submit', (ev) => {
      if (!window.confirm(form.dataset.confirmar)) ev.preventDefault();
    })
  );

  // ---------- Pestañas ----------
  $$('[data-pestanas]').forEach((contenedor) => {
    const botones = $$('[data-pestana]', contenedor);
    const activar = (nombre) => {
      botones.forEach((b) => b.classList.toggle('activa', b.dataset.pestana === nombre));
      $$('[data-panel]', contenedor).forEach((p) => p.classList.toggle('activo', p.dataset.panel === nombre));
      try { sessionStorage.setItem('pestana-informes', nombre); } catch (e) { /* sin almacenamiento */ }
    };
    botones.forEach((b) => b.addEventListener('click', () => activar(b.dataset.pestana)));
    let guardada = null;
    try { guardada = sessionStorage.getItem('pestana-informes'); } catch (e) { /* sin almacenamiento */ }
    if (guardada && botones.some((b) => b.dataset.pestana === guardada)) activar(guardada);
  });

  // ---------- Matriz de permisos de roles ----------
  const matriz = $('[data-matriz-permisos]');
  if (matriz) {
    matriz.addEventListener('change', (ev) => {
      const casilla = ev.target;
      if (casilla.type !== 'checkbox') return;
      const fila = casilla.closest('tr');
      const ver = $('[data-accion="ver"]', fila);
      if (casilla.dataset.accion !== 'ver' && casilla.checked) ver.checked = true;
      if (casilla.dataset.accion === 'ver' && !casilla.checked) {
        $$('input[type="checkbox"]', fila).forEach((c) => { c.checked = false; });
      }
    });
    $$('[data-marcar-todo]').forEach((btn) =>
      btn.addEventListener('click', () => {
        const valor = btn.dataset.marcarTodo === '1';
        $$('input[type="checkbox"]:not(:disabled)', matriz).forEach((c) => { c.checked = valor; });
      })
    );
  }

  // ---------- Código de cuenta: detecta la clase y sugiere la naturaleza ----------
  const codigo = $('[data-codigo-cuenta]');
  if (codigo) {
    const nombres = { 1: 'Activo', 2: 'Pasivo', 3: 'Patrimonio', 4: 'Ingresos', 5: 'Costos', 6: 'Gastos de operación', 7: 'Otros ingresos y gastos' };
    const naturalezas = JSON.parse(codigo.dataset.naturalezas || '{}');
    const ayuda = $('[data-clase-detectada]');
    const naturaleza = $('#naturaleza');
    const actualizar = (sugerir) => {
      codigo.value = codigo.value.replace(/\D/g, '');
      const clase = codigo.value.charAt(0);
      if (nombres[clase]) {
        ayuda.textContent = 'Clase ' + clase + ' · ' + nombres[clase] + (Number(clase) <= 3 ? ' (Balance General)' : ' (Estado de Resultados)');
        if (sugerir && naturalezas[clase] && naturaleza) naturaleza.value = naturalezas[clase];
      } else {
        ayuda.textContent = codigo.value ? 'El código debe empezar con un dígito del 1 al 7.' : 'Ej.: 1101 → clase 1 (Activo)';
      }
    };
    codigo.addEventListener('input', () => actualizar(true));
    actualizar(false);
  }

  // ---------- Formulario de asiento: líneas dinámicas y cuadre en vivo ----------
  const formAsiento = $('[data-formulario-asiento]');
  if (formAsiento) {
    const cuerpo = $('[data-lineas]', formAsiento);
    const plantilla = $('[data-plantilla-linea]', formAsiento);
    let indice = $$('[data-linea]', cuerpo).length;

    const aCentavos = (texto) => {
      const limpio = String(texto || '').replace(/[^0-9.]/g, '');
      if (!limpio) return 0;
      const n = Number(limpio);
      return Number.isFinite(n) ? Math.round(n * 100) : 0;
    };
    const formato = (c) => (c / 100).toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 });

    const recalcular = () => {
      let debe = 0;
      let haber = 0;
      $$('[data-debe]', cuerpo).forEach((i) => { debe += aCentavos(i.value); });
      $$('[data-haber]', cuerpo).forEach((i) => { haber += aCentavos(i.value); });
      const diferencia = Math.abs(debe - haber);
      $('[data-total-debe]', formAsiento).textContent = formato(debe);
      $('[data-total-haber]', formAsiento).textContent = formato(haber);
      $('[data-diferencia]', formAsiento).textContent = formato(diferencia);
      const indicador = $('[data-indicador]', formAsiento);
      const cuadra = debe > 0 && diferencia === 0;
      indicador.textContent = cuadra ? '✔ Cuadra' : 'No cuadra';
      indicador.classList.toggle('si', cuadra);
      indicador.classList.toggle('no', !cuadra);
    };

    cuerpo.addEventListener('input', (ev) => {
      const fila = ev.target.closest('[data-linea]');
      // Una línea va al debe o al haber, no a ambos
      if (ev.target.matches('[data-debe]') && ev.target.value) $('[data-haber]', fila).value = '';
      if (ev.target.matches('[data-haber]') && ev.target.value) $('[data-debe]', fila).value = '';
      recalcular();
    });

    cuerpo.addEventListener('click', (ev) => {
      const boton = ev.target.closest('[data-quitar-linea]');
      if (!boton) return;
      if ($$('[data-linea]', cuerpo).length <= 2) {
        $$('input, select', boton.closest('[data-linea]')).forEach((c) => { c.value = ''; });
      } else {
        boton.closest('[data-linea]').remove();
      }
      recalcular();
    });

    $('[data-agregar-linea]', formAsiento).addEventListener('click', () => {
      const html = plantilla.innerHTML.replace(/__i__/g, String(indice++));
      cuerpo.insertAdjacentHTML('beforeend', html);
      $$('select', cuerpo).pop()?.focus();
    });

    recalcular();
  }
})();
