/**
 * renderer.js  –  [DEV 3]
 * Renderizado ultrarrápido de la grilla usando ImageData.
 * Evita fillRect() por celda (demasiado lento para 1M celdas).
 * Usa ImageData + Uint32Array para escribir 4 bytes (RGBA) por celda en un loop.
 *
 * Performance target: < 16 ms por frame en Chrome/Firefox.
 */

// ── Paleta de colores (RGBA en little-endian = ABGR en memoria) ────────────
const PALETTE = (() => {
  // Susceptible = azul #3498db → R=52  G=152 B=219 A=255
  // Infected    = rojo #e74c3c → R=231 G=76  B=60  A=255
  // Removed     = verde#2ecc71 → R=46  G=204 B=113 A=255
  const colors = [
    [52,  152, 219, 255],  // 0: Susceptible
    [231, 76,  60,  255],  // 1: Infected
    [46,  204, 113, 255],  // 2: Removed
  ];
  // Pre-codificar como Uint32 ABGR para escritura de 4 bytes en un acceso
  return colors.map(([r, g, b, a]) => (a << 24) | (b << 16) | (g << 8) | r);
})();

// ── Estado del renderer ───────────────────────────────────────────────────
let _curves    = null;
let _timings   = null;
let _currentDay = 0;
let _totalDays = 365;
let _playing   = false;
let _playTimer = null;
let _navToken  = 0;

const canvasSeq   = document.getElementById('canvasSeq');
const canvasPar   = document.getElementById('canvasPar');
const ctxSeq      = canvasSeq.getContext('2d');
const ctxPar      = canvasPar.getContext('2d');
const canvasChart = document.getElementById('canvasChart');
const ctxChart    = canvasChart.getContext('2d');
const daySlider   = document.getElementById('daySlider');
const dayLabel    = document.getElementById('dayLabel');
const statsSeq    = document.getElementById('statsSeq');
const statsPar    = document.getElementById('statsPar');
const timingsBody = document.getElementById('timingsBody');

// ── Render de grilla con ImageData ───────────────────────────────────────

/**
 * Renderiza un snapshot en el canvas dado.
 * @param {CanvasRenderingContext2D} ctx
 * @param {{ width, height, states: Uint8Array }} snapshot
 *
 * TODO (Dev 3):
 * Para grillas muy grandes considerar OffscreenCanvas + Worker para no bloquear UI.
 */
function renderGrid(ctx, { width, height, states }) {
  if (!ctx || !width || !height || !states) return;

  const imageData = ctx.createImageData(width, height);
  const pixels    = new Uint32Array(imageData.data.buffer);

  for (let i = 0; i < states.length; i++) {
    pixels[i] = PALETTE[states[i]] ?? PALETTE[0];
  }

  // Dibujar el snapshot escalado y centrado para que ocupe todo el canvas visible.
  const offscreen = document.createElement('canvas');
  offscreen.width = width;
  offscreen.height = height;
  const offCtx = offscreen.getContext('2d');
  offCtx.putImageData(imageData, 0, 0);

  const destW = ctx.canvas.width;
  const destH = ctx.canvas.height;
  const scale = Math.min(destW / width, destH / height);
  const drawW = Math.floor(width * scale);
  const drawH = Math.floor(height * scale);
  const offsetX = Math.floor((destW - drawW) / 2);
  const offsetY = Math.floor((destH - drawH) / 2);

  ctx.clearRect(0, 0, destW, destH);
  ctx.imageSmoothingEnabled = false;
  ctx.drawImage(offscreen, 0, 0, width, height, offsetX, offsetY, drawW, drawH);
}

/**
 * Actualiza los paneles de estadísticas bajo cada canvas.
 */
function updateStats(element, curveRow) {
  if (!curveRow) return;
  element.textContent =
    `S: ${curveRow.Susceptible.toLocaleString()}  ` +
    `I: ${curveRow.Infected.toLocaleString()}  ` +
    `R: ${curveRow.Removed.toLocaleString()}`;
}

