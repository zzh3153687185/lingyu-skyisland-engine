/** Small, caller-driven recorder for the documented @oai/sky window2 API. */
export class SkyRecorderError extends Error {
  constructor(message, details, cause) {
    super(message, { cause });
    this.name = 'SkyRecorderError';
    Object.assign(this, details);
  }
}

const tagNames = ['version', 'build', 'mode', 'resolution', 'scenario'];
const defaultClock = {
  utcNow: () => new Date().toISOString(),
  monotonicNow: () => performance.now(),
};
const elapsed = (from, to) => Number.isFinite(to - from) && to >= from ? to - from : null;
const sameWindow = (a, b) => a?.id === b?.id && a?.app === b?.app;
const appBasename = app => app.replace(/^process:/, '').split(/[\\/]/).at(-1);
const dimension = value => Number.isSafeInteger(value) && value > 0 ? value : null;
const frameDimensions = frame => ({ width: dimension(frame?.width), height: dimension(frame?.height) });
function captureMetadata(state) {
  const frames = Array.isArray(state?.screenshots) ? state.screenshots : [];
  return {
    // These are sky capture bounds, not measured game backbuffer size or DPI.
    screenshotCount: frames.length,
    frames: frames.slice(0, 16).map(frameDimensions),
    truncated: frames.length > 16,
  };
}

