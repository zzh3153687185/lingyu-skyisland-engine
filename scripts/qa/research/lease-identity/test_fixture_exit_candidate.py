import json
import unittest
from copy import deepcopy
from datetime import datetime, timedelta, timezone

from fixture_exit_candidate import UnsafeSession, parse_limited_evidence, prepare_fixture_exit


class FixtureExitTests(unittest.TestCase):
    def setUp(self):
        self.sessions = r'D:\isolated-qa\.dev-studio\sessions'
        self.root = self.sessions + r'\20261115-010000-' + 'c' * 32
        self.now = datetime(2026, 11, 15, 1, 0, tzinfo=timezone.utc)
        self.metadata = {'schemaVersion': 1, 'version': 'dawn', 'contentMode': 'dawn',
            'runtimeDirectory': self.root + r'\runtime',
            'sessionId': 'a' * 32, 'processId': 1234, 'token': 'F' * 64}
        self.state = {
            'schemaVersion': 1, 'timestampUtc': self.now.isoformat(),
            'sessionId': 'a' * 32, 'processId': 1234, 'status': 'running', 'version': 'dawn',
            'inspectors': {'dawn': {'runKind': 'developer', 'isFixture': True,
                'buildConfiguration': 'Debug',
                'savePath': self.root + r'\runtime\Profiles\Dawn\developer\journey.json'}}}
        self.request = 'b' * 32

    def call(self, metadata=None, state=None, pid=1234, root=None, sessions=None, request=None, now=None):
        return prepare_fixture_exit(self.metadata if metadata is None else metadata,
                                    self.state if state is None else state,
                                    pid, self.root if root is None else root,
                                    self.sessions if sessions is None else sessions,
                                    self.request if request is None else request,
                                    self.now if now is None else now)

    def test_confirmed_fixture_has_protocol_shape(self):
        result = json.loads(self.call())
        self.assertEqual(result, {'sessionId': 'a' * 32, 'token': 'F' * 64, 'id': 'b' * 32,
                                  'type': 'exit', 'payload': {'nodeId': None}})

    def test_disagreeing_identity_is_rejected(self):
        for key, value in [('sessionId', 'c' * 32), ('processId', 999),
                           ('status', 'exited'), ('version', 'engine'), ('schemaVersion', 999)]:
            with self.subTest(key=key):
                state = deepcopy(self.state)
                state[key] = value
                with self.assertRaises(UnsafeSession):
                    self.call(state=state)

    def test_normal_release_and_unconfirmed_fixture_are_rejected(self):
        for key, value in [('runKind', 'normal'), ('isFixture', False),
                           ('isFixture', 1), ('buildConfiguration', 'Release')]:
            with self.subTest(key=key):
                state = deepcopy(self.state)
                state['inspectors']['dawn'][key] = value
                with self.assertRaises(UnsafeSession):
                    self.call(state=state)

    def test_save_outside_session_or_with_traversal_is_rejected(self):
        for path in [r'D:\ordinary\journey.json',
                     self.root + r'\runtime\Profiles\Dawn\developer\..\normal\journey.json',
                     self.root + r'\runtime\Profiles\Dawn\developer\other.json',
                     self.root + r'\runtime\Profiles\Dawn\developer\journey.json:stream',
                     r'journey.json']:
            with self.subTest(path=path):
                state = deepcopy(self.state)
                state['inspectors']['dawn']['savePath'] = path
                with self.assertRaises(UnsafeSession):
                    self.call(state=state)

    def test_invalid_request_and_pid_rejected(self):
        for pid, request in [(True, self.request), (0, self.request), (1234, '../escape')]:
            with self.subTest(pid=pid, request=request):
                with self.assertRaises(UnsafeSession):
                    self.call(pid=pid, request=request)

        metadata = {**self.metadata, 'processId': True}
        state = {**self.state, 'processId': True}
        with self.assertRaises(UnsafeSession):
            self.call(metadata=metadata, state=state, pid=1)

    def test_metadata_mismatch_is_rejected(self):
        for key, value in [('schemaVersion', 999), ('version', 'engine'), ('contentMode', 'other'),
                           ('runtimeDirectory', r'D:\unrelated'), ('token', 'private'), ('token', 'f' * 64)]:
            with self.subTest(key=key):
                with self.assertRaises(UnsafeSession):
                    self.call(metadata={**self.metadata, key: value})

    def test_stale_future_and_invalid_state_times_are_rejected(self):
        for timestamp in [(self.now - timedelta(seconds=6)).isoformat(),
                          (self.now + timedelta(seconds=2)).isoformat(),
                          '2026-11-15T01:00:00', 'invalid', None]:
            with self.subTest(timestamp=timestamp):
                with self.assertRaises(UnsafeSession):
                    self.call(state={**self.state, 'timestampUtc': timestamp})

    def test_inconsistent_or_network_roots_are_rejected(self):
        for root, sessions in [('D:/', self.sessions),
                               (self.root, r'D:\other\.dev-studio\sessions'),
                               (r'D:\NUL\.dev-studio\sessions\20261115-010000-' + 'c' * 32,
                                r'D:\NUL\.dev-studio\sessions'),
                               (r'D:\bad?component\.dev-studio\sessions\20261115-010000-' + 'c' * 32,
                                r'D:\bad?component\.dev-studio\sessions'),
                               (r'\\server\share\.dev-studio\sessions\20261115-010000-' + 'c' * 32,
                                r'\\server\share\.dev-studio\sessions')]:
            with self.subTest(root=root):
                metadata = {**self.metadata, 'runtimeDirectory': root + r'\runtime'}
                state = deepcopy(self.state)
                state['inspectors']['dawn']['savePath'] = root + r'\runtime\Profiles\Dawn\developer\journey.json'
                with self.assertRaises(UnsafeSession):
                    self.call(metadata=metadata, state=state, root=root, sessions=sessions)

    def test_safe_exception_never_contains_token(self):
        with self.assertRaises(UnsafeSession) as caught:
            self.call(metadata={**self.metadata, 'version': 'engine'})
        self.assertNotIn(self.metadata['token'], str(caught.exception))

    def test_bounded_parser_rejects_ambiguous_and_invalid_evidence(self):
        cases = [b'{"pid":1,"pid":2}', b'{"nested":{"x":1,"x":2}}',
                 b'{"number":NaN}', b'{"number":1e999}', b'{"nested":{"n":-1e999}}',
                 b'[]', b'\xff', b'{' + b' ' * 65536 + b'}']
        for evidence in cases:
            with self.subTest(length=len(evidence)):
                with self.assertRaises(UnsafeSession):
                    parse_limited_evidence(evidence)
        self.assertEqual(parse_limited_evidence(b'{"pid":1}'), {'pid': 1})
        fake_secret = b'SYNTHETIC_SECRET_NOT_REAL'
        with self.assertRaises(UnsafeSession) as caught:
            parse_limited_evidence(b'{"token":"' + fake_secret + b'", invalid}')
        self.assertNotIn(fake_secret.decode(), str(caught.exception))
        self.assertIsNone(caught.exception.__context__)

    def test_parser_depth_limit_and_quoted_brackets(self):
        at_limit = b'{"x":' + b'[' * 31 + b'0' + b']' * 31 + b'}'
        over_limit = b'{"x":' + b'[' * 32 + b'0' + b']' * 32 + b'}'
        self.assertIn('x', parse_limited_evidence(at_limit))
        with self.assertRaises(UnsafeSession):
            parse_limited_evidence(over_limit)
        quoted = json.dumps({'text': '[' * 100 + '\\"' + ']' * 100}).encode()
        self.assertIn('text', parse_limited_evidence(quoted))

    def test_missing_evidence_or_token_rejected(self):
        for metadata, state in [({}, self.state), (self.metadata, {}),
                                ({**self.metadata, 'token': ''}, self.state)]:
            with self.subTest(metadata=bool(metadata), state=bool(state)):
                with self.assertRaises(UnsafeSession):
                    self.call(metadata=metadata, state=state)


if __name__ == '__main__':
    unittest.main()
