import test from 'node:test';
import assert from 'node:assert/strict';
import { summarize, parseSession } from './summarize-sky-session.mjs';
import { mkdtemp, writeFile, unlink, rmdir } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { spawnSync } from 'node:child_process';
import { createSkySessionRecorder } from './sky-session-recorder.mjs';

test('counts relevant samples, missing data and failed phases without leaking payload', () => {
  const records = [
    { schemaVersion:2, sequence:1, kind:'observe', outcome:'observed', observeMs:8, capture:{url:'secret-image'} },
    { schemaVersion:2, sequence:2, kind:'click', outcome:'refreshed', decisionGapMs:50, inputApiMs:4, refreshMs:6 },
    { schemaVersion:2, sequence:3, kind:'click', outcome:'unknown', failurePhase:'input', decisionGapMs:10, inputApiMs:7, refreshMs:null },
    { schemaVersion:2, sequence:4, kind:'observe', outcome:'unknown', failurePhase:'observe', observeMs:12 },
  ];
  const result = summarize(records);
  assert.deepEqual(result.durations.observeMs, {count:2, unknown:0, median:10, min:8, max:12});
  assert.deepEqual(result.durations.decisionGapMs, {count:2, unknown:0, median:30, min:10, max:50});
  assert.deepEqual(result.durations.refreshMs, {count:1, unknown:1, median:6, min:6, max:6});
  assert.equal(result.unknownOutcome, 2);
  assert.deepEqual(result.failuresByPhase, {observe:1,input:1,refresh:0,clock:0});
  assert.equal(JSON.stringify(result).includes('secret-image'), false);
});

test('handles JSON array and JSONL without mixing recorder sessions', () => {
  const line = JSON.stringify({schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observeMs:0});
  assert.equal(summarize(parseSession(line)).durations.observeMs.median, 0);
  assert.equal(summarize(parseSession('['+line+']')).recordCount, 1);
  assert.throws(() => summarize(parseSession(line+'\n'+line)), /mixed/);
  assert.throws(() => summarize([{schemaVersion:1,sequence:1,kind:'observe'}]), /schema-2/);
});

test('invalid timing values remain unknown rather than being coerced to zero', () => {
  const summary = summarize([{schemaVersion:2,sequence:1,kind:'pressKey',outcome:'unknown',
    decisionGapMs:null,inputApiMs:'5',refreshMs:-1}]);
  assert.deepEqual(summary.durations.inputApiMs, {count:0,unknown:1,median:null,min:null,max:null});
  assert.equal(summary.durations.refreshMs.unknown, 1);
});

test('known pre-input rejections are separate from unknown or failed input outcomes', () => {
  const records = [
    {schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observationUsable:true},
    {schemaVersion:2,sequence:2,kind:'click',outcome:'rejected-before-input',inputAttempted:false,inputOutcome:'not-attempted',observationSequence:1,rejectionReason:'stale-observation',decisionGapMs:21,maxDecisionGapMs:20},
    {schemaVersion:2,sequence:3,kind:'click',outcome:'unknown',inputAttempted:true,inputOutcome:'unknown',failurePhase:'input'},
    {schemaVersion:2,sequence:4,kind:'pressKey',outcome:'rejected-before-input',inputAttempted:true,inputOutcome:'unknown'},
  ];
  const result = summarize(records);
  assert.equal(result.rejectedBeforeInput, 1);
  assert.equal(result.unknownOutcome, 2);
  assert.equal(result.failuresByPhase.input, 1);
});

test('contradictory rejection metadata is unknown instead of an accepted refusal', () => {
  for (const conflicting of [
    {failurePhase:'input'}, {failurePhase:'refresh'}, {failurePhase:'clock'},
    {inputApiMs:0}, {refreshMs:0}, {inputEndedAtUtc:'2026-01-01T00:00:00Z'},
    {inputEndedMonotonicMs:0}, {capture:{}}, {observationUsable:true},
  ]) {
    const record = {schemaVersion:2,sequence:1,kind:'click',outcome:'rejected-before-input',inputAttempted:false,inputOutcome:'not-attempted',rejectionReason:'stale-observation',decisionGapMs:2,maxDecisionGapMs:1,...conflicting};
    const result = summarize([record]);
    assert.equal(result.rejectedBeforeInput, 0, JSON.stringify(conflicting));
    assert.equal(result.unknownOutcome, 1, JSON.stringify(conflicting));
  }
});

