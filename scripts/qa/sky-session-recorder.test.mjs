import test from 'node:test';
import assert from 'node:assert/strict';
import { createSkySessionRecorder, SkyRecorderError } from './sky-session-recorder.mjs';

const window = { id: 17, app: 'process:C:\\private-user\\game\\AuraEngine.exe', title: 'do not log title' };
function fixture({ inputError = false, refreshError = false, sinkError = false } = {}) {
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
      return { window, accessibility: { tree: 'private text' }, screenshots: [{ id: 's' + captures, url: 'secret-payload' }] };
    },
    async click(request) { calls.push({ kind: 'click', request }); mono += 4; if (inputError) throw new Error('private input detail'); },
    async press_key(request) { calls.push({ kind: 'key', request }); mono += 4; if (inputError) throw new Error('private key detail'); },
  };
  const recorder = createSkySessionRecorder({ sky, clock,
    tags: { version: 'qa13', mode: 'normal', secret: 'must-not-appear' },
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
