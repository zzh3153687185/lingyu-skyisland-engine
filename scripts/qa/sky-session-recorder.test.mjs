import test from 'node:test';
import assert from 'node:assert/strict';
import { createSkySessionRecorder, SkyRecorderError } from './sky-session-recorder.mjs';

const window = { id: 17, app: 'process:C:\\private-user\\game\\AuraEngine.exe', title: 'do not log title' };
function fixture({ inputError = false, refreshError = false, sinkError = false, frames, tags = {}, maxDecisionGapMs } = {}) {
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
  const recorder = createSkySessionRecorder({ sky, clock, maxDecisionGapMs,
    tags: { version: 'qa13', mode: 'normal', secret: 'must-not-appear', ...tags },
    sink: async record => { logs.push(record); if (sinkError) throw new Error('private sink detail'); },
  });
  return { recorder, calls, logs, advance: ms => { mono += ms; } };
}

test('guard is opt-in, accepts the exact boundary, and rejects invalid thresholds', async () => {
  const unrestricted = fixture();
  const first = await unrestricted.recorder.observe(window);
  unrestricted.advance(100_000);
  const allowed = await unrestricted.recorder.pressKey({state:first.state, key:'Escape'});
  assert.equal(allowed.record.decisionGapMs, 100_000);
  assert.equal(allowed.record.inputOutcome, 'api-acknowledged');

  for (const limit of [0, 10]) {
    const f = fixture({maxDecisionGapMs:limit});
    const observation = await f.recorder.observe(window);
    f.advance(limit);
    const result = await f.recorder.click({state:observation.state,element_index:1});
    assert.equal(result.record.decisionGapMs, limit);
    assert.equal(result.record.maxDecisionGapMs, limit);
    assert.equal(result.record.inputOutcome, 'api-acknowledged');
  }
  for (const value of [null, -1, NaN, Infinity, -Infinity, '10', true]) {
    assert.throws(() => fixture({maxDecisionGapMs:value}), /finite nonnegative/);
  }
});

test('expired click or key is logged as not attempted, consumes observation, and needs a fresh one', async () => {
  for (const kind of ['click', 'key']) {
    const f = fixture({maxDecisionGapMs:10});
    const observed = await f.recorder.observe(window);
    f.advance(11);
    const action = () => kind === 'click'
      ? f.recorder.click({state:observed.state,element_index:1})
      : f.recorder.pressKey({state:observed.state,key:'Escape'});
    await assert.rejects(action(), error => {
      assert.ok(error instanceof SkyRecorderError);
      assert.equal(error.inputAttempted, false);
      assert.equal(error.inputOutcome, 'not-attempted');
      assert.equal(error.retrySafe, false);
      assert.equal(error.logStatus, 'written');
      assert.equal(error.record.outcome, 'rejected-before-input');
      assert.equal(error.record.rejectionReason, 'stale-observation');
      assert.equal(error.record.failurePhase, undefined);
      assert.equal(error.record.observationSequence, observed.record.sequence);
      assert.equal(error.record.observationUsable, false);
      assert.equal(error.record.decisionGapMs, 11);
      assert.equal(error.record.maxDecisionGapMs, 10);
      assert.equal(error.record.inputApiMs, null);
      return true;
    });
    assert.deepEqual(f.calls.map(call => call.kind), ['capture']);
    assert.equal(f.logs.length, 2);
    for (const privateValue of ['private-user', 'private text', 'secret-payload', 'Escape']) {
      assert.equal(JSON.stringify(f.logs).includes(privateValue), false, privateValue);
    }
    await assert.rejects(action(), /superseded/);
    const fresh = await f.recorder.observe(window);
    await f.recorder.pressKey({state:fresh.state,key:'Escape'});
    assert.deepEqual(f.calls.map(call => call.kind), ['capture','capture','key','capture']);
  }
});

test('explicit invalidation and an unknowable clock gap fail closed when guarded', async () => {
  const f = fixture({maxDecisionGapMs:10});
  const first = await f.recorder.observe(window);
  f.recorder.invalidate();
  await assert.rejects(f.recorder.pressKey({state:first.state,key:'Escape'}), /superseded/);
  const second = await f.recorder.observe(window);
  f.advance(-1);
  await assert.rejects(f.recorder.pressKey({state:second.state,key:'Escape'}), error => {
    assert.equal(error.record.outcome, 'rejected-before-input');
    assert.equal(error.record.rejectionReason, 'decision-gap-unknown');
    assert.equal(error.record.decisionGapMs, null);
    assert.equal(error.inputAttempted, false);
    return true;
  });
  assert.deepEqual(f.calls.map(call => call.kind), ['capture','capture']);
  await assert.rejects(f.recorder.pressKey({state:second.state,key:'Escape'}), /superseded/);
});

