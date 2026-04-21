const API = (() => {
  const OUTPUT_CANDIDATES = ['output_tes', 'output', 'output_test'];
  const SNAPSHOT_CACHE_LIMIT = 10;
  const snapshotCache = new Map();

  async function fetchFirst(paths, as = 'text') {
    let lastError = null;

    for (const path of paths) {
      try {
        const response = await fetch(path, { cache: 'no-store' });
        if (!response.ok) {
          lastError = new Error(`${response.status} ${response.statusText} @ ${path}`);
          continue;
        }

        if (as === 'arrayBuffer') return await response.arrayBuffer();
        return await response.text();
      } catch (err) {
        lastError = err;
      }
    }

    throw lastError ?? new Error('No se pudo cargar el recurso.');
  }

  function parseCsv(text) {
    const lines = text.trim().split(/\r?\n/);
    if (lines.length <= 1) return [];

    const headers = lines[0].split(',').map(h => h.trim());
    return lines.slice(1).map(line => {
      const values = line.split(',').map(v => v.trim());
      const row = {};
      for (let i = 0; i < headers.length; i++) {
        const value = values[i] ?? '';
        const num = Number(value);
        row[headers[i]] = Number.isFinite(num) && value !== '' ? num : value;
      }
      return row;
    });
  }

  function makeCandidates(fileName) {
    return OUTPUT_CANDIDATES.map(base => `${base}/${fileName}`);
  }

  function getFromCache(key) {
    if (!snapshotCache.has(key)) return null;
    const value = snapshotCache.get(key);
    snapshotCache.delete(key);
    snapshotCache.set(key, value);
    return value;
  }

  function putInCache(key, value) {
    if (snapshotCache.has(key)) snapshotCache.delete(key);
    snapshotCache.set(key, value);
    if (snapshotCache.size > SNAPSHOT_CACHE_LIMIT) {
      const oldestKey = snapshotCache.keys().next().value;
      snapshotCache.delete(oldestKey);
    }
  }

  async function loadCurves() {
    const [seqText, parText] = await Promise.all([
      fetchFirst(makeCandidates('curves_sequential.csv'), 'text'),
      fetchFirst(makeCandidates('curves_parallel.csv'), 'text'),
    ]);

    return {
      sequential: parseCsv(seqText),
      parallel: parseCsv(parText),
    };
  }

  async function loadTimings() {
    const text = await fetchFirst(makeCandidates('timings.csv'), 'text');
    return parseCsv(text);
  }

  async function loadSnapshot(type, day) {
    const prefix = type === 'par' ? 'par' : 'seq';
    const dayTag = String(day).padStart(5, '0');
    const cacheKey = `${prefix}-${dayTag}`;
    const cached = getFromCache(cacheKey);
    if (cached) return cached;

    const fileName = `snapshots/${prefix}_${dayTag}.bin`;
    const buffer = await fetchFirst(makeCandidates(fileName), 'arrayBuffer');
    const view = new DataView(buffer);

    const width = view.getInt32(0, true);
    const height = view.getInt32(4, true);
    const states = new Uint8Array(buffer, 8, width * height);

    const snapshot = { width, height, states: new Uint8Array(states) };
    putInCache(cacheKey, snapshot);
    return snapshot;
  }

  return {
    loadCurves,
    loadTimings,
    loadSnapshot,
  };
})();
