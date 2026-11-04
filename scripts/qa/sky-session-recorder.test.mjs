import test from 'node:test';
import assert from 'node:assert/strict';
import { createSkySessionRecorder, SkyRecorderError } from './sky-session-recorder.mjs';

const window = { id: 17, app: 'process:C:\\private-user\\game\\AuraEngine.exe', title: 'do not log title' };
function fixture({ inputError = false, refreshError = false, sinkError = false, frames, tags = {} } = {}) {
  let mono = 0;
  let captures = 0;
  const calls = [];
  const logs = [];
  const clock = { monotonicNow: () => mono, utcNow: () => new Date(Date.UTC(2026, 9, 28) + mono).toISOString() };
  const sky = {
    async get_window_state(request) {
      calls.push({ kind: 'capture', request });
      mono += captures++ === 0 ? 8 : 6;
      if (refreshError && captures > 1) throw new Error('capture detail must not be logged');
      return { window, accessibility: { tree: 'private text' }, screenshots: frames ? frames(captures, request) : [{ id: 's' + captures, url: 'secret-payload' }] };
    },
    async click(request) { calls.push({ kind: 'click', request }); mono += 4; if (inputError) throw new Error('private input detail'); },
    async press_key(request) { calls.push({ kind: 'key', request }); mono += 4; if (inputError) throw new Error('private key detail'); },
  };
  const recorder = createSkySessionRecorder({ sky, clock,
    tags: { version: 'qa13', mode: 'normal', secret: 'must-not-appear', ...tags },
    sink: async record => { logs.push(record); if (sinkError) throw new Error('private sink detail'); },
  });
  return { recorder, calls, logs, advance: ms => { mono += ms; } };
}

test('timing separates decision gap, one input API and immediate refresh', async () => {
  const f = fixture();
  const observed = await f.recorder.observe(window, { include_text: true });
  f.advance(50);
  const result = await f.recorder.click({ state: observed.state, element_index: 12 });
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'click', 'capture']);
  assert.equal(result.record.decisionGapMs, 50);
  assert.equal(result.record.inputApiMs, 4);
  assert.equal(result.record.refreshMs, 6);
  assert.equal(result.record.totalMs, 10);
  assert.equal(result.record.startedMonotonicMs, 58);
  assert.equal(result.record.inputEndedMonotonicMs, 62);
  assert.equal(result.record.endedMonotonicMs, 68);
  assert.equal(result.record.startedAtUtc, '2026-10-28T00:00:00.058Z');
  assert.equal(result.record.inputOutcome, 'api-acknowledged');
  assert.equal(result.logStatus, 'written');
  assert.equal(f.calls[2].request.window, observed.state.window);
});

test('coordinate record distinguishes observed bounds from resized refresh and caller labels', async () => {
  const f = fixture({ tags: { resolution: '1280x720 old caller label' }, frames: n => [{ id: 's' + n, width: n === 1 ? 854 : 1283, height: n === 1 ? 510 : 749, url: 'secret-payload' }] });
  const observed = await f.recorder.observe(window);
  const result = await f.recorder.click({ state: observed.state, screenshotId: 's1', x: 12, y: 20 });
  assert.equal(result.record.schemaVersion, 2);
  assert.equal(result.record.observationSequence, observed.record.sequence);
  assert.deepEqual(result.record.observationCapture.frames, [{ width: 854, height: 510 }]);
  assert.deepEqual(result.record.inputFrame, { width: 854, height: 510 });
  assert.deepEqual(result.record.capture.frames, [{ width: 1283, height: 749 }]);
  assert.equal(result.record.tags.resolution, '1280x720 old caller label');
  const next = await f.recorder.pressKey({ state: result.state, key: 'Escape' });
  assert.equal(next.record.observationSequence, result.record.sequence);
  assert.deepEqual(next.record.observationCapture.frames, [{ width: 1283, height: 749 }]);
  assert.equal(next.record.inputFrame, null);
});

test('coordinate input records its selected transient frame instead of assuming the first screenshot', async () => {
  const f = fixture({ frames: () => [{ id: 'main', width: 854, height: 510 }, { id: 'modal', width: 300, height: 200, url: 'private-modal' }] });
  const observed = await f.recorder.observe(window);
  const result = await f.recorder.click({ state: observed.state, screenshotId: 'modal', x: 10, y: 20 });
  assert.deepEqual(result.record.inputFrame, { width: 300, height: 200 });
  assert.equal(result.record.observationCapture.screenshotCount, 2);
  assert.equal(JSON.stringify(f.logs).includes('private-modal'), false);
});

