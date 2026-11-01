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
  assert.deepEqual(result.failuresByPhase, {observe:1,input:1,refresh:0});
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