test('reject reasons, measured gaps and thresholds must agree', () => {
  const base = {schemaVersion:2,sequence:1,kind:'click',outcome:'rejected-before-input',inputAttempted:false,inputOutcome:'not-attempted'};
  const contradictions = [
    {rejectionReason:'stale-observation',decisionGapMs:1,maxDecisionGapMs:5},
    {rejectionReason:'stale-observation',decisionGapMs:5,maxDecisionGapMs:5},
    {rejectionReason:'stale-observation',decisionGapMs:null,maxDecisionGapMs:5},
    {rejectionReason:'stale-observation',decisionGapMs:6},
    {rejectionReason:'stale-observation',decisionGapMs:6,maxDecisionGapMs:-1},
    {rejectionReason:'decision-gap-unknown',decisionGapMs:6,maxDecisionGapMs:5},
    {rejectionReason:'decision-gap-unknown',decisionGapMs:null},
    {rejectionReason:'clock-unavailable',decisionGapMs:null,maxDecisionGapMs:null,startedAtUtc:null},
    {rejectionReason:'clock-unavailable',decisionGapMs:1,startedAtUtc:'',startedMonotonicMs:2},
    {decisionGapMs:6,maxDecisionGapMs:5},
  ];
  for (const detail of contradictions) {
    const result = summarize([{...base,...detail}]);
    assert.equal(result.rejectedBeforeInput, 0, JSON.stringify(detail));
    assert.equal(result.unknownOutcome, 1, JSON.stringify(detail));
  }
  for (const detail of [
    {rejectionReason:'stale-observation',decisionGapMs:6,maxDecisionGapMs:5},
    {rejectionReason:'decision-gap-unknown',decisionGapMs:null,maxDecisionGapMs:5},
    {rejectionReason:'clock-unavailable',decisionGapMs:null,startedMonotonicMs:null},
    {rejectionReason:'clock-unavailable',decisionGapMs:2,startedAtUtc:null},
  ]) {
    const result = summarize([{...base,...detail}]);
    assert.equal(result.rejectedBeforeInput, 1, JSON.stringify(detail));
    assert.equal(result.unknownOutcome, 0, JSON.stringify(detail));
  }
});

test('distinguishes unusable and missing observation flags on completed observations', () => {
  const records = [
    {schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observationUsable:false},
    {schemaVersion:2,sequence:2,kind:'click',outcome:'refreshed',observationUsable:true},
    {schemaVersion:2,sequence:3,kind:'observe',outcome:'observed'},
    {schemaVersion:2,sequence:4,kind:'observe',outcome:'unknown',observationUsable:false},
  ];
  const result = summarize(records);
  assert.deepEqual(result.observationUsability, {usable:1,unusable:1,unknown:1});
  assert.equal(result.unknownOutcome, 1);
});

test('identifies source links only when a usable earlier observation is present', () => {
  const records = [
    {schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observationUsable:true},
    {schemaVersion:2,sequence:2,kind:'click',outcome:'refreshed',observationSequence:1,observationUsable:false},
    {schemaVersion:2,sequence:3,kind:'click',outcome:'unknown',observationSequence:2},
    {schemaVersion:2,sequence:4,kind:'pressKey',outcome:'refreshed',observationSequence:7},
    {schemaVersion:2,sequence:5,kind:'click',outcome:'unknown'},
  ];
  assert.deepEqual(summarize(records).sourceObservationLink, {resolved:1,unresolved:2,unavailable:1});
  assert.deepEqual(summarize(records).sourceWindowConsistency, {'matching-fields':0,conflicting:0,unknown:4});
});