// ── Gráfico de curvas ────────────────────────────────────────────────────

/**
 * Dibuja las curvas SIR de ambas simulaciones en canvasChart.
 * TODO (Dev 3):
 * - Dibujar tres líneas (S/I/R) para sequential (sólido) y parallel (punteado)
 * - Añadir leyenda y ejes con etiquetas de días
 * - Marcar la posición del día actual con una línea vertical
 */
function drawCurves(day) {
  if (!_curves) return;
  const seq = _curves.sequential ?? [];
  const par = _curves.parallel ?? [];
  if (!seq.length || !par.length) return;

  const w = canvasChart.width;
  const h = canvasChart.height;
  const m = { top: 20, right: 170, bottom: 35, left: 60 };
  const plotW = w - m.left - m.right;
  const plotH = h - m.top - m.bottom;
  const days = Math.min(seq.length, par.length);
  const maxY = Math.max(
    ...seq.map(r => r.Susceptible + r.Infected + r.Removed),
    ...par.map(r => r.Susceptible + r.Infected + r.Removed),
    1,
  );

  const x = d => m.left + (d / Math.max(1, days - 1)) * plotW;
  const y = v => m.top + (1 - v / maxY) * plotH;

  ctxChart.clearRect(0, 0, w, h);
  ctxChart.fillStyle = '#0f172a';
  ctxChart.fillRect(0, 0, w, h);

  ctxChart.strokeStyle = '#334155';
  ctxChart.lineWidth = 1;
  ctxChart.beginPath();
  ctxChart.moveTo(m.left, m.top);
  ctxChart.lineTo(m.left, h - m.bottom);
  ctxChart.lineTo(w - m.right, h - m.bottom);
  ctxChart.stroke();

  ctxChart.fillStyle = '#cbd5e1';
  ctxChart.font = '12px sans-serif';
  for (let t = 0; t <= 4; t++) {
    const value = Math.round((maxY * t) / 4);
    const yy = y(value);
    ctxChart.fillText(value.toLocaleString(), 8, yy + 4);
    ctxChart.strokeStyle = '#1e293b';
    ctxChart.beginPath();
    ctxChart.moveTo(m.left, yy);
    ctxChart.lineTo(w - m.right, yy);
    ctxChart.stroke();
  }

  for (let t = 0; t <= 6; t++) {
    const d = Math.round((Math.max(1, days - 1) * t) / 6);
    const xx = x(d);
    ctxChart.fillStyle = '#cbd5e1';
    ctxChart.fillText(`${d}`, xx - 8, h - 10);
  }

  const drawSeries = (rows, key, color, dashed) => {
    ctxChart.beginPath();
    ctxChart.strokeStyle = color;
    ctxChart.lineWidth = 2;
    ctxChart.setLineDash(dashed ? [6, 4] : []);
    for (let d = 0; d < days; d++) {
      const xx = x(d);
      const yy = y(rows[d][key]);
      if (d === 0) ctxChart.moveTo(xx, yy);
      else ctxChart.lineTo(xx, yy);
    }
    ctxChart.stroke();
    ctxChart.setLineDash([]);
  };

  drawSeries(seq, 'Susceptible', '#3498db', false);
  drawSeries(seq, 'Infected', '#e74c3c', false);
  drawSeries(seq, 'Removed', '#2ecc71', false);
  drawSeries(par, 'Susceptible', '#3498db', true);
  drawSeries(par, 'Infected', '#e74c3c', true);
  drawSeries(par, 'Removed', '#2ecc71', true);

  const clampedDay = Math.min(Math.max(day, 0), days - 1);
  const dayX = x(clampedDay);
  ctxChart.strokeStyle = '#f59e0b';
  ctxChart.lineWidth = 1;
  ctxChart.beginPath();
  ctxChart.moveTo(dayX, m.top);
  ctxChart.lineTo(dayX, h - m.bottom);
  ctxChart.stroke();

  const legendX = w - m.right + 10;
  let legendY = 30;
  const legend = [
    ['S (seq)', '#3498db', false],
    ['I (seq)', '#e74c3c', false],
    ['R (seq)', '#2ecc71', false],
    ['S (par)', '#3498db', true],
    ['I (par)', '#e74c3c', true],
    ['R (par)', '#2ecc71', true],
  ];

  ctxChart.font = '12px sans-serif';
  for (const [label, color, dashed] of legend) {
    ctxChart.strokeStyle = color;
    ctxChart.setLineDash(dashed ? [6, 4] : []);
    ctxChart.beginPath();
    ctxChart.moveTo(legendX, legendY);
    ctxChart.lineTo(legendX + 24, legendY);
    ctxChart.stroke();
    ctxChart.setLineDash([]);
    ctxChart.fillStyle = '#e2e8f0';
    ctxChart.fillText(label, legendX + 30, legendY + 4);
    legendY += 20;
  }
}