test('sink failure cannot turn a stale rejection into an input failure', async () => {
  const f = fixture({sinkError:true,maxDecisionGapMs:0});
  const observed = await f.recorder.observe(window);
  f.advance(1);
  await assert.rejects(f.recorder.pressKey({state:observed.state,key:'Escape'}), error => {
    assert.equal(error.logStatus, 'failed');
    assert.equal(error.inputAttempted, false);
    assert.equal(error.inputOutcome, 'not-attempted');
    assert.equal(error.record.outcome, 'rejected-before-input');
    return true;
  });
  assert.deepEqual(f.calls.map(call => call.kind), ['capture']);
});

test('guard refuses nonnumeric clock readings instead of treating coerced values as fresh', async () => {
  for (const bad of [null, undefined, '0', NaN, Infinity, Symbol('x'), 1n]) {
    const times = [0, 1, bad, 2, 3];
    let inputs = 0;
    const sky = {
      get_window_state: async () => ({window,accessibility:{}}),
      click: async () => { inputs++; }, press_key: async () => { inputs++; },
    };
    const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:10,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()}});
    const observed = await recorder.observe(window);
    await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
      assert.equal(error.record.rejectionReason, 'clock-unavailable');
      assert.equal(error.record.decisionGapMs, null);
      assert.equal(error.inputAttempted, false);
      return true;
    });
    assert.equal(inputs, 0);
    const fresh = await recorder.observe(window);
    assert.equal(fresh.record.outcome, 'observed');
  }
});

test('clock exceptions before or after observation do not send input or leave the recorder busy', async () => {
  for (const which of ['utc', 'mono']) {
    for (const at of [1, 2]) {
      for (const guarded of [false, true]) {
        let stamps = 0;
        let inputs = 0;
        let captures = 0;
        const sky = {
          get_window_state: async () => { captures++; return {window,accessibility:{}}; },
          click: async () => { inputs++; }, press_key: async () => { inputs++; },
        };
        const clock = {
          utcNow: () => { stamps++; if (which === 'utc' && stamps === at) throw new Error('secret'); return ''; },
          monotonicNow: () => { if (which === 'mono' && stamps === at) throw new Error('secret'); return stamps; },
        };
        const recorder = createSkySessionRecorder({sky,clock,maxDecisionGapMs:guarded ? 100 : undefined});
        await assert.rejects(recorder.observe(window), error => {
          assert.equal(error.record.failurePhase, 'clock');
          assert.equal(error.inputAttempted, false);
          assert.equal(error.inputOutcome, 'not-attempted');
          assert.equal(error.state, null);
          return true;
        });
        assert.equal(inputs, 0);
        assert.equal(captures, at === 1 ? 0 : 1);
        const fresh = await recorder.observe(window);
        assert.equal(fresh.record.outcome, 'observed');
      }
    }
  }
});

test('Symbol and BigInt clock values cannot strand the observation lock', async () => {
  for (const bad of [Symbol('clock'), 1n]) {
    for (const at of [1, 2]) {
      for (const guarded of [false, true]) {
        let stamps = 0;
        let inputs = 0;
        const sky = {get_window_state:async()=>({window,accessibility:{}}),click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
        const clock = {utcNow:()=>{stamps++;return '';},monotonicNow:()=>stamps===at ? bad : stamps};
        const recorder = createSkySessionRecorder({sky,clock,maxDecisionGapMs:guarded ? 100 : undefined});
        await assert.rejects(recorder.observe(window), error => {
          assert.equal(error.record.failurePhase, 'clock');
          assert.equal(error.inputAttempted, false);
          assert.equal(error.record.inputOutcome, 'not-attempted');
          return true;
        });
        assert.equal(inputs, 0);
        const fresh = await recorder.observe(window);
        assert.equal(fresh.record.outcome, 'observed');
      }
    }
  }
});

test('clock failure immediately before action rejects without input and releases the lock', async () => {
  for (const guarded of [false, true]) {
    let stamps = 0;
    let inputs = 0;
    const sky = {get_window_state:async()=>({window,accessibility:{}}), click:async()=>{inputs++;}, press_key:async()=>{inputs++;}};
    const clock = {utcNow:()=>{if (++stamps === 3) throw new Error('secret');return '';},monotonicNow:()=>stamps};
    const recorder = createSkySessionRecorder({sky,clock,maxDecisionGapMs:guarded ? 100 : undefined});
    const observed = await recorder.observe(window);
    await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
      assert.equal(error.record.outcome, 'rejected-before-input');
      assert.equal(error.record.rejectionReason, 'clock-unavailable');
      assert.equal(error.inputAttempted, false);
      assert.equal(error.inputOutcome, 'not-attempted');
      return true;
    });
    assert.equal(inputs, 0);
    await assert.rejects(recorder.click({state:observed.state,element_index:0}), /superseded/);
    const fresh = await recorder.observe(window);
    assert.equal(fresh.record.outcome, 'observed');
  }
});