test('reports known window contradictions without treating incomplete evidence as a match', () => {
  const source = {schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observationUsable:true,
    window:{id:42,appBasename:'game.exe'}};
  const cases = [
    [{id:42,appBasename:'game.exe'}, 'matching-fields'],
    [{id:43,appBasename:'game.exe'}, 'conflicting'],
    [{id:42,appBasename:'studio.exe'}, 'conflicting'],
    [{id:43}, 'conflicting'],
    [{appBasename:'studio.exe'}, 'conflicting'],
    [{id:42}, 'unknown'],
    [{appBasename:'game.exe'}, 'unknown'],
    [{id:'42',appBasename:'game.exe'}, 'unknown'],
    [{id:42,appBasename:''}, 'unknown'],
    [null, 'unknown'],
  ];
  for (const [window, expected] of cases) {
    const action = {schemaVersion:2,sequence:2,kind:'click',outcome:'unknown',observationSequence:1,window};
    const summary = summarize([source, action]);
    assert.deepEqual(summary.sourceObservationLink, {resolved:1,unresolved:0,unavailable:0});
    assert.equal(summary.sourceWindowConsistency[expected], 1, JSON.stringify(window));
    assert.equal(Object.values(summary.sourceWindowConsistency).reduce((a,b)=>a+b,0), 1);
    assert.equal(JSON.stringify(summary).includes('game.exe'), false);
  }
});

test('unresolved or absent observations cannot establish matching window fields', () => {
  const window = {id:42,appBasename:'game.exe'};
  const records = [
    {schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observationUsable:false,window},
    {schemaVersion:2,sequence:2,kind:'click',outcome:'unknown',observationSequence:1,window},
    {schemaVersion:2,sequence:3,kind:'click',outcome:'unknown',observationSequence:99,window},
    {schemaVersion:2,sequence:4,kind:'click',outcome:'unknown',window},
  ];
  assert.deepEqual(summarize(records).sourceWindowConsistency, {'matching-fields':0,conflicting:0,unknown:3});
});

test('warns when a recorded newer observation supersedes an input source', () => {
  const records = [
    {schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observationUsable:true},
    {schemaVersion:2,sequence:2,kind:'click',outcome:'refreshed',observationSequence:1,observationUsable:true},
    {schemaVersion:2,sequence:3,kind:'click',outcome:'refreshed',observationSequence:1,observationUsable:true},
    {schemaVersion:2,sequence:4,kind:'click',outcome:'refreshed',observationSequence:3,observationUsable:true},
  ];
  const result = summarize(records);
  assert.equal(result.supersededSourceWarnings, 1);
  assert.deepEqual(result.sourceObservationLink, {resolved:3,unresolved:0,unavailable:0});
});

test('summarizes records produced by the real schema-2 recorder', async () => {
  const records = [];
  const window = {id:42,app:'process:mock.exe'};
  let tick = 0;
  const sky = {
    get_window_state: async () => { tick += 3; return {window,accessibility:{}}; },
    click: async () => {tick += 2;}, press_key: async () => {tick += 2;},
  };
  const recorder = createSkySessionRecorder({sky,clock:{utcNow:()=>'',monotonicNow:()=>tick},sink:r=>records.push(r)});
  const observed = await recorder.observe(window, {include_text:true});
  tick += 10;
  await recorder.click({state:observed.state,element_index:0});
  const result = summarize(records);
  assert.equal(result.durations.observeMs.median, 3);
  assert.equal(result.durations.decisionGapMs.median, 10);
  assert.equal(result.durations.inputApiMs.median, 2);
  assert.equal(result.durations.refreshMs.median, 3);
  assert.deepEqual(result.sourceObservationLink, {resolved:1,unresolved:0,unavailable:0});
});