// ── Tabla de scaling ──────────────────────────────────────────────────────

function populateTimingsTable(timings) {
  timingsBody.innerHTML = timings.map(row => `
    <tr>
      <td>${row.Cores}</td>
      <td>${row.TotalMs.toFixed(1)}</td>
      <td>${row.Speedup.toFixed(2)}×</td>
      <td>${(row.Efficiency * 100).toFixed(1)}%</td>
    </tr>
  `).join('');
}

// ── Lógica de playback ────────────────────────────────────────────────────

async function goToDay(day) {
  const safeDay = Math.max(0, Math.min(day, _totalDays - 1));
  const token = ++_navToken;
  _currentDay = safeDay;
  daySlider.value = safeDay;
  dayLabel.textContent = safeDay;

  // Cargar y renderizar ambos snapshots en paralelo
  const [snapSeq, snapPar] = await Promise.all([
    API.loadSnapshot('seq', safeDay),
    API.loadSnapshot('par', safeDay),
  ]);
  if (token !== _navToken) return;
  renderGrid(ctxSeq, snapSeq);
  renderGrid(ctxPar, snapPar);

  if (_curves) {
    updateStats(statsSeq, _curves.sequential[safeDay]);
    updateStats(statsPar, _curves.parallel[safeDay]);
    drawCurves(safeDay);
  }
}

function startPlay() {
  if (_playing) return;
  _playing = true;
  const speed = parseInt(document.getElementById('speedSelect').value, 10);

  function tick() {
    if (!_playing) return;
    const next = (_currentDay + 1) % _totalDays;
    goToDay(next).then(() => {
      _playTimer = setTimeout(tick, speed);
    });
  }
  tick();
}

function pausePlay() {
  _playing = false;
  clearTimeout(_playTimer);
}

// ── Inicialización ────────────────────────────────────────────────────────

async function init() {
  try {
    [_curves, _timings] = await Promise.all([
      API.loadCurves(),
      API.loadTimings(),
    ]);
    _totalDays = Math.max(
      1,
      Math.min(_curves.sequential?.length ?? 0, _curves.parallel?.length ?? 0),
    );
    daySlider.min = 0;
    daySlider.max = String(_totalDays - 1);
    populateTimingsTable(_timings);
    await goToDay(0);
    console.log('[renderer] Datos cargados. Listo para animar.');
  } catch (err) {
    console.error('[renderer] Error al cargar datos:', err);
    alert('No se encontraron datos de simulación.\nEjecutar primero: dotnet run en src/Runner/');
  }
}

// ── Event listeners ───────────────────────────────────────────────────────

daySlider.addEventListener('input', e => {
  pausePlay();
  goToDay(parseInt(e.target.value, 10));
});
document.getElementById('btnPlay') .addEventListener('click', startPlay);
document.getElementById('btnPause').addEventListener('click', pausePlay);
document.getElementById('btnReset').addEventListener('click', () => {
  pausePlay();
  goToDay(0);
});

// Iniciar al cargar la página
init();