test('clock failure after acknowledged input preserves acknowledgement and never retries', async () => {
  let stamps = 0;
  let inputs = 0;
  let captures = 0;
  const sky = {get_window_state:async()=>{captures++;return {window,accessibility:{}};},click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const clock = {utcNow:()=>{if (++stamps === 4) throw new Error('secret');return '';},monotonicNow:()=>stamps};
  const recorder = createSkySessionRecorder({sky,clock,maxDecisionGapMs:100});
  const observed = await recorder.observe(window);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
    assert.equal(error.record.failurePhase, 'clock');
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'api-acknowledged');
    assert.equal(error.record.inputApiMs, 1);
    assert.equal(error.record.inputEndedAtUtc, null);
    assert.equal(error.record.inputEndedMonotonicMs, 4);
    assert.equal(error.retrySafe, false);
    return true;
  });
  assert.equal(inputs, 1);
  assert.equal(captures, 1);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), /superseded/);
  const fresh = await recorder.observe(window);
  assert.equal(fresh.record.outcome, 'observed');
});

test('clock failure after refresh keeps acknowledgement without reusing the captured state', async () => {
  let stamps = 0;
  let inputs = 0;
  let captures = 0;
  const sky = {get_window_state:async()=>{captures++;return {window,accessibility:{}};},click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const clock = {utcNow:()=>{stamps++;return '';},monotonicNow:()=>stamps===5 ? 1n : stamps};
  const recorder = createSkySessionRecorder({sky,clock,maxDecisionGapMs:100});
  const observed = await recorder.observe(window);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
    assert.equal(error.record.failurePhase, 'clock');
    assert.equal(error.record.capture, null);
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'api-acknowledged');
    return true;
  });
  assert.equal(inputs, 1);
  assert.equal(captures, 2);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), /superseded/);
  const fresh = await recorder.observe(window);
  assert.equal(fresh.record.outcome, 'observed');
});

test('guard rejects an observation whose clock regressed and releases the lock', async () => {
  const times = [100, 0, 1, 2, 3, 4, 5, 6];
  let inputs = 0;
  const state = {window, accessibility:{}};
  const sky = {get_window_state:async()=>state,click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:5,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()}});
  await assert.rejects(recorder.observe(window), error => {
    assert.equal(error.record.failurePhase, 'clock');
    assert.equal(error.record.observeMs, null);
    assert.equal(error.record.observationUsable, false);
    assert.equal(error.inputAttempted, false);
    assert.equal(error.state, null);
    return true;
  });
  await assert.rejects(recorder.click({state,element_index:0}), /superseded/);
  assert.equal(inputs, 0);
  const fresh = await recorder.observe(window);
  await recorder.click({state:fresh.state,element_index:0});
  assert.equal(inputs, 1);
});

test('guard invalidates input-time regression after acknowledgement even when sink fails', async () => {
  const times = [0, 1, 2, 1, 2, 3, 4];
  let inputs = 0;
  let captures = 0;
  const sky = {get_window_state:async()=>{captures++;return {window,accessibility:{}};},click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:5,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()},sink:async()=>{throw new Error('sink');}});
  const observed = await recorder.observe(window);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
    assert.equal(error.record.failurePhase, 'clock');
    assert.equal(error.record.inputApiMs, null);
    assert.equal(error.record.observationUsable, false);
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'api-acknowledged');
    assert.equal(error.logStatus, 'failed');
    assert.equal(error.state, null);
    assert.equal(error.retrySafe, false);
    return true;
  });
  assert.equal(inputs, 1);
  assert.equal(captures, 1);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), /superseded/);
  const fresh = await recorder.observe(window);
  assert.equal(fresh.record.outcome, 'observed');
  assert.equal(inputs, 1);
});