test('summarizes a real recorder rejection without reporting an input failure', async () => {
  const records = [];
  const window = {id:42,app:'process:mock.exe'};
  let tick = 0;
  let inputs = 0;
  const sky = {
    get_window_state: async () => ({window,accessibility:{}}),
    click: async () => {inputs++;}, press_key: async () => {inputs++;},
  };
  const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:3,clock:{utcNow:()=>'',monotonicNow:()=>tick},sink:r=>records.push(r)});
  const observed = await recorder.observe(window);
  tick = 4;
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), /no input was attempted/);
  const result = summarize(records);
  assert.equal(inputs, 0);
  assert.equal(result.rejectedBeforeInput, 1);
  assert.equal(result.unknownOutcome, 0);
  assert.equal(result.failuresByPhase.input, 0);
  assert.equal(result.durations.decisionGapMs.median, 4);
  assert.equal(result.durations.inputApiMs.count, 0);
});

test('summarizes guarded post-input clock rollback as unknown clock phase with acknowledged input', async () => {
  const records = [];
  const window = {id:42,app:'process:mock.exe'};
  const times = [0, 1, 2, 1, 2];
  let inputs = 0;
  const sky = {get_window_state:async()=>({window,accessibility:{}}),click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
  const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:5,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()},sink:r=>records.push(r)});
  const observed = await recorder.observe(window);
  await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
    assert.equal(error.inputAttempted, true);
    assert.equal(error.inputOutcome, 'api-acknowledged');
    return true;
  });
  const result = summarize(records);
  assert.equal(inputs, 1);
  assert.equal(result.rejectedBeforeInput, 0);
  assert.equal(result.unknownOutcome, 1);
  assert.equal(result.failuresByPhase.clock, 1);
  assert.equal(result.failuresByPhase.input, 0);
});

test('summarizes actual unknown-gap and clock-unavailable refusals without inventing a threshold', async () => {
  for (const {times, limit, reason} of [
    {times:[0,1,0],limit:5,reason:'decision-gap-unknown'},
    {times:[0,1,null],limit:undefined,reason:'clock-unavailable'},
  ]) {
    const records = [];
    const window = {id:42,app:'process:mock.exe'};
    let inputs = 0;
    const sky = {get_window_state:async()=>({window,accessibility:{}}),click:async()=>{inputs++;},press_key:async()=>{inputs++;}};
    const recorder = createSkySessionRecorder({sky,maxDecisionGapMs:limit,clock:{utcNow:()=>'',monotonicNow:()=>times.shift()},sink:r=>records.push(r)});
    const observed = await recorder.observe(window);
    await assert.rejects(recorder.click({state:observed.state,element_index:0}), error => {
      assert.equal(error.record.rejectionReason, reason);
      assert.equal(error.inputAttempted, false);
      return true;
    });
    const result = summarize(records);
    assert.equal(inputs, 0);
    assert.equal(result.rejectedBeforeInput, 1);
    assert.equal(result.unknownOutcome, 0);
    assert.equal(result.failuresByPhase.input, 0);
  }
});

test('CLI omits private payload and rejects oversized files without echoing the path', async () => {
  const dir = await mkdtemp(join(tmpdir(), 'sky-summary-'));
  const path = join(dir, 'private-session.jsonl');
  const script = fileURLToPath(new URL('./summarize-sky-session.mjs', import.meta.url));
  try {
    await writeFile(path, JSON.stringify({schemaVersion:2,sequence:1,kind:'observe',outcome:'observed',observeMs:2,capture:{url:'secret-payload'}}));
    let run = spawnSync(process.execPath, [script, path], {encoding:'utf8'});
    assert.equal(run.status, 0);
    assert.equal(run.stdout.includes('secret-payload'), false);
    assert.equal(run.stdout.includes(path), false);
    assert.equal(JSON.parse(run.stdout).runs[0].durations.observeMs.median, 2);
    await writeFile(path, Buffer.alloc(4 * 1024 * 1024 + 1, 0x20));
    run = spawnSync(process.execPath, [script, path], {encoding:'utf8'});
    assert.equal(run.status, 1);
    assert.equal(run.stderr.includes(path), false);
  } finally { await unlink(path); await rmdir(dir); }
});