test('missing or invalid dimensions stay unknown instead of being copied from a previous capture', async () => {
  const f = fixture({ frames: n => n === 1 ? [{ id: 's1', width: 854, height: 510 }] : [{ id: 's2', width: -1, height: Infinity }] });
  const observed = await f.recorder.observe(window);
  const result = await f.recorder.click({ state: observed.state, screenshotId: 's1', x: 10, y: 20 });
  assert.deepEqual(result.record.capture.frames, [{ width: null, height: null }]);
  const next = await f.recorder.observe(window);
  assert.deepEqual(next.record.capture.frames, [{ width: null, height: null }]);
});

test('text-only observation can drive indexed input without inventing screenshot bounds', async () => {
  const f = fixture({ frames: (n, request) => request.include_screenshot ? [{ id: 's' + n, width: 854, height: 510 }] : [] });
  const observed = await f.recorder.observe(window, { include_screenshot: false, include_text: true });
  assert.deepEqual(observed.record.capture, { screenshotCount: 0, frames: [], truncated: false });
  const result = await f.recorder.click({ state: observed.state, element_index: 1 }, { include_screenshot: false });
  assert.equal(result.record.inputFrame, null);
  assert.deepEqual(result.record.capture.frames, []);
});

test('failed refresh never labels old observed dimensions as a fresh capture', async () => {
  const f = fixture({ refreshError: true, frames: () => [{ id: 's1', width: 854, height: 510 }] });
  const observed = await f.recorder.observe(window);
  await assert.rejects(f.recorder.click({ state: observed.state, screenshotId: 's1', x: 10, y: 20 }), e => {
    assert.deepEqual(e.record.observationCapture.frames, [{ width: 854, height: 510 }]);
    assert.deepEqual(e.record.inputFrame, { width: 854, height: 510 });
    assert.equal(e.record.capture, null);
    assert.equal(e.retrySafe, false);
    return true;
  });
});

test('capture metadata is bounded and cannot serialize payload or unlisted fields', async () => {
  const f = fixture({ frames: () => Array.from({ length: 20 }, (_, n) => ({ id: 's' + n, width: 854, height: 510, url: 'secret-payload', title: 'private-caption', token: 'private-token' })) });
  const observed = await f.recorder.observe(window);
  assert.equal(observed.record.capture.screenshotCount, 20);
  assert.equal(observed.record.capture.frames.length, 16);
  assert.equal(observed.record.capture.truncated, true);
  const log = JSON.stringify(f.logs);
  for (const text of ['secret-payload', 'private-caption', 'private-token']) assert.equal(log.includes(text), false);
});

test('no observation and superseded observations cannot send input', async () => {
  const f = fixture();
  await assert.rejects(f.recorder.pressKey({ key: 'Escape' }), SkyRecorderError);
  assert.equal(f.calls.length, 0);
  const first = await f.recorder.observe(window);
  const second = await f.recorder.observe(window);
  await assert.rejects(f.recorder.click({ state: first.state, element_index: 1 }), /superseded/);
  assert.equal(f.calls.length, 2);
  await f.recorder.pressKey({ state: second.state, key: 'Escape' });
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'capture', 'key', 'capture']);
});

test('input failure invalidates observation and never retries or refreshes automatically', async () => {
  const f = fixture({ inputError: true });
  const first = await f.recorder.observe(window);
  await assert.rejects(f.recorder.click({ state: first.state, element_index: 1 }), error => {
    assert.equal(error.record.failurePhase, 'input');
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'unknown');
    assert.equal(error.retrySafe, false);
    assert.equal(error.record.inputApiMs, 4);
    assert.equal(error.record.refreshMs, null);
    return true;
  });
  await assert.rejects(f.recorder.click({ state: first.state, element_index: 1 }), /superseded/);
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'click']);
});

test('refresh failure preserves API acknowledgement but effect is unknown and stale input is refused', async () => {
  const f = fixture({ refreshError: true });
  const first = await f.recorder.observe(window);
  await assert.rejects(f.recorder.pressKey({ state: first.state, key: 'Escape' }), error => {
    assert.equal(error.record.failurePhase, 'refresh');
    assert.equal(error.inputOutcome, 'api-acknowledged');
    assert.equal(error.record.outcome, 'unknown');
    assert.equal(error.state, null);
    assert.equal(error.record.inputApiMs, 4);
    assert.equal(error.record.refreshMs, 6);
    return true;
  });
  await assert.rejects(f.recorder.pressKey({ state: first.state, key: 'Escape' }), /superseded/);
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'key', 'capture']);
});