test('guard invalidates refresh-time regression after acknowledgement and records no usable state', async () => {
  const times = [0, 1, 2, 3, 2, 4, 5, 6];
  let inputs = 0;
  let captures = 0;
  const sky = {get_window_state:async()=>{captures++;return {window,accessibility:{}};},click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:5,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()}});
  const observed = await recorder.observe(window);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
    assert.equal(error.record.failurePhase, 'clock');
    assert.equal(error.record.inputApiMs, 1);
    assert.equal(error.record.refreshMs, null);
    assert.equal(error.record.capture, null);
    assert.equal(error.record.observationUsable, false);
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'api-acknowledged');
    assert.equal(error.state, null);
    return true;
  });
  assert.equal(inputs, 1);
  assert.equal(captures, 2);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), /superseded/);
  assert.equal((await recorder.observe(window)).record.outcome, 'observed');
});

test('clock rollback with guard disabled preserves existing unknown timing behavior', async () => {
  const times = [100, 0, 1, 0, 1];
  let inputs = 0;
  const sky = {get_window_state:async()=>({window,accessibility:{}}),click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const recorder = createSkySessionRecorder({sky,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()}});
  const observed = await recorder.observe(window);
  assert.equal(observed.record.observeMs, null);
  assert.equal(observed.record.observationUsable, true);
  const result = await recorder.click({state:observed.state,element_index:0});
  assert.equal(result.record.inputApiMs, null);
  assert.equal(result.record.inputOutcome, 'api-acknowledged');
  assert.equal(result.record.observationUsable, true);
  assert.equal(inputs, 1);
});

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

function deferredSink() {
  let resolve, reject;
  const promise = new Promise((yes, no) => { resolve = yes; reject = no; });
  return { promise, resolve, reject };
}

function boundedSinkFixture(sink, sinkTimeoutMs) {
  let captures = 0, inputs = 0, sinkCalls = 0;
  const sky = {
    async get_window_state() { captures++; return { window, accessibility: { tree: 'safe' }, screenshots: [] }; },
    async click() { inputs++; },
    async press_key() { inputs++; },
  };
  const options = { sky, sink: record => { sinkCalls++; return sink(record, sinkCalls); } };
  if (sinkTimeoutMs !== undefined) options.sinkTimeoutMs = sinkTimeoutMs;
  const recorder = createSkySessionRecorder(options);
  return { recorder, counts: () => ({ captures, inputs, sinkCalls }) };
}

test('sink timeout is opt-in and validates the supported timer range', async () => {
  const sky = { get_window_state: async () => ({ window, screenshots: [] }), click: async () => {}, press_key: async () => {} };
  for (const timeout of [null, -1, NaN, Infinity, -Infinity, '1', true, 1.5, 2_147_483_648]) {
    assert.throws(() => createSkySessionRecorder({ sky, sinkTimeoutMs: timeout }), /sinkTimeoutMs/);
  }
  assert.doesNotThrow(() => createSkySessionRecorder({ sky, sinkTimeoutMs: 0 }));
  assert.doesNotThrow(() => createSkySessionRecorder({ sky, sinkTimeoutMs: 2_147_483_647 }));
  const disabled = await createSkySessionRecorder({ sky, sinkTimeoutMs: 1 }).observe(window);
  assert.equal(disabled.logStatus, 'disabled');
  const immediate = await createSkySessionRecorder({ sky, sinkTimeoutMs: 0, sink: () => {} }).observe(window);
  assert.equal(immediate.logStatus, 'written');
  const fails = await createSkySessionRecorder({ sky, sinkTimeoutMs: 0, sink: () => { throw new Error('private'); } }).observe(window);
  assert.equal(fails.logStatus, 'failed');
  const rejects = await createSkySessionRecorder({ sky, sinkTimeoutMs: 0, sink: async () => { throw new Error('private'); } }).observe(window);
  assert.equal(rejects.logStatus, 'failed');
});

test('without an explicit timeout the original sink wait and busy lock remain in force', async () => {
  const deferred = deferredSink();
  const f = boundedSinkFixture(() => deferred.promise);
  let complete = false;
  const pending = f.recorder.observe(window).then(value => { complete = true; return value; });
  await new Promise(resolve => setTimeout(resolve, 20));
  assert.equal(complete, false);
  await assert.rejects(f.recorder.observe(window), /busy/);
  deferred.resolve();
  const observed = await pending;
  assert.equal(observed.logStatus, 'written');
  assert.deepEqual(f.counts(), { captures: 1, inputs: 0, sinkCalls: 1 });
});

