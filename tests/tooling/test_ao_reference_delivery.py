"""Real Git/SQLite reference import, publication corruption and released-claim recovery regressions."""
import copy
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import unittest

import test_ao_delivery as implementation
import test_reference_bundle as history
from ao_delivery import ingest
from ao_reference import claim_digest
from workboard import reference_bundle
from workboard.batch_acceptance import accept_batch


class ReferenceDeliveryTests(unittest.TestCase):
    write = implementation.DeliveryTests.write
    make_receipt = implementation.DeliveryTests.make_receipt

    def git(self, *argv):
        command = ['git', '-C', str(self.root), '-c', 'core.autocrlf=false', *argv]
        return subprocess.check_output(command, stderr=subprocess.PIPE).decode().strip()

    def setUp(self):
        implementation.DeliveryTests.setUp(self)
        self.git('config', 'core.autocrlf', 'false')
        self.capture = history.ReferenceBundleTests()
        self.capture.setUp()
        for number in range(111):
            self.capture.write('capture-output/case/member-' + str(number) + '.json', b'{"value":null}')
        sealed = self.capture.seal()
        self.target = 'tests/Reference/Approved/.bundle'
        self.capture.approval(sealed['manifest_sha256'], self.target)
        reference_bundle.publish(self.capture.root, 'candidates/one', self.target, 'approval.json')
        base = self.git('rev-parse', 'HEAD')
        shutil.copytree(self.capture.root / self.target, self.root / self.target)
        self.write('docs/requests/T174/Capture.cs', '// independent reference source\n')
        self.git('add', self.target, 'docs/requests/T174/Capture.cs')
        self.git('commit', '-qm', 'fixed reference publication')
        production = self.git('rev-parse', 'HEAD')
        self.write('tests/Reference/Consumer/Tests.cs', '// independent consumer specimen\n')
        self.git('add', 'tests/Reference/Consumer/Tests.cs')
        self.git('commit', '-qm', 'independent consumer')
        head = self.git('rev-parse', 'HEAD')
        self.delivery.update(task='T174', base=base, production_head=production,
                             test_base=production, test_head=head, head=head)
        self.policy = {'target': self.target, 'source_write': ['docs/requests/T174/', self.target + '/'],
                       'source_exclude': ['docs/requests/T174/testing/'],
                       'test_write': ['tests/Reference/Consumer/', 'docs/requests/T174/testing/'],
                       'decision': 1, 'released_claim_sha256': None}
        for name in ('manifest', 'approval', 'publication'):
            raw = (self.root / self.target / (name + '.json')).read_bytes()
            self.policy[name + '_sha256'] = hashlib.sha256(raw).hexdigest()
        self.task.update(id='T174', work_kind='reference', ao_reference=self.policy,
                         write=['docs/requests/T174/', 'tests/Reference/'],
                         outputs=[self.target + '/' + n + '.json' for n in ('manifest', 'approval', 'publication')]
                         + ['tests/Reference/Consumer/Tests.cs'])
        self.board.message('T174', 'independent-supervisor', 'decision',
                           'Approve ' + self.policy['manifest_sha256'] + ' for ' + self.target)
        self.make_receipt(self.delivery)

    def tearDown(self):
        self.capture.tearDown()
        implementation.DeliveryTests.tearDown(self)

    def reject(self, message):
        before = self.board.claims()
        times = list(self.board.db.execute('SELECT * FROM submission_times'))
        with self.assertRaisesRegex(ValueError, message):
            ingest(self.board, self.task, self.delivery)
        self.assertEqual(before, self.board.claims())
        self.assertEqual(times, list(self.board.db.execute('SELECT * FROM submission_times')))

    def test_complete_large_publication_is_submitted_without_acceptance(self):
        result = ingest(self.board, self.task, self.delivery)
        self.assertGreater(result['review']['changed_count'], 100)
        self.assertTrue(result['review']['paths_truncated'])
        self.assertEqual(result['state'], 'submitted')
        details = json.loads(self.board.claims()['T174']['details'])
        self.assertTrue(details['reference_publication']['historical_evidence_valid'])
        self.assertIsNone(details['reference_publication']['capture_matches'])
        self.assertTrue(ingest(self.board, self.task, self.delivery)['duplicate'])
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)

    def test_actual_execution_can_include_prior_evidence_without_changing_delivered_code(self):
        code = self.delivery['test_head']
        self.write('docs/requests/T174/testing/verdict.md', 'Original failed execution, repair pending.\n')
        self.git('add', 'docs/requests/T174/testing/verdict.md')
        self.git('commit', '-qm', 'pretest historical evidence')
        tested = self.git('rev-parse', 'HEAD')
        self.delivery['head'] = tested
        self.make_receipt(self.delivery)
        self.write('docs/requests/T174/testing/verdict.md', 'Repaired execution passed; original failure retained.\n')
        self.git('add', 'docs/requests/T174/testing/verdict.md')
        self.git('commit', '-qm', 'final independent verdict')
        self.delivery['evidence_head'] = self.git('rev-parse', 'HEAD')
        self.git('checkout', '--detach', '-q', tested)
        result = ingest(self.board, self.task, self.delivery)
        details = json.loads(self.board.claims()['T174']['details'])
        self.assertEqual(details['tested_head'], tested)
        self.assertEqual(details['pretest_evidence']['base'], code)
        self.assertEqual(result['head'], self.delivery['evidence_head'])
        self.assertEqual(self.git('rev-parse', 'HEAD'), tested)
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)

    def test_source_cannot_write_consumer_or_testing(self):
        for name in ('tests/Reference/Consumer/Bad.cs', 'docs/requests/T174/testing/verdict.md'):
            with self.subTest(path=name):
                self.git('checkout', '--detach', '-q', self.delivery['production_head'])
                self.write(name, '// self-authored consumer\n')
                self.git('add', name)
                self.git('commit', '-qm', 'invalid source authorship')
                wrong = copy.deepcopy(self.delivery)
                wrong['production_head'] = self.git('rev-parse', 'HEAD')
                with self.assertRaisesRegex(ValueError, 'producer delivery changes protected paths'):
                    ingest(self.board, self.task, wrong)
                self.assertEqual(self.board.claims(), {})

    def test_consumer_cannot_change_source_or_published_bytes(self):
        self.write('docs/requests/T174/Capture.cs', '// consumer rewrites capture\n')
        self.git('add', 'docs/requests/T174/Capture.cs')
        self.git('commit', '-qm', 'invalid consumer')
        self.delivery['test_head'] = self.delivery['head'] = self.git('rev-parse', 'HEAD')
        self.reject('tester delivery changes protected paths')

    def test_reference_test_base_must_be_fixed_source(self):
        self.delivery['test_base'] = self.delivery['base']
        self.reject('tester delivery changes protected paths')

    def test_enrollment_and_original_approval_are_mandatory(self):
        self.task.pop('ao_reference')
        self.reject('explicit supervisor enrollment')
        self.task['ao_reference'] = self.policy
        self.policy['manifest_sha256'] = '0' * 64
        self.reject('actual independent supervisor decision')

    def test_source_author_cannot_supply_supervisor_approval(self):
        self.board.db.execute('UPDATE messages SET author=? WHERE seq=1', (self.delivery['producer'],))
        self.reject('actual independent supervisor decision')

    def test_published_control_hash_is_bound_to_original_approval(self):
        self.policy['approval_sha256'] = '0' * 64
        self.reject('differs from approved approval')

    def test_clean_but_committed_corrupt_member_is_rejected(self):
        source = self.delivery['production_head']
        self.git('checkout', '--detach', '-q', source)
        self.write(self.target + '/observations/case/member-0.json', '{"altered":true}')
        self.git('add', self.target)
        self.git('commit', '-qm', 'corrupted source member')
        source = self.git('rev-parse', 'HEAD')
        self.git('cherry-pick', self.delivery['test_head'])
        head = self.git('rev-parse', 'HEAD')
        self.delivery.update(production_head=source, test_base=source, test_head=head, head=head)
        self.make_receipt(self.delivery)
        self.reject('Historical evidence differs')

    def seed_released(self, state='released'):
        prior = {'task': 'T174', 'owner': 'original-worker', 'epoch': 2, 'state': state,
                 'expires': 123.0, 'details': json.dumps({'original_failure': 'retained', 'base': 'old'})}
        self.board.db.execute('INSERT INTO claims VALUES (?,?,?,?,?,?)', tuple(prior.values()))
        self.policy['released_claim_sha256'] = claim_digest(prior)
        return prior

    def test_exact_released_legacy_identity_is_retained_with_new_epoch(self):
        prior = self.seed_released()
        result = ingest(self.board, self.task, self.delivery)
        self.assertEqual(result['epoch'], 3)
        details = json.loads(self.board.claims()['T174']['details'])
        self.assertEqual(details['legacy_released_claim'], prior)
        self.assertTrue(ingest(self.board, self.task, self.delivery)['duplicate'])
        for role in (self.delivery['producer'], self.delivery['tester']):
            with self.assertRaisesRegex(ValueError, 'separate'):
                accept_batch(self.board, {'suites': {}}, {'T174': self.task},
                             {'T174': self.delivery['head']}, role, 'review')

    def test_mismatched_running_or_held_legacy_claim_is_not_replaced(self):
        self.seed_released('running')
        self.reject('exact supervisor-enrolled released claim')
        self.board.db.execute("UPDATE claims SET state='released' WHERE task='T174'")
        self.reject('exact supervisor-enrolled released claim')
        self.policy['released_claim_sha256'] = claim_digest(self.board.claims()['T174'])
        self.board.db.execute('INSERT INTO work_holds VALUES (?,?,?,?,?)', ('T174', 2, 'repair', 'held', 0))
        self.reject('dependency changed')

    def test_enrolled_legacy_claim_cannot_disappear(self):
        self.policy['released_claim_sha256'] = '0' * 64
        self.reject('released claim is missing')


if __name__ == '__main__':
    unittest.main()