export function createSkySessionRecorder({ sky, sink, clock = defaultClock, tags = {} }) {
  if (!sky || typeof sky.get_window_state !== 'function' || typeof sky.click !== 'function' || typeof sky.press_key !== 'function') {
    throw new TypeError('Pass an initialized, documented sky client.');
  }
  if (sink !== undefined && typeof sink !== 'function') throw new TypeError('sink must be a function.');
  const labels = Object.fromEntries(tagNames.filter(key => typeof tags[key] === 'string').map(key => [key, tags[key].slice(0, 128)]));
  let current = null;
  let busy = false;
  let sequence = 0;
  let invalidationGeneration = 0;

  function validateWindow(window) {
    if (!window || !Number.isInteger(window.id) || typeof window.app !== 'string' || !window.app) {
      throw new TypeError('Pass the unique real Window returned by sky; this module does not select windows.');
    }
  }
  function stamp() { return { utc: clock.utcNow(), mono: clock.monotonicNow() }; }
  function recordFor(kind, window, start) {
    return {
      schemaVersion: 2, sequence: ++sequence, kind, tags: { ...labels },
      window: { id: window.id, appBasename: appBasename(window.app) },
      startedAtUtc: start.utc, startedMonotonicMs: start.mono,
      inputAttempted: false, inputOutcome: 'not-attempted',
      decisionGapMs: null, inputApiMs: null, refreshMs: null,
      capture: null, observationCapture: null, inputFrame: null,
      observationUsable: false,
    };
  }
  async function publish(record) {
    if (!sink) return 'disabled';
    try { await sink(record); return 'written'; }
    catch { return 'failed'; } // A logging failure never retries or disguises an input outcome.
  }
  function finish(record, end) {
    record.endedAtUtc = end.utc;
    record.endedMonotonicMs = end.mono;
    record.totalMs = elapsed(record.startedMonotonicMs, end.mono);
  }
  function captureOptions(options = {}) {
    return { include_screenshot: options.include_screenshot ?? true, include_text: options.include_text ?? false };
  }

  async function observe(window, options = {}) {
    validateWindow(window);
    if (busy) throw new Error('Recorder is busy; concurrent observations/actions are forbidden.');
    busy = true;
    current = null;
    const start = stamp();
    const record = recordFor('observe', window, start);
    const generation = invalidationGeneration;
    try {
      const state = await sky.get_window_state({ window, ...captureOptions(options) });
      if (!sameWindow(window, state?.window)) throw new Error('Captured window identity changed.');
      const end = stamp();
      finish(record, end);
      record.observeMs = elapsed(start.mono, end.mono);
      record.outcome = 'observed';
      record.capture = captureMetadata(state);
      record.observationUsable = generation === invalidationGeneration;
      current = record.observationUsable ? { state, capture: record.capture, observedMonotonicMs: end.mono, sequence: record.sequence } : null;
      return { state, record, logStatus: await publish(record) };
    } catch (cause) {
      current = null;
      const end = stamp();
      finish(record, end);
      record.observeMs = elapsed(start.mono, end.mono);
      record.outcome = 'unknown';
      record.failurePhase = 'observe';
      const logStatus = await publish(record);
      throw new SkyRecorderError('Observation failed; obtain a new observation before input.', { record, logStatus, state: null, retrySafe: false }, cause);
    } finally { busy = false; }
  }

  async function act(kind, request, options = {}) {
    if (busy) throw new Error('Recorder is busy; concurrent observations/actions are forbidden.');
    if (!current || request?.state !== current.state) {
      throw new SkyRecorderError('Missing or superseded observation; observe and inspect again.', {
        inputAttempted: false, inputOutcome: 'not-attempted', state: null, retrySafe: false,
      });
    }
    const observation = current;
    const window = observation.state.window;
    let input;
    let inputFrame = null;
    if (kind === 'click') {
      const indexed = Number.isInteger(request.element_index) && request.element_index >= 0;
      const positioned = Number.isFinite(request.x) && Number.isFinite(request.y);
      if (indexed === positioned) throw new TypeError('Choose exactly one observed element index or screenshot coordinate.');
      if (indexed && !observation.state.accessibility) throw new TypeError('Element input requires the current accessibility observation.');
      if (positioned && !observation.state.screenshots?.some(s => s.id === request.screenshotId)) {
        throw new TypeError('Coordinate input requires a screenshotId from this exact current observation.');
      }
      if (positioned) inputFrame = frameDimensions(observation.state.screenshots.find(s => s.id === request.screenshotId));
      input = { window };
      for (const key of ['element_index', 'x', 'y', 'screenshotId', 'mouse_button', 'click_count']) {
        if (request[key] !== undefined) input[key] = request[key];
      }
    } else {
      if (typeof request.key !== 'string' || !request.key.trim()) throw new TypeError('Pass one documented key/chord.');
      if (request.key.split('+').some(k => /^(?:meta|windows|win|cmd|command|super|os)(?:_[lr])?$/i.test(k.trim()))) {
        throw new TypeError('Windows/Meta key chords are forbidden by the computer-use skill.');
      }
      input = { window, key: request.key };
    }
    busy = true;
    current = null; // Invalidate before input, including input/refresh/sink failures.
    const start = stamp();
    const record = recordFor(kind, window, start);
    const generation = invalidationGeneration;
    record.observationCapture = observation.capture;
    record.observationSequence = observation.sequence;
    record.inputFrame = inputFrame;
    record.decisionGapMs = elapsed(observation.observedMonotonicMs, start.mono);
    record.inputAttempted = true;
    record.inputOutcome = 'unknown';
    let phase = 'input';
    let inputEnd = null;
    try {
      await (kind === 'click' ? sky.click(input) : sky.press_key(input));
      inputEnd = stamp();
      record.inputApiMs = elapsed(start.mono, inputEnd.mono);
      record.inputEndedAtUtc = inputEnd.utc;
      record.inputEndedMonotonicMs = inputEnd.mono;
      record.inputOutcome = 'api-acknowledged'; // Does not prove the app applied the intended change.
      phase = 'refresh';
      const state = await sky.get_window_state({ window, ...captureOptions(options) });
      if (!sameWindow(window, state?.window)) throw new Error('Refreshed window identity changed.');
      const end = stamp();
      record.refreshMs = elapsed(inputEnd.mono, end.mono);
      finish(record, end);
      record.outcome = 'refreshed';
      record.capture = captureMetadata(state);
      record.observationUsable = generation === invalidationGeneration;
      current = record.observationUsable ? { state, capture: record.capture, observedMonotonicMs: end.mono, sequence: record.sequence } : null;
      return { state, record, logStatus: await publish(record) };
    } catch (cause) {
      current = null;
      const end = stamp();
      finish(record, end);
      if (phase === 'input') record.inputApiMs = elapsed(start.mono, end.mono);
      else record.refreshMs = elapsed(inputEnd.mono, end.mono);
      record.outcome = 'unknown';
      record.failurePhase = phase;
      const logStatus = await publish(record);
      throw new SkyRecorderError('Input/refresh outcome is unknown; do not retry from old state. Observe in a new cell.', {
        record, logStatus, state: null, inputAttempted: true, inputOutcome: record.inputOutcome, retrySafe: false,
      }, cause);
    } finally { busy = false; }
  }

  return Object.freeze({
    observe,
    click: (request, options) => act('click', request, options),
    pressKey: (request, options) => act('pressKey', request, options),
    invalidate: () => { invalidationGeneration++; current = null; },
  });
}