test('a never-settling sink times out, releases the lock, and never queues further sink writes', async () => {
  const deferred = deferredSink();
  const f = boundedSinkFixture(() => deferred.promise, 10);
  const first = await f.recorder.observe(window);
  assert.equal(first.logStatus, 'timeout-unknown');
  f.recorder.invalidate();
  await assert.rejects(f.recorder.click({ state: first.state, element_index: 0 }), /superseded/);
  const second = await f.recorder.observe(window);
  assert.equal(second.logStatus, 'blocked-pending');
  const third = await f.recorder.observe(window);
  assert.equal(third.logStatus, 'blocked-pending');
  assert.deepEqual(f.counts(), { captures: 3, inputs: 0, sinkCalls: 1 });
  deferred.resolve();
  await new Promise(resolve => setImmediate(resolve));
  const fourth = await f.recorder.observe(window);
  assert.equal(fourth.logStatus, 'written');
  assert.equal(f.counts().sinkCalls, 2);
});

test('an acknowledged input stays acknowledged when the following sink never completes', async () => {
  const deferred = deferredSink();
  const f = boundedSinkFixture((_record, call) => call === 1 ? undefined : deferred.promise, 10);
  const first = await f.recorder.observe(window);
  const result = await f.recorder.click({ state: first.state, element_index: 0 });
  assert.equal(result.logStatus, 'timeout-unknown');
  assert.equal(result.record.inputAttempted, true);
  assert.equal(result.record.inputOutcome, 'api-acknowledged');
  assert.equal(result.record.outcome, 'refreshed');
  await assert.rejects(f.recorder.click({ state: first.state, element_index: 0 }), /superseded/);
  f.recorder.invalidate();
  await assert.rejects(f.recorder.click({ state: result.state, element_index: 0 }), /superseded/);
  const next = await f.recorder.observe(window);
  assert.equal(next.logStatus, 'blocked-pending');
  assert.equal(f.counts().inputs, 1);
  assert.equal(f.counts().sinkCalls, 2);
  deferred.resolve();
});

test('input failure remains unknown and is not retried when error logging times out', async () => {
  const deferred = deferredSink();
  let calls = 0;
  const sky = {
    async get_window_state() { return { window, accessibility: { tree: '' }, screenshots: [] }; },
    async click() { calls++; throw new Error('private'); },
    async press_key() { calls++; },
  };
  let writes = 0;
  const recorder = createSkySessionRecorder({ sky, sinkTimeoutMs: 10,
    sink: () => ++writes === 1 ? undefined : deferred.promise });
  const observed = await recorder.observe(window);
  await assert.rejects(recorder.click({ state: observed.state, element_index: 0 }), error => {
    assert.equal(error.logStatus, 'timeout-unknown');
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'unknown');
    assert.equal(error.retrySafe, false);
    return true;
  });
  await assert.rejects(recorder.click({ state: observed.state, element_index: 0 }), /superseded/);
  assert.equal((await recorder.observe(window)).logStatus, 'blocked-pending');
  assert.equal(calls, 1);
  deferred.resolve();
});

test('stale input rejection remains explicitly unsent if its sink times out', async () => {
  const deferred = deferredSink();
  let tick = 0, calls = 0, writes = 0;
  const sky = {
    async get_window_state() { return { window, accessibility: { tree: '' }, screenshots: [] }; },
    async click() { calls++; }, async press_key() { calls++; },
  };
  const recorder = createSkySessionRecorder({ sky, maxDecisionGapMs: 0, sinkTimeoutMs: 10,
    clock: { utcNow: () => '', monotonicNow: () => tick },
    sink: () => ++writes === 1 ? undefined : deferred.promise });
  const observed = await recorder.observe(window);
  tick++;
  await assert.rejects(recorder.click({ state: observed.state, element_index: 0 }), error => {
    assert.equal(error.logStatus, 'timeout-unknown');
    assert.equal(error.inputAttempted, false);
    assert.equal(error.inputOutcome, 'not-attempted');
    assert.equal(error.record.rejectionReason, 'stale-observation');
    return true;
  });
  await assert.rejects(recorder.click({ state: observed.state, element_index: 0 }), /superseded/);
  assert.equal((await recorder.observe(window)).logStatus, 'blocked-pending');
  assert.equal(calls, 0);
  assert.equal(writes, 2);
  deferred.reject(new Error('late private failure'));
  await new Promise(resolve => setImmediate(resolve));
});

test('late success and rejection cannot alter the returned status and allow later writes only after settling', async () => {
  for (const settle of ['resolve', 'reject']) {
    const deferred = deferredSink();
    const f = boundedSinkFixture((_record, call) => call === 1 ? deferred.promise : undefined, 10);
    const first = await f.recorder.observe(window);
    assert.equal(first.logStatus, 'timeout-unknown');
    assert.equal((await f.recorder.observe(window)).logStatus, 'blocked-pending');
    deferred[settle](new Error('private'));
    await new Promise(resolve => setImmediate(resolve));
    const after = await f.recorder.observe(window);
    assert.equal(after.logStatus, 'written');
    assert.equal(first.logStatus, 'timeout-unknown');
    assert.equal(f.counts().sinkCalls, 2);
    assert.equal(f.counts().inputs, 0);
  }
});

