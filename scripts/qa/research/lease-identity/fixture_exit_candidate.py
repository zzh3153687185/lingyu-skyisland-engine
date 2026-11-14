"""Research-only protocol preparation; NOT a process watchdog or launcher.

Do not call against a real session until OS process identity binding, independent
watcher lifecycle, recovery behaviour, and review have been implemented and tested.
The function deliberately does not read process state or send commands by itself.
"""
from __future__ import annotations

import json
import math
import re
from datetime import datetime, timedelta, timezone
from pathlib import PureWindowsPath


class UnsafeSession(ValueError):
    pass


def parse_limited_evidence(data: bytes) -> dict:
    """Parse a bounded JSON object; standard error text omits raw evidence.

    Never log exception objects, tracebacks, frames, or input bytes: callers or
    outer exception contexts can still retain the session token.
    """
    if not isinstance(data, bytes) or len(data) > 65536:
        raise UnsafeSession('invalid or oversized evidence')

    # Bound structural depth before invoking the recursive JSON parser. Brackets
    # inside quoted strings, including escaped quotes and slashes, do not count.
    depth = 0
    quoted = False
    escaped = False
    for byte in data:
        if quoted:
            if escaped:
                escaped = False
            elif byte == 92:
                escaped = True
            elif byte == 34:
                quoted = False
        elif byte == 34:
            quoted = True
        elif byte in (91, 123):
            depth += 1
            if depth > 32:
                raise UnsafeSession('evidence nesting exceeds limit')
        elif byte in (93, 125):
            depth -= 1
            if depth < 0:
                raise UnsafeSession('invalid evidence JSON')

    def unique_object(pairs):
        result = {}
        for key, value in pairs:
            if key in result:
                raise UnsafeSession('duplicate evidence key')
            result[key] = value
        return result

    def invalid_number(_):
        raise UnsafeSession('non-finite evidence number')

    def finite_float(text):
        value = float(text)
        if not math.isfinite(value):
            raise UnsafeSession('non-finite evidence number')
        return value

    invalid = False
    try:
        result = json.loads(data.decode('utf-8-sig'), object_pairs_hook=unique_object,
                            parse_constant=invalid_number, parse_float=finite_float)
    except (UnicodeError, ValueError, RecursionError):
        invalid = True
    if invalid:
        del data
        raise UnsafeSession('invalid evidence JSON')
    if not isinstance(result, dict):
        raise UnsafeSession('evidence must be an object')
    return result


def prepare_fixture_exit(metadata: dict, state: dict, expected_pid: int,
                         session_directory: str, sessions_directory: str,
                         request_id: str, now: datetime) -> bytes:
    """Produce protocol JSON only if explicit fixture evidence is consistent.

    This is a pure validation candidate: no file creation, no OS identity proof,
    no claim that an exit request will actually save or terminate anything.
    """
    if not isinstance(expected_pid, int) or isinstance(expected_pid, bool) or expected_pid <= 0:
        raise UnsafeSession('invalid expected process ID')
    if not isinstance(request_id, str) or not re.fullmatch(r'[0-9a-f]{32}', request_id):
        raise UnsafeSession('invalid request ID')
    if not isinstance(metadata, dict) or not isinstance(state, dict):
        raise UnsafeSession('missing session data')
    sid = metadata.get('sessionId')
    token = metadata.get('token')
    if not isinstance(sid, str) or not re.fullmatch(r'[0-9a-f]{32}', sid):
        raise UnsafeSession('invalid session ID')
    if not isinstance(token, str) or not re.fullmatch(r'[0-9A-F]{64}', token):
        raise UnsafeSession('invalid session token')
    if (type(metadata.get('schemaVersion')) is not int or metadata.get('schemaVersion') != 1
            or type(state.get('schemaVersion')) is not int or state.get('schemaVersion') != 1
            or metadata.get('version') != 'dawn' or metadata.get('contentMode') != 'dawn'
            or type(metadata.get('processId')) is not int or type(state.get('processId')) is not int
            or metadata.get('processId') != expected_pid or state.get('processId') != expected_pid
            or state.get('sessionId') != sid or state.get('version') != 'dawn'
            or state.get('status') != 'running'):
        raise UnsafeSession('session identity or state mismatch')
    try:
        if not isinstance(now, datetime) or now.tzinfo is None or now.utcoffset() is None:
            raise ValueError('current time must be timezone-aware')
        timestamp = state.get('timestampUtc')
        if not isinstance(timestamp, str):
            raise ValueError('state timestamp must be a string')
        observed = datetime.fromisoformat(timestamp.replace('Z', '+00:00'))
        if observed.tzinfo is None or observed.utcoffset() is None:
            raise ValueError('state timestamp must be timezone-aware')
        age = now.astimezone(timezone.utc) - observed.astimezone(timezone.utc)
        if age < -timedelta(seconds=1) or age > timedelta(seconds=5):
            raise ValueError('state timestamp outside sampling window')
    except (ValueError, OverflowError):
        raise UnsafeSession('state time not confirmed') from None
    inspectors = state.get('inspectors')
    dawn = inspectors.get('dawn') if isinstance(inspectors, dict) else None
    if (not isinstance(dawn, dict) or dawn.get('runKind') != 'developer'
            or dawn.get('buildConfiguration') != 'Debug' or dawn.get('isFixture') is not True):
        raise UnsafeSession('not a confirmed Debug developer fixture')
    if (not isinstance(session_directory, str) or not isinstance(sessions_directory, str)
            or not isinstance(metadata.get('runtimeDirectory'), str)
            or not isinstance(dawn.get('savePath'), str)):
        raise UnsafeSession('invalid session or save path')
    root = PureWindowsPath(session_directory)
    sessions = PureWindowsPath(sessions_directory)
    runtime = PureWindowsPath(metadata['runtimeDirectory'])
    save = PureWindowsPath(dawn['savePath'])
    for path in (root, sessions, runtime, save):
        if (not path.is_absolute() or not re.fullmatch(r'[A-Za-z]:', path.drive)
                or '..' in path.parts or any(':' in part for part in path.parts[1:])):
            raise UnsafeSession('paths must be local, absolute and contain no traversal or streams')
        for part in path.parts[1:]:
            stem = part.split('.', 1)[0].upper()
            if (part.endswith((' ', '.')) or any(ord(c) < 32 or c in '<>:"|?*' for c in part)
                    or stem in {'CON', 'PRN', 'AUX', 'NUL'}
                    or re.fullmatch(r'(COM|LPT)[1-9¹²³]', stem)):
                raise UnsafeSession('path contains an unsafe Windows component')
    if (sessions.name.lower() != 'sessions' or sessions.parent.name.lower() != '.dev-studio'
            or root.parent != sessions
            or not re.fullmatch(r'\d{8}-\d{6}-[0-9a-f]{32}', root.name)
            or runtime != root / 'runtime'
            or save != root / 'runtime' / 'Profiles' / 'Dawn' / 'developer' / 'journey.json'):
        raise UnsafeSession('session, runtime or exact fixture save path mismatch')
    command = {'sessionId': sid, 'token': token, 'id': request_id,
               'type': 'exit', 'payload': {'nodeId': None}}
    return json.dumps(command, ensure_ascii=True, separators=(',', ':')).encode('utf-8')
