// Offline summary of one recorder session per file; no screenshot or input data is emitted.
import { open } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';

const actionKinds = new Set(['click', 'pressKey']);
const metrics = {
  observeMs: r => r.kind === 'observe',
  decisionGapMs: r => actionKinds.has(r.kind),
  inputApiMs: r => actionKinds.has(r.kind),
  refreshMs: r => actionKinds.has(r.kind),
};

export function summarize(records) {
  if (!Array.isArray(records) || !records.length) throw new Error('Expected a nonempty session.');
  let previousSequence = 0;
  for (const r of records) {
    if (!r || r.schemaVersion !== 2 || !Number.isSafeInteger(r.sequence) || r.sequence <= previousSequence ||
        (r.kind !== 'observe' && !actionKinds.has(r.kind))) {
      throw new Error('Invalid or mixed schema-2 session; provide one ordered session per file.');
    }
    previousSequence = r.sequence;
  }
  const durations = {};
  for (const [name, applies] of Object.entries(metrics)) {
    const applicable = records.filter(applies);
    const values = applicable.map(r => r[name]).filter(v => typeof v === 'number' && Number.isFinite(v) && v >= 0).sort((a,b) => a-b);
    const middle = Math.floor(values.length / 2);
    durations[name] = {
      count: values.length, unknown: applicable.length - values.length,
      median: values.length ? (values.length % 2 ? values[middle] : (values[middle-1] + values[middle]) / 2) : null,
      min: values.length ? values[0] : null, max: values.length ? values.at(-1) : null,
    };
  }
  const phases = ['observe', 'input', 'refresh', 'clock'];
  const completedObservations = records.filter(r => r.outcome === 'observed' || r.outcome === 'refreshed');
  const bySequence = new Map(records.map(r => [r.sequence, r]));
  const actions = records.filter(r => actionKinds.has(r.kind));
  const validGap = value => typeof value === 'number' && Number.isFinite(value) && value >= 0;
  const validRejectionReason = r => {
    if (r.rejectionReason === 'stale-observation')
      return validGap(r.maxDecisionGapMs) && validGap(r.decisionGapMs) && r.decisionGapMs > r.maxDecisionGapMs;
    if (r.rejectionReason === 'decision-gap-unknown')
      return validGap(r.maxDecisionGapMs) && r.decisionGapMs === null;
    if (r.rejectionReason === 'clock-unavailable')
      return (r.maxDecisionGapMs === undefined || validGap(r.maxDecisionGapMs)) &&
        (r.decisionGapMs === null || validGap(r.decisionGapMs)) &&
        (r.startedAtUtc === null || r.startedMonotonicMs === null);
    return false;
  };
  const knownPreInputRejection = r => actionKinds.has(r.kind) && r.outcome === 'rejected-before-input' &&
    r.inputAttempted === false && r.inputOutcome === 'not-attempted' && r.failurePhase == null &&
    r.inputApiMs == null && r.refreshMs == null && r.inputEndedAtUtc == null &&
    r.inputEndedMonotonicMs == null && r.capture == null && r.observationUsable !== true && validRejectionReason(r);
  const linkState = r => {
    if (!Number.isSafeInteger(r.observationSequence)) return 'unavailable';
    const source = bySequence.get(r.observationSequence);
    return source && source.sequence < r.sequence && source.observationUsable === true &&
      (source.outcome === 'observed' || source.outcome === 'refreshed') ? 'resolved' : 'unresolved';
  };
  // Matching recorded fields are only consistent evidence, not session identity.
  // Preserve legacy link counts while reporting window evidence separately.
  const windowEvidence = r => {
    if (linkState(r) !== 'resolved') return 'unknown';
    const source = bySequence.get(r.observationSequence);
    const a = source.window, b = r.window;
    const validId = v => Number.isSafeInteger(v);
    const validName = v => typeof v === 'string' && v.length > 0;
    const idsKnown = validId(a?.id) && validId(b?.id);
    const namesKnown = validName(a?.appBasename) && validName(b?.appBasename);
    if ((idsKnown && a.id !== b.id) || (namesKnown && a.appBasename !== b.appBasename)) return 'conflicting';
    return idsKnown && namesKnown ? 'matching-fields' : 'unknown';
  };
  // A later usable capture in the same ordered log supersedes an older source.
  // Missing, mixed or unlogged records can still make the session ambiguous.
  let latestCapture = 0;
  let supersededSourceWarnings = 0;
  for (const r of records) {
    if (actionKinds.has(r.kind) && linkState(r) === 'resolved' && r.observationSequence < latestCapture)
      supersededSourceWarnings++;
    if ((r.outcome === 'observed' || r.outcome === 'refreshed') && r.observationUsable === true)
      latestCapture = r.sequence;
  }
  return {
    recordCount: records.length,
    // Failure phases are recorded tool failures, not evidence of game failure.
    failuresByPhase: Object.fromEntries(phases.map(p => [p, records.filter(r => r.failurePhase === p).length])),
    rejectedBeforeInput: actions.filter(knownPreInputRejection).length,
    unknownOutcome: records.filter(r => r.outcome !== 'observed' && r.outcome !== 'refreshed' &&
      !knownPreInputRejection(r)).length,
    observationUsability: {
      usable: completedObservations.filter(r => r.observationUsable === true).length,
      unusable: completedObservations.filter(r => r.observationUsable === false).length,
      unknown: completedObservations.filter(r => typeof r.observationUsable !== 'boolean').length,
    },
    sourceObservationLink: Object.fromEntries(['resolved', 'unresolved', 'unavailable']
      .map(state => [state, actions.filter(r => linkState(r) === state).length])),
    sourceWindowConsistency: Object.fromEntries(['matching-fields', 'conflicting', 'unknown']
      .map(state => [state, actions.filter(r => windowEvidence(r) === state).length])),
    supersededSourceWarnings,
    durations,
  };
}

export function parseSession(text) {
  const trimmed = text.trim();
  if (!trimmed) throw new Error('Expected a nonempty session.');
  return trimmed.startsWith('[') ? JSON.parse(trimmed) : trimmed.split(/\r?\n/).filter(line => line.trim()).map(line => JSON.parse(line));
}

async function main(paths) {
  if (!paths.length) throw new Error('Pass one or more session files.');
  const runs = [];
  for (const path of paths) {
    // Bound memory even if a file grows while it is being read.
    const file = await open(path, 'r');
    try {
      const limit = 4 * 1024 * 1024;
      const bytes = Buffer.allocUnsafe(limit + 1);
      let used = 0;
      while (used < bytes.length) {
        const { bytesRead } = await file.read(bytes, used, bytes.length - used, null);
        if (!bytesRead) break;
        used += bytesRead;
      }
      if (used > limit) throw new Error('Session is too large.');
      runs.push(summarize(parseSession(bytes.toString('utf8', 0, used))));
    } finally { await file.close(); }
  }
  process.stdout.write(JSON.stringify({ unit: 'ms', runs }, null, 2) + '\n');
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  main(process.argv.slice(2)).catch(() => {
    // Do not echo paths, content, input text, or screenshot identifiers in errors.
    process.stderr.write('Could not summarize input; check file access, JSON and schema.\n');
    process.exitCode = 1;
  });
}