test('invalidating while a timed sink is pending cannot revive its captured state', async () => {
  const deferred = deferredSink();
  let entered;
  const started = new Promise(resolve => { entered = resolve; });
  const f = boundedSinkFixture(() => { entered(); return deferred.promise; }, 10);
  const operation = f.recorder.observe(window);
  await started;
  f.recorder.invalidate();
  const result = await operation;
  assert.equal(result.logStatus, 'timeout-unknown');
  // observationUsable denotes acceptance at capture, not at eventual return.
  assert.equal(result.record.observationUsable, true);
  result.record.observationUsable = false;
  result.record.observationUsable = true; // Editing a returned record cannot revive current.
  await assert.rejects(f.recorder.click({ state: result.state, element_index: 0 }), /superseded/);
  assert.equal((await f.recorder.observe(window)).logStatus, 'blocked-pending');
  assert.equal(f.counts().inputs, 0);
  deferred.resolve();
});

test('opt-in timeout isolates late sink and caller mutations from nested capture metadata', async () => {
  const deferred = deferredSink();
  let sinkRecord, captures = 0, inputs = 0, writes = 0;
  const sky = {
    async get_window_state() {
      const n = ++captures;
      return { window, accessibility: { tree: '' }, screenshots: [{ id: 's' + n, width: n === 1 ? 854 : 640, height: 510 }] };
    },
    async click() { inputs++; }, async press_key() { inputs++; },
  };
  const recorder = createSkySessionRecorder({ sky, sinkTimeoutMs: 10, tags: { version: 'verified' },
    sink: record => {
      if (++writes !== 1) {
        record.inputAttempted = false;
        record.inputOutcome = 'not-attempted';
        record.observationCapture.frames[0].width = 3;
        record.capture.frames[0].width = 4;
        return;
      }
      sinkRecord = record;
      return deferred.promise.then(() => {
        record.capture.frames[0].width = 2;
        record.tags.version = 'tampered';
        record.window.id = 99;
      });
    },
  });
  const observed = await recorder.observe(window);
  assert.equal(observed.logStatus, 'timeout-unknown');
  assert.notEqual(sinkRecord, observed.record);
  assert.notEqual(sinkRecord.capture, observed.record.capture);
  // The caller may alter its own returned record; internal capture must not alias it.
  observed.record.capture.frames[0].width = 123;
  const first = await recorder.click({ state: observed.state, screenshotId: 's1', x: 1, y: 1 });
  assert.equal(first.logStatus, 'blocked-pending');
  assert.equal(first.record.observationCapture.frames[0].width, 854);
  assert.equal(first.record.inputOutcome, 'api-acknowledged');
  first.record.capture.frames[0].width = 456;
  deferred.resolve();
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(observed.record.capture.frames[0].width, 123);
  assert.equal(observed.record.tags.version, 'verified');
  assert.equal(observed.record.window.id, window.id);
  const second = await recorder.click({ state: first.state, screenshotId: 's2', x: 2, y: 2 });
  assert.equal(second.logStatus, 'written');
  assert.equal(second.record.inputAttempted, true);
  assert.equal(second.record.inputOutcome, 'api-acknowledged');
  assert.equal(second.record.observationCapture.frames[0].width, 640);
  assert.equal(second.record.capture.frames[0].width, 640);
  assert.equal(inputs, 2);
});

test('a delayed success or rejection cannot rewrite an acknowledged input record', async () => {
  for (const settlement of ['resolve', 'reject']) {
    const deferred = deferredSink();
    let writes = 0, inputs = 0;
    const sky = {
      async get_window_state() { return { window, accessibility: { tree: '' }, screenshots: [{ id: 'frame', width: 854, height: 510 }] }; },
      async click() { inputs++; }, async press_key() { inputs++; },
    };
    const recorder = createSkySessionRecorder({ sky, sinkTimeoutMs: 10,
      sink: record => {
        if (++writes === 1) return;
        return deferred.promise.then(
          () => { record.inputAttempted = false; record.inputOutcome = 'not-attempted'; record.capture.frames[0].width = 1; },
          error => { record.inputAttempted = false; record.inputOutcome = 'not-attempted'; record.capture.frames[0].width = 1; throw error; },
        );
      },
    });
    const observed = await recorder.observe(window);
    const result = await recorder.click({ state: observed.state, element_index: 0 });
    assert.equal(result.logStatus, 'timeout-unknown');
    deferred[settlement](new Error('late private rejection'));
    await new Promise(resolve => setImmediate(resolve));
    assert.equal(result.record.inputAttempted, true);
    assert.equal(result.record.inputOutcome, 'api-acknowledged');
    assert.equal(result.record.capture.frames[0].width, 854);
    assert.equal(result.logStatus, 'timeout-unknown');
    assert.equal(inputs, 1);
  }
});

