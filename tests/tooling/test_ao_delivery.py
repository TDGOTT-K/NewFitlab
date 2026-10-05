"""Real Git/SQLite tests for the thin import boundary, separate from domain correctness."""
import copy
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[2] / "scripts"))
from ao_delivery import ingest

HERE = Path(__file__).resolve().parent

from workboard.store import Board
from workboard.integration import verify_integration
from workboard.batch_acceptance import accept_batch
from workboard.development import _command, _digest, _artifacts, source_snapshot
from workboard.evidence import run_suite


class DeliveryTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory(dir=Path('C:/Users/23779/AppData/Local/Temp'),
                                                     prefix='delivery-fixture-')
        self.root = Path(self.temporary.name)
        self.git('init', '-q')
        self.git('config', 'user.name', 'AO Fixture')
        self.git('config', 'user.email', 'fixture@localhost')
        self.write('src/part.py', 'version = 1\n')
        self.write('Test.csproj', '<Project Sdk="Microsoft.NET.Sdk"/>\n')
        self.git('add', 'src/part.py', 'Test.csproj')
        self.git('commit', '-qm', 'baseline')
        base = self.git('rev-parse', 'HEAD')
        self.write('src/part.py', 'version = 2\n')
        self.git('add', 'src/part.py')
        self.git('commit', '-qm', 'production')
        production = self.git('rev-parse', 'HEAD')
        self.write('tests/test_part.py', 'assert version == 2\n')
        self.git('add', 'tests/test_part.py')
        self.git('commit', '-qm', 'independent test')
        combined = self.git('rev-parse', 'HEAD')
        self.delivery = {'task': 'T175', 'base': base, 'production_head': production,
                         'test_base': production, 'test_head': combined, 'head': combined,
                         'producer': 'ao-producer', 'tester': 'ao-tester',
                         'production_session': 'ao-production-5', 'test_session': 'ao-test-6',
                         'test_receipts': []}
        self.task = {'id': 'T175', 'coordination': 'ao', 'read': [], 'write': ['src/', 'tests/'], 'card': 'card.md',
                     'outputs': ['src/part.py', 'tests/test_part.py'], 'suites': ['build'], 'depends': [],
                     'kind': 'execution'}
        self.board = Board(self.root, self.root / '.git/acceptance.sqlite3')
        self.make_receipt(self.delivery)

    def tearDown(self):
        self.board.close()
        self.temporary.cleanup()

    def git(self, *argv):
        return subprocess.check_output(['git', '-C', str(self.root), *argv], stderr=subprocess.PIPE).decode().strip()

    def write(self, name, value):
        path = self.root / name
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(value, encoding='utf-8')

    def make_receipt(self, delivery, counts=None):
        # Protocol specimens exercise the existing proof reader, not real domain test evidence.
        relative = 'artifacts/probes/' + delivery['task'] + '-fixed'
        directory = self.root / relative
        directory.mkdir(parents=True, exist_ok=True)
        counts = counts or {'total': 1, 'passed': 1, 'failed': 0, 'notExecuted': 0}
        self.write(relative + '/output.log', 'specimen test run\n')
        attrs = ' '.join(str(k) + '="' + str(v) + '"' for k, v in counts.items())
        self.write(relative + '/test.trx',
                   '<TestRun><ResultSummary><Counters ' + attrs + '/></ResultSummary></TestRun>')
        command = _command('test', 'Test.csproj', 'FullyQualifiedName~ProtocolSpecimen')
        inputs = {'kind': 'test', 'project': 'Test.csproj', 'canonical_project': 'Test.csproj',
                  'filter': 'FullyQualifiedName~ProtocolSpecimen', 'command': command}
        actual = [arg.replace('{out}', str(directory)) for arg in command]
        snapshot = source_snapshot(self.root, 'Test.csproj')
        probe = {'kind': 'development_test', 'development_schema': 1, 'root': str(self.root),
                 'acceptance_evidence': False, 'head': delivery['head'], 'passed': True,
                 'execution': {'exit_code': 0, 'timed_out': False}, 'tests': counts,
                 'inputs': inputs, 'inputs_digest': _digest(inputs), 'command': actual,
                 'command_digest': _digest(actual), 'source_before': snapshot, 'source_after': snapshot,
                 'artifacts': _artifacts(directory)}
        path = directory / 'result.json'
        path.write_text(json.dumps(probe), encoding='utf-8')
        identities = ('production_head', 'test_head', 'head', 'producer', 'production_session',
                      'tester', 'test_session')
        envelope = {k: delivery[k] for k in identities}
        envelope.update(schema=1, probe={'path': str(path), 'sha256': hashlib.sha256(path.read_bytes()).hexdigest()})
        attributed = directory / 'attribution.json'
        attributed.write_text(json.dumps(envelope), encoding='utf-8')
        delivery['test_receipts'] = [{'path': str(attributed),
                                     'sha256': hashlib.sha256(attributed.read_bytes()).hexdigest()}]

    def rejected_without_registration(self, manifest, message):
        with self.assertRaisesRegex(ValueError, message):
            ingest(self.board, self.task, manifest)
        self.assertEqual(self.board.claims(), {})
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM messages').fetchone()[0], 0)

    def test_fixed_combination_maps_through_original_integration(self):
        result = ingest(self.board, self.task, self.delivery)
        self.assertFalse(result['duplicate'])
        row = self.board.claims()['T175']
        self.assertEqual(row['state'], 'submitted')
        details = json.loads(row['details'])
        self.assertNotIn('command', details)
        self.assertNotIn('claim', details)
        self.assertEqual(details['ao_submission'], {'schema': 1, **self.delivery})
        mapping = verify_integration(self.root, self.task, details)
        self.assertEqual(mapping['worker_head'], self.delivery['head'])
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)

    def test_duplicate_is_idempotent_but_changed_delivery_rejected(self):
        ingest(self.board, self.task, self.delivery)
        first = self.board.claims()['T175']
        times = list(self.board.db.execute('SELECT * FROM submission_times'))
        self.assertTrue(ingest(self.board, self.task, self.delivery)['duplicate'])
        self.assertEqual(self.board.claims()['T175'], first)
        self.assertEqual(list(self.board.db.execute('SELECT * FROM submission_times')), times)
        changed = copy.deepcopy(self.delivery)
        changed['producer'] = 'another-producer'
        self.make_receipt(changed)
        with self.assertRaisesRegex(ValueError, 'already has'):
            ingest(self.board, self.task, changed)
        self.assertEqual(self.board.claims()['T175'], first)

    def test_separate_test_branch_cherry_pick_preserves_role_artifacts(self):
        self.git('checkout', '-qb', 'independent-test', self.delivery['base'])
        self.write('tests/test_part.py', 'assert version == 2\n')
        self.git('add', 'tests/test_part.py')
        self.git('commit', '-qm', 'test branch from common base')
        test_head = self.git('rev-parse', 'HEAD')
        self.git('checkout', '--detach', '-q', self.delivery['production_head'])
        self.git('cherry-pick', test_head)
        delivery = copy.deepcopy(self.delivery)
        delivery['test_base'] = delivery['base']
        delivery['test_head'] = test_head
        delivery['head'] = self.git('rev-parse', 'HEAD')
        self.make_receipt(delivery)
        self.assertNotEqual(delivery['test_head'], delivery['head'])
        result = ingest(self.board, self.task, delivery)
        self.assertEqual(result['state'], 'submitted')
        details = json.loads(self.board.claims()['T175']['details'])
        self.assertEqual(verify_integration(self.root, self.task, details)['worker_head'], delivery['head'])

    def test_missing_test_and_floating_refs_rejected(self):
        missing = copy.deepcopy(self.delivery)
        missing['test_head'] = None
        self.rejected_without_registration(missing, 'full lowercase commit SHA')
        floating = copy.deepcopy(self.delivery)
        floating['head'] = 'HEAD'
        self.rejected_without_registration(floating, 'full lowercase commit SHA')
        bare = copy.deepcopy(self.delivery)
        bare['test_head'] = bare['production_head']
        self.rejected_without_registration(bare, 'tester delivery has no changes')

    def test_tester_cannot_modify_production_or_protected_paths(self):
        self.write('src/part.py', 'version = 3\n')
        self.git('add', 'src/part.py')
        self.git('commit', '-qm', 'bad test alters production')
        wrong = copy.deepcopy(self.delivery)
        wrong['test_head'] = wrong['head'] = self.git('rev-parse', 'HEAD')
        self.rejected_without_registration(wrong, 'tester delivery changes protected paths')

    def test_combination_cannot_replace_delivered_artifacts(self):
        self.write('src/part.py', 'version = 3\n')
        self.git('add', 'src/part.py')
        self.git('commit', '-qm', 'combination changes delivered production')
        wrong = copy.deepcopy(self.delivery)
        wrong['head'] = self.git('rev-parse', 'HEAD')
        self.rejected_without_registration(wrong, 'combined commit differs')

    def test_unowned_combination_and_incomplete_outputs_rejected(self):
        self.write('docs/rule.md', 'protected\n')
        self.git('add', 'docs/rule.md')
        self.git('commit', '-qm', 'protected combination change')
        wrong = copy.deepcopy(self.delivery)
        wrong['head'] = self.git('rev-parse', 'HEAD')
        self.rejected_without_registration(wrong, 'outside the task scope')
        self.task['outputs'].append('tests/missing.cs')
        self.rejected_without_registration(self.delivery, 'required task output')

    def test_both_contributors_cannot_accept(self):
        ingest(self.board, self.task, self.delivery)
        self.task['kind'] = 'execution'
        for role in ('ao-producer', 'ao-tester'):
            with self.assertRaisesRegex(ValueError, 'separate'):
                self.board.accept(self.task, role, [])
            with self.assertRaisesRegex(ValueError, 'separate'):
                accept_batch(self.board, {'suites': {}}, {'T175': self.task, 'T176': self.task},
                             {'T175': self.delivery['head'], 'T176': self.delivery['head']}, role, 'review')
        self.assertEqual(self.board.claims()['T175']['state'], 'submitted')
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)

    def test_missing_dependency_rejects_without_partial_rows(self):
        self.task['depends'] = ['T172']
        self.task['consumes'] = {'T172': {'paths': ['src/part.py'], 'allow_candidate': False}}
        self.rejected_without_registration(self.delivery, 'consumed dependency is unaccepted')
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM submission_times').fetchone()[0], 0)

    def test_single_ao_task_uses_transactional_evidence_gate(self):
        ingest(self.board, self.task, self.delivery)
        with self.assertRaisesRegex(ValueError, 'accept-batch'):
            self.board.accept(self.task, 'independent-reviewer', [])
        with self.assertRaisesRegex(ValueError, 'required evidence is missing'):
            accept_batch(self.board, {'suites': {}}, {'T175': self.task},
                         {'T175': self.delivery['head']}, 'independent-reviewer', 'reviewed fixed combination')
        self.assertEqual(self.board.claims()['T175']['state'], 'submitted')
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)

    def test_missing_forged_and_wrong_role_receipts_rejected(self):
        missing = copy.deepcopy(self.delivery)
        missing['test_receipts'] = ['invented-success.json']
        self.rejected_without_registration(missing, 'actual path and SHA-256')
        fake = copy.deepcopy(self.delivery)
        fake['test_receipts'] = [{'path': str(self.root / 'missing.json'), 'sha256': '0' * 64}]
        self.rejected_without_registration(fake, 'missing or unreadable')
        bad_hash = copy.deepcopy(self.delivery)
        bad_hash['test_receipts'][0]['sha256'] = '0' * 64
        self.rejected_without_registration(bad_hash, 'hash mismatch')
        wrong = copy.deepcopy(self.delivery)
        wrong['tester'] = 'wrong-test-role'
        self.rejected_without_registration(wrong, 'attribution or fixed commit')

    def test_nonempty_and_zero_skip_counts_come_from_actual_trx(self):
        self.make_receipt(self.delivery, {'total': 1, 'passed': 0, 'failed': 0, 'notExecuted': 1})
        self.rejected_without_registration(self.delivery, 'independent test proof')
        self.make_receipt(self.delivery, {'total': 0, 'passed': 0, 'failed': 0, 'notExecuted': 0})
        self.rejected_without_registration(self.delivery, 'independent test proof')

    def test_closed_historical_or_other_tasks_do_not_reopen_execution(self):
        self.task['gate'] = 'product-approval'
        self.rejected_without_registration(self.delivery, 'explicitly enrolled open execution tasks')
        self.task.pop('gate')
        self.task['lifecycle'] = 'historical'
        self.rejected_without_registration(self.delivery, 'explicitly enrolled open execution tasks')
        self.task.pop('lifecycle')
        self.task['kind'] = 'preparation'
        self.rejected_without_registration(self.delivery, 'explicitly enrolled open execution tasks')
        self.task['kind'] = 'execution'
        self.task.pop('coordination')
        self.rejected_without_registration(self.delivery, 'explicitly enrolled open execution tasks')

    def successor(self, *, mismatch=False):
        ingest(self.board, self.task, self.delivery)
        if mismatch:
            self.write('src/part.py', 'version = 3\n')
            self.git('add', 'src/part.py')
            self.git('commit', '-qm', 'incompatible consumer baseline')
        base = self.git('rev-parse', 'HEAD')
        self.write('src/next.py', 'successor = 6\n')
        self.git('add', 'src/next.py')
        self.git('commit', '-qm', 'successor production')
        production = self.git('rev-parse', 'HEAD')
        self.write('tests/test_next.py', 'assert successor == 6\n')
        self.git('add', 'tests/test_next.py')
        self.git('commit', '-qm', 'successor independent tests')
        head = self.git('rev-parse', 'HEAD')
        delivery = {**self.delivery, 'task': 'T176', 'base': base, 'production_head': production,
                    'test_base': production, 'test_head': head, 'head': head,
                    'producer': 'ao-next-producer', 'tester': 'ao-next-tester',
                    'production_session': 'next-production', 'test_session': 'next-test'}
        task = {**self.task, 'id': 'T176', 'outputs': ['src/next.py', 'tests/test_next.py'],
                'depends': ['T175'], 'consumes': {'T175': {'paths': ['src/part.py'], 'allow_candidate': True}}}
        self.make_receipt(delivery)
        return task, delivery

    def test_two_submitted_ao_packages_close_only_in_batch(self):
        task, delivery = self.successor()
        ingest(self.board, task, delivery)
        details = json.loads(self.board.claims()['T176']['details'])
        pin = details['dependency_pins'][0]
        self.assertEqual(pin['kind'], 'candidate')
        self.assertEqual(pin['head'], self.delivery['head'])
        self.assertEqual(pin['source']['production_head'], self.delivery['production_head'])
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)
        with self.assertRaisesRegex(ValueError, 'accept-batch'):
            self.board.accept(task, 'reviewer', [])
        tasks = {'T175': self.task, 'T176': task}
        with self.assertRaisesRegex(ValueError, 'close unchanged in this final batch'):
            accept_batch(self.board, {'suites': {}}, tasks, {'T176': delivery['head']}, 'reviewer', 'review')
        with self.assertRaisesRegex(ValueError, 'required evidence is missing'):
            accept_batch(self.board, {'suites': {}}, tasks,
                         {'T175': self.delivery['head'], 'T176': delivery['head']}, 'reviewer', 'review')
        suite = {'inputs': ['src/', 'tests/'], 'command': [sys.executable, '-c',
                 "from pathlib import Path; assert Path('src/next.py').read_text() == 'successor = 6\\n'"],
                 'timeout_seconds': 30}
        result = run_suite(self.root, 'build', suite)
        self.assertTrue(result['passed'])
        accepted = accept_batch(self.board, {'suites': {'build': suite}}, tasks,
                                {'T175': self.delivery['head'], 'T176': delivery['head']}, 'reviewer', 'review')
        self.assertEqual(accepted['accepted'], ['T175', 'T176'])
        self.assertTrue(all(row['state'] == 'accepted' for row in self.board.claims().values()))

    def test_candidate_requires_explicit_permission_provider_and_matching_base(self):
        task, delivery = self.successor()
        task['consumes']['T175']['allow_candidate'] = False
        with self.assertRaisesRegex(ValueError, 'no allowed AO submission'):
            ingest(self.board, task, delivery)
        task['consumes']['T175']['allow_candidate'] = True
        task['depends'] = ['T174']
        task['consumes'] = {'T174': {'paths': ['src/part.py'], 'allow_candidate': True}}
        with self.assertRaisesRegex(ValueError, 'no allowed AO submission'):
            ingest(self.board, task, delivery)
        self.assertNotIn('T176', self.board.claims())
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM submission_times').fetchone()[0], 1)

    def test_candidate_rejects_wrong_objects_and_held_provider(self):
        task, delivery = self.successor(mismatch=True)
        with self.assertRaisesRegex(ValueError, 'consumer base differs'):
            ingest(self.board, task, delivery)
        self.board.db.execute('INSERT INTO work_holds VALUES (?,?,?,?,?)', ('T175', 1, 'repair', 'held', 0))
        with self.assertRaisesRegex(ValueError, 'dependency changed'):
            ingest(self.board, task, delivery)
        self.assertNotIn('T176', self.board.claims())

    def test_successor_product_gate_still_blocks_candidate_import(self):
        task, delivery = self.successor()
        task['gate'] = 'reference-approval'
        with self.assertRaisesRegex(ValueError, 'explicitly enrolled open execution tasks'):
            ingest(self.board, task, delivery)
        self.assertNotIn('T176', self.board.claims())


if __name__ == '__main__':
    unittest.main()