test('sink failure after successful input is explicit and never reported as an unsent action', async () => {
  const f = fixture({ sinkError: true });
  const first = await f.recorder.observe(window);
  assert.equal(first.logStatus, 'failed');
  const result = await f.recorder.click({ state: first.state, x: 20, y: 30, screenshotId: 's1' });
  assert.equal(result.logStatus, 'failed');
  assert.equal(result.record.outcome, 'refreshed');
  assert.equal(result.record.inputOutcome, 'api-acknowledged');
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'click', 'capture']);
  await assert.rejects(f.recorder.click({ state: first.state, x: 20, y: 30, screenshotId: 's1' }), /superseded/);
});

test('sink failure cannot hide unknown input outcome or enable retry', async () => {
  const f = fixture({ sinkError: true, inputError: true });
  const first = await f.recorder.observe(window);
  await assert.rejects(f.recorder.click({ state: first.state, element_index: 1 }), error => {
    assert.equal(error.logStatus, 'failed');
    assert.equal(error.inputOutcome, 'unknown');
    assert.equal(error.retrySafe, false);
    return true;
  });
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'click']);
});

test('coordinate IDs must belong to current observation; logs omit payload and input content', async () => {
  const f = fixture();
  const first = await f.recorder.observe(window);
  await assert.rejects(f.recorder.click({ state: first.state, x: 4, y: 5, screenshotId: 'unobserved' }), /exact current observation/);
  await f.recorder.pressKey({ state: first.state, key: 'Control_L+a' });
  const serialized = JSON.stringify(f.logs);
  for (const secret of ['private-user', 'private text', 'secret-payload', 'must-not-appear', 'do not log title', 'Control_L+a']) {
    assert.equal(serialized.includes(secret), false, secret);
  }
  assert.equal(f.logs[1].window.appBasename, 'AuraEngine.exe');
  assert.deepEqual(f.logs[1].tags, { version: 'qa13', mode: 'normal' });
});

test('explicit invalidation and concurrent operations require a fresh observation', async () => {
  const f = fixture();
  const first = await f.recorder.observe(window);
  f.recorder.invalidate();
  await assert.rejects(f.recorder.pressKey({ state: first.state, key: 'Escape' }), /superseded/);
  const pending = f.recorder.observe(window);
  await assert.rejects(f.recorder.observe(window), /busy/);
  await pending;
  assert.deepEqual(f.calls.map(x => x.kind), ['capture', 'capture']);
});

test('invalidation while an observation is pending prevents its later return from re-enabling input', async () => {
  let release;
  let captures = 0;
  let inputs = 0;
  const state = { window, screenshots: [{ id: 'current', width: 854, height: 510 }] };
  const sky = {
    get_window_state: () => ++captures === 1 ? new Promise(resolve => { release = resolve; }) : Promise.resolve(state),
    click: async () => { inputs++; }, press_key: async () => { inputs++; },
  };
  const recorder = createSkySessionRecorder({ sky });
  const pending = recorder.observe(window);
  recorder.invalidate();
  release(state);
  const invalidated = await pending;
  assert.equal(invalidated.record.observationUsable, false);
  assert.equal(invalidated.record.outcome, 'observed');
  await assert.rejects(recorder.click({ state: invalidated.state, screenshotId: 'current', x: 10, y: 10 }), /superseded/);
  assert.equal(inputs, 0);
  const fresh = await recorder.observe(window);
  assert.equal(fresh.record.observationUsable, true);
  await recorder.click({ state: fresh.state, screenshotId: 'current', x: 10, y: 10 });
  assert.equal(inputs, 1);
});

test('invalidation during post-input refresh preserves the one acknowledged input but refuses another', async () => {
  let release;
  let enteredRefresh;
  const refreshStarted = new Promise(resolve => { enteredRefresh = resolve; });
  let captures = 0;
  let inputs = 0;
  const state = { window, screenshots: [{ id: 'current', width: 854, height: 510 }] };
  const sky = {
    get_window_state: () => ++captures === 1 ? Promise.resolve(state) : new Promise(resolve => { release = resolve; enteredRefresh(); }),
    click: async () => { inputs++; }, press_key: async () => { inputs++; },
  };
  const recorder = createSkySessionRecorder({ sky });
  const observed = await recorder.observe(window);
  const pending = recorder.click({ state: observed.state, screenshotId: 'current', x: 10, y: 10 });
  await refreshStarted;
  recorder.invalidate();
  release(state);
  const result = await pending;
  assert.equal(result.record.inputOutcome, 'api-acknowledged');
  assert.equal(result.record.outcome, 'refreshed');
  assert.equal(result.record.observationUsable, false);
  assert.deepEqual(result.record.capture.frames, [{ width: 854, height: 510 }]);
  await assert.rejects(recorder.click({ state: result.state, screenshotId: 'current', x: 10, y: 10 }), /superseded/);
  assert.equal(inputs, 1);
  assert.equal(captures, 2);
});