test('the default sink path retains its historical shared-record behavior', async () => {
  let sinkRecord;
  const f = boundedSinkFixture(record => { sinkRecord = record; });
  const observed = await f.recorder.observe(window);
  assert.equal(sinkRecord, observed.record);
  assert.equal(observed.logStatus, 'written');
});

test('audit gate requires an explicit bounded sink and rejects invalid options', () => {
  const sky = { get_window_state: async () => ({}), click: async () => {}, press_key: async () => {} };
  for (const config of [{requireAudit:true}, {requireAudit:true,sink:async()=>{}}, {requireAudit:true,sinkTimeoutMs:10}]) {
    assert.throws(() => createSkySessionRecorder({sky,...config}), /explicit sink and sinkTimeoutMs/);
  }
  for (const requireAudit of [null, 0, 'true']) {
    assert.throws(() => createSkySessionRecorder({sky,requireAudit}), /must be a boolean/);
  }
  assert.equal(createSkySessionRecorder({sky}).isAuditLocked(), false);
});

function auditFixture(sink) {
  const calls=[];
  let capture=0;
  const sky = {
    async get_window_state() { calls.push('observe'); return {window, accessibility:{tree:'fixture'}, screenshots:[{id:`a${++capture}`,width:800,height:600}]}; },
    async click() { calls.push('click'); },
    async press_key() { calls.push('key'); },
  };
  return { recorder:createSkySessionRecorder({sky,sink,sinkTimeoutMs:10,requireAudit:true}), calls };
}

test('observation audit failure locks both input methods before any input, including after fresh observation', async () => {
  let fail=true;
  const f=auditFixture(async () => {if(fail)throw new Error('audit sink failed');});
  const first=await f.recorder.observe(window);
  assert.equal(first.logStatus,'failed');
  assert.equal(first.record.observationUsable,true); // Capture-time status, before sink failure.
  assert.equal(first.auditLocked,true); // Return-time status prohibits use of that observation.
  assert.equal(f.recorder.isAuditLocked(),true);
  await assert.rejects(f.recorder.click({state:first.state,element_index:1}), error => error.auditLocked && !error.inputAttempted);
  fail=false;
  f.recorder.invalidate();
  const second=await f.recorder.observe(window);
  assert.equal(second.logStatus,'written');
  assert.equal(second.record.observationUsable,false); // Captured after the sticky lock.
  assert.equal(second.auditLocked,true);
  assert.equal(f.recorder.isAuditLocked(),true);
  await assert.rejects(f.recorder.pressKey({state:second.state,key:'Escape'}), error => error.auditLocked && error.inputOutcome==='not-attempted');
  assert.deepEqual(f.calls,['observe','observe']);
});

test('timed-out post-input log keeps acknowledged outcome and locks future input even after late completion', async () => {
  const late=deferredSink(); let writes=0;
  const f=auditFixture(() => ++writes===1 ? undefined : late.promise);
  const first=await f.recorder.observe(window);
  const action=await f.recorder.click({state:first.state,element_index:1});
  assert.equal(action.logStatus,'timeout-unknown');
  assert.equal(action.record.observationUsable,true); // Refresh happened before the timeout.
  assert.equal(action.auditLocked,true);
  assert.equal(action.record.inputAttempted,true);
  assert.equal(action.record.inputOutcome,'api-acknowledged');
  assert.equal(f.recorder.isAuditLocked(),true);
  await assert.rejects(f.recorder.pressKey({state:action.state,key:'Escape'}), error => error.auditLocked && !error.inputAttempted);
  late.resolve(); await late.promise; await Promise.resolve();
  const after=await f.recorder.observe(window);
  assert.equal(after.logStatus,'written');
  assert.equal(after.record.observationUsable,false);
  assert.equal(after.auditLocked,true);
  await assert.rejects(f.recorder.click({state:after.state,element_index:1}), error => error.auditLocked && !error.inputAttempted);
  assert.deepEqual(f.calls,['observe','click','observe','observe']);
  assert.equal(action.record.inputOutcome,'api-acknowledged');
});

