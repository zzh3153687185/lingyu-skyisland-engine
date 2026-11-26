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
const elapsed = (from, to) => Number.isFinite(from) && Number.isFinite(to) && Number.isFinite(to - from) && to >= from ? to - from : null;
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

export function createSkySessionRecorder({ sky, sink, clock = defaultClock, tags = {}, maxDecisionGapMs, sinkTimeoutMs, requireAudit = false }) {
  if (!sky || typeof sky.get_window_state !== 'function' || typeof sky.click !== 'function' || typeof sky.press_key !== 'function') {
    throw new TypeError('Pass an initialized, documented sky client.');
  }
  if (sink !== undefined && typeof sink !== 'function') throw new TypeError('sink must be a function.');
  if (typeof requireAudit !== 'boolean') throw new TypeError('requireAudit must be a boolean.');
  if (sinkTimeoutMs !== undefined && (!Number.isInteger(sinkTimeoutMs) || sinkTimeoutMs < 0 || sinkTimeoutMs > 2_147_483_647)) {
    throw new TypeError('sinkTimeoutMs must be an integer from 0 to 2147483647 when enabled.');
  }
  if (requireAudit && (sink === undefined || sinkTimeoutMs === undefined)) {
    throw new TypeError('requireAudit needs an explicit sink and sinkTimeoutMs.');
  }
  if (maxDecisionGapMs !== undefined && (typeof maxDecisionGapMs !== 'number' || !Number.isFinite(maxDecisionGapMs) || maxDecisionGapMs < 0)) {
    throw new TypeError('maxDecisionGapMs must be a finite nonnegative number when enabled.');
  }
  const labels = Object.fromEntries(tagNames.filter(key => typeof tags[key] === 'string').map(key => [key, tags[key].slice(0, 128)]));
  let current = null;
  let busy = false;
  let sequence = 0;
  let invalidationGeneration = 0;
  // At most one timed-out write can remain outstanding. Do not queue or retry writes.
  let pendingSink = null;
  let auditLocked = false;

  function validateWindow(window) {
    if (!window || !Number.isInteger(window.id) || typeof window.app !== 'string' || !window.app) {
      throw new TypeError('Pass the unique real Window returned by sky; this module does not select windows.');
    }
  }
  function stamp() {
    let utc = null;
    let mono = null;
    try { const value = clock.utcNow(); if (typeof value === 'string') utc = value; } catch { /* Keep unavailable. */ }
    try { const value = clock.monotonicNow(); if (Number.isFinite(value)) mono = value; } catch { /* Keep unavailable. */ }
    return { utc, mono, valid: utc !== null && mono !== null };
  }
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
  async function publishToSink(record) {
    if (!sink) return 'disabled';
    if (sinkTimeoutMs === undefined) {
      try { await sink(record); return 'written'; }
      catch { return 'failed'; } // Preserve the original unbounded behavior unless explicitly enabled.
    }
    if (pendingSink !== null) return 'blocked-pending';
    let result;
    // A timed-out sink can keep running after the caller receives record. Give it
    // an isolated snapshot so a late write/mutation cannot rewrite input evidence.
    try { result = sink(structuredClone(record)); }
    catch { return 'failed'; }
    // Convert both eventual outcomes to a value. Even a rejection after the deadline
    // is observed, and cannot turn an acknowledged input into an automatic retry.
    const pending = Promise.resolve(result).then(() => 'written', () => 'failed');
    pendingSink = pending;
    void pending.then(() => { if (pendingSink === pending) pendingSink = null; });
    let timer;
    try {
      return await Promise.race([
        pending,
        new Promise(resolve => { timer = setTimeout(() => resolve('timeout-unknown'), sinkTimeoutMs); }),
      ]);
    } finally { clearTimeout(timer); }
  }
  async function publish(record) {
    const status = await publishToSink(record);
    if (requireAudit && status !== 'written') {
      // Sticky for this recorder: a late write cannot restore evidence completeness.
      auditLocked = true;
      invalidationGeneration++;
      current = null;
    }
    return status;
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
    try {
      const start = stamp();
      const record = recordFor('observe', window, start);
      const generation = invalidationGeneration;
      let phase = 'clock';
      try {
        if (!start.valid) throw new Error('Recorder clock unavailable.');
        phase = 'observe';
        const state = await sky.get_window_state({ window, ...captureOptions(options) });
        if (!sameWindow(window, state?.window)) throw new Error('Captured window identity changed.');
        phase = 'clock';
        const end = stamp();
        record.observeMs = elapsed(start.mono, end.mono);
        if (!end.valid || (maxDecisionGapMs !== undefined && record.observeMs === null)) {
          throw new Error('Recorder observation clock unavailable or regressed.');
        }
        phase = 'observe';
        finish(record, end);
        record.outcome = 'observed';
        record.capture = captureMetadata(state);
        record.observationUsable = generation === invalidationGeneration && !auditLocked;
        current = record.observationUsable ? { state, capture: sinkTimeoutMs === undefined ? record.capture : structuredClone(record.capture), observedMonotonicMs: end.mono, sequence: record.sequence } : null;
        const logStatus = await publish(record);
        return { state, record, logStatus, ...(requireAudit ? { auditLocked } : {}) };
      } catch (cause) {
        current = null;
        const end = stamp();
        finish(record, end);
        if (!Object.hasOwn(record, 'observeMs')) record.observeMs = elapsed(start.mono, end.mono);
        record.outcome = 'unknown';
        record.failurePhase = phase;
        const logStatus = await publish(record);
        throw new SkyRecorderError('Observation failed; obtain a new observation before input.', { record, logStatus, state: null, inputAttempted: false, inputOutcome: 'not-attempted', retrySafe: false, ...(requireAudit ? { auditLocked } : {}) }, cause);
      }
    } finally { busy = false; }
  }

  async function act(kind, request, options = {}) {
    if (busy) throw new Error('Recorder is busy; concurrent observations/actions are forbidden.');
    if (auditLocked) {
      throw new SkyRecorderError('Audit evidence is incomplete; input is locked for this recorder.', {
        auditLocked: true, inputAttempted: false, inputOutcome: 'not-attempted', state: null, retrySafe: false,
      });
    }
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
    try {
      const start = stamp();
      const record = recordFor(kind, window, start);
      const generation = invalidationGeneration;
      record.observationCapture = sinkTimeoutMs === undefined ? observation.capture : structuredClone(observation.capture);
      record.observationSequence = observation.sequence;
      record.inputFrame = inputFrame;
      record.decisionGapMs = elapsed(observation.observedMonotonicMs, start.mono);
      if (maxDecisionGapMs !== undefined) record.maxDecisionGapMs = maxDecisionGapMs;
      if (!start.valid || (maxDecisionGapMs !== undefined && (record.decisionGapMs === null || record.decisionGapMs > maxDecisionGapMs))) {
        record.outcome = 'rejected-before-input';
        record.rejectionReason = !start.valid ? 'clock-unavailable' : record.decisionGapMs === null ? 'decision-gap-unknown' : 'stale-observation';
        finish(record, start);
        const logStatus = await publish(record);
        throw new SkyRecorderError('Observation expired or its age is unknown; no input was attempted. Observe and inspect again.', {
          record, logStatus, state: null, inputAttempted: false, inputOutcome: 'not-attempted', retrySafe: false, ...(requireAudit ? { auditLocked } : {}),
        });
      }
      record.inputAttempted = true;
      record.inputOutcome = 'unknown';
      let phase = 'input';
      let inputEnd = null;
      try {
        await (kind === 'click' ? sky.click(input) : sky.press_key(input));
        record.inputOutcome = 'api-acknowledged'; // Does not prove the app applied the intended change.
        phase = 'clock';
        inputEnd = stamp();
        record.inputApiMs = elapsed(start.mono, inputEnd.mono);
        record.inputEndedAtUtc = inputEnd.utc;
        record.inputEndedMonotonicMs = inputEnd.mono;
        if (!inputEnd.valid || (maxDecisionGapMs !== undefined && record.inputApiMs === null)) {
          throw new Error('Recorder input clock unavailable or regressed.');
        }
        phase = 'refresh';
        const state = await sky.get_window_state({ window, ...captureOptions(options) });
        if (!sameWindow(window, state?.window)) throw new Error('Refreshed window identity changed.');
        phase = 'clock';
        const end = stamp();
        record.refreshMs = elapsed(inputEnd.mono, end.mono);
        if (!end.valid || (maxDecisionGapMs !== undefined && record.refreshMs === null)) {
          throw new Error('Recorder refresh clock unavailable or regressed.');
        }
        phase = 'refresh';
        finish(record, end);
        record.outcome = 'refreshed';
        record.capture = captureMetadata(state);
        record.observationUsable = generation === invalidationGeneration && !auditLocked;
        current = record.observationUsable ? { state, capture: sinkTimeoutMs === undefined ? record.capture : structuredClone(record.capture), observedMonotonicMs: end.mono, sequence: record.sequence } : null;
        const logStatus = await publish(record);
        return { state, record, logStatus, ...(requireAudit ? { auditLocked } : {}) };
      } catch (cause) {
        current = null;
        const end = stamp();
        finish(record, end);
        if (phase === 'input') record.inputApiMs = elapsed(start.mono, end.mono);
        else if (phase === 'refresh') record.refreshMs = elapsed(inputEnd.mono, end.mono);
        record.outcome = 'unknown';
        record.failurePhase = phase;
        const logStatus = await publish(record);
        throw new SkyRecorderError('Input/refresh outcome is unknown; do not retry from old state. Observe in a new cell.', {
          record, logStatus, state: null, inputAttempted: true, inputOutcome: record.inputOutcome, retrySafe: false, ...(requireAudit ? { auditLocked } : {}),
        }, cause);
      }
    } finally { busy = false; }
  }

  return Object.freeze({
    observe,
    click: (request, options) => act('click', request, options),
    pressKey: (request, options) => act('pressKey', request, options),
    invalidate: () => { invalidationGeneration++; current = null; },
    isAuditLocked: () => auditLocked,
  });
}