test('pending observation timeout cannot re-enable input after invalidation and late sink rejection', async () => {
  const late=deferredSink();
  const f=auditFixture(() => late.promise);
  const pending=f.recorder.observe(window);
  f.recorder.invalidate();
  const result=await pending;
  assert.equal(result.logStatus,'timeout-unknown');
  assert.equal(f.recorder.isAuditLocked(),true);
  late.reject(new Error('late')); await late.promise.catch(()=>{}); await Promise.resolve();
  await assert.rejects(f.recorder.pressKey({state:result.state,key:'Escape'}), error => error.auditLocked && !error.inputAttempted);
  assert.deepEqual(f.calls,['observe']);
});

test('fully written audit permits normal input, and concurrent action is refused while observation is pending', async () => {
  const late=deferredSink(); let writes=0;
  const f=auditFixture(() => ++writes===1 ? late.promise : undefined);
  const pending=f.recorder.observe(window);
  await assert.rejects(f.recorder.pressKey({state:{},key:'Escape'}), /busy/);
  late.resolve();
  const observed=await pending;
  assert.equal(observed.logStatus,'written');
  assert.equal(observed.auditLocked,false);
  const result=await f.recorder.pressKey({state:observed.state,key:'Escape'});
  assert.equal(result.logStatus,'written');
  assert.equal(result.auditLocked,false);
  assert.equal(result.record.inputOutcome,'api-acknowledged');
  assert.equal(f.recorder.isAuditLocked(),false);
  assert.deepEqual(f.calls,['observe','key','observe']);
});

test('never-settling observation sink locks input and later observations report blocked-pending', async () => {
  const never=deferredSink(); let writes=0;
  const f=auditFixture(() => {writes++; return never.promise;});
  const first=await f.recorder.observe(window);
  assert.equal(first.logStatus,'timeout-unknown');
  const second=await f.recorder.observe(window);
  assert.equal(second.logStatus,'blocked-pending');
  assert.equal(writes,1);
  await assert.rejects(f.recorder.click({state:second.state,element_index:1}), error => error.auditLocked && !error.inputAttempted);
  assert.deepEqual(f.calls,['observe','observe']);
  never.resolve(); await never.promise;
});

test('an input error remains unknown when failure logging times out and locks subsequent inputs', async () => {
  const pending=deferredSink(); let writes=0, attempts=0;
  const sky={ async get_window_state(){return {window,accessibility:{},screenshots:[]};}, async click(){attempts++;throw new Error('input unknown');}, async press_key(){attempts++;} };
  const recorder=createSkySessionRecorder({sky,requireAudit:true,sinkTimeoutMs:10,sink:()=>++writes===1?undefined:pending.promise});
  const observed=await recorder.observe(window);
  await assert.rejects(recorder.click({state:observed.state,element_index:1}), error => {
    assert.equal(error.logStatus,'timeout-unknown');
    assert.equal(error.inputAttempted,true);
    assert.equal(error.inputOutcome,'unknown');
    assert.equal(error.record.failurePhase,'input');
    return true;
  });
  assert.equal(recorder.isAuditLocked(),true);
  await assert.rejects(recorder.pressKey({state:observed.state,key:'Escape'}),error=>error.auditLocked && !error.inputAttempted);
  assert.equal(attempts,1);
  pending.resolve(); await pending.promise;
});

test('capture-time usability and return-time audit lock remain distinct when a write completes late', async () => {
  const late=deferredSink(); const snapshots=[]; let writes=0;
  const f=auditFixture(record=>{snapshots.push(record); return ++writes===1 ? late.promise : undefined;});
  const first=await f.recorder.observe(window);
  assert.equal(first.record.observationUsable,true);
  assert.equal(first.logStatus,'timeout-unknown');
  assert.equal(first.auditLocked,true);
  assert.equal(snapshots[0].observationUsable,true); // Snapshot sent before timeout; not proof of persistence.
  late.resolve(); await late.promise; await Promise.resolve();
  const second=await f.recorder.observe(window);
  assert.equal(second.record.observationUsable,false);
  assert.equal(second.auditLocked,true);
  assert.equal(snapshots[1].observationUsable,false);
  await assert.rejects(f.recorder.pressKey({state:second.state,key:'Escape'}),error=>error.auditLocked && !error.inputAttempted);
});

test('default recorder results do not gain opt-in audit status', async () => {
  const f=fixture();
  const observed=await f.recorder.observe(window);
  assert.equal(Object.hasOwn(observed,'auditLocked'),false);
  const action=await f.recorder.pressKey({state:observed.state,key:'Escape'});
  assert.equal(Object.hasOwn(action,'auditLocked'),false);
});
