"""Real fixed Git compositions and SQLite closure; protocol fixtures are not domain receipts."""
import copy
import json
import sys
import unittest

import test_ao_delivery as fixture
from ao_composition import consumed_at
from ao_delivery import ingest
from workboard.batch_acceptance import accept_batch
from workboard.evidence import run_suite
from workboard.integration import verify_integration


class CompositionDeliveryTests(unittest.TestCase):
    tearDown = fixture.DeliveryTests.tearDown
    git = fixture.DeliveryTests.git
    write = fixture.DeliveryTests.write
    make_receipt = fixture.DeliveryTests.make_receipt

    def commit(self, path, content):
        self.write(path, content)
        self.git('add', path)
        self.git('commit', '-qm', 'fixed protocol specimen')
        return self.git('rev-parse', 'HEAD')

    def setUp(self):
        fixture.DeliveryTests.setUp(self)
        self.provider_task = copy.deepcopy(self.task)
        self.provider = copy.deepcopy(self.delivery)
        ingest(self.board, self.provider_task, self.provider)
        self.git('checkout', '--detach', '-q', self.provider['head'])
        ref_base = self.git('rev-parse', 'HEAD')
        ref_prod = self.commit('src/reference.py', 'reference = 1\n')
        ref_head = self.commit('tests/test_reference.py', 'assert reference == 1\n')
        reference = {**self.provider, 'task': 'T174', 'base': ref_base, 'production_head': ref_prod,
                     'test_base': ref_prod, 'test_head': ref_head, 'head': ref_head,
                     'producer': 'reference-author', 'production_session': 'reference-author'}
        self.ref_task = {**self.provider_task, 'id': 'T174', 'write': ['src/reference.py',
                         'tests/test_reference.py'], 'outputs': ['src/reference.py', 'tests/test_reference.py']}
        self.make_receipt(reference)
        ingest(self.board, self.ref_task, reference)
        self.suite = {'inputs': ['src/', 'tests/'], 'command': [sys.executable, '-c',
                      "from pathlib import Path; assert Path('src/reference.py').read_text() == 'reference = 1\\n'"],
                      'timeout_seconds': 30}
        self.assertTrue(run_suite(self.root, 'build', self.suite)['passed'])
        accept_batch(self.board, {'suites': {'build': self.suite}}, {'T174': self.ref_task},
                     {'T174': ref_head}, 'separate-supervisor', 'protocol reference input accepted')
        self.git('checkout', '--detach', '-q', self.provider['production_head'])
        base = self.git('rev-parse', 'HEAD')
        self.commit('src/next.py', 'successor = 6\n')
        production = self.commit('docs/requests/T176/production/composition.json', '{"fixed":true}\n')
        self.git('cherry-pick', self.provider['test_head'])
        original_base = self.git('rev-parse', 'HEAD')
        original_head = self.commit('tests/next/Old.cs', '// original independent test\n')
        self.git('cherry-pick', ref_prod)
        test_base = self.git('rev-parse', 'HEAD')
        self.commit('tests/next/New.cs', '// fresh formal independent test\n')
        tested = self.commit('docs/requests/T176/testing/plan.md', 'Real fixed protocol test identity.\n')
        self.delivery = {**self.provider, 'task': 'T176', 'base': base, 'production_head': production,
                         'test_base': test_base, 'test_head': tested, 'head': tested,
                         'producer': 'next-producer', 'production_session': 'next-producer'}
        evidence = self.commit('docs/requests/T176/testing/verdict.md', 'Protocol specimen passed.\n')
        self.delivery['evidence_head'] = evidence
        self.git('checkout', '--detach', '-q', tested)
        self.make_receipt(self.delivery)
        self.task = {**self.provider_task, 'id': 'T176', 'write': ['src/next.py', 'tests/next/',
                     'docs/requests/T176/'], 'outputs': ['src/next.py', 'tests/next/Old.cs',
                     'tests/next/New.cs', 'docs/requests/T176/testing/verdict.md'], 'depends': ['T175', 'T174'],
                     'consumes': {'T175': {'paths': ['src/part.py', 'tests/test_part.py'], 'allow_candidate': True},
                                  'T174': {'paths': ['src/reference.py'], 'allow_candidate': False}},
                     'ao_roles': {'producer': ['src/next.py', 'docs/requests/T176/production/'],
                                  'tester': ['tests/next/', 'docs/requests/T176/testing/']}}
        names = ('base', 'production_head', 'test_base', 'test_head', 'head', 'evidence_head',
                 'producer', 'tester', 'production_session', 'test_session')
        self.task['ao_composition'] = {
            'identity': {k: self.delivery[k] for k in names},
            'original_test': {'base': original_base, 'head': original_head},
            'inherited_inputs': [{'task': 'T175', 'base': self.provider['production_head'],
                                  'head': self.provider['test_head']},
                                 {'task': 'T174', 'base': ref_base, 'head': ref_prod}],
            'dependency_bases': {'T175': original_base, 'T174': ref_prod}}

    def reject(self, delivery, pattern):
        before = self.board.claims()
        with self.assertRaisesRegex(ValueError, pattern):
            ingest(self.board, self.task, delivery)
        self.assertEqual(self.board.claims(), before)
        self.assertNotIn('T176', self.board.claims())

    def test_immutable_inputs_original_tests_and_actual_anchors_close_in_existing_batch(self):
        result = ingest(self.board, self.task, self.delivery)
        self.assertEqual(result['review']['readonly_inherited_count'], 2)
        self.assertFalse(result['review']['outside_scope'])
        value = json.loads(self.board.claims()['T176']['details'])
        self.assertEqual(value['tested_head'], self.delivery['head'])
        self.assertEqual(value['head'], self.delivery['evidence_head'])
        self.assertEqual(len(value['inherited_inputs']), 2)
        self.assertTrue(ingest(self.board, self.task, self.delivery)['duplicate'])
        self.assertEqual(self.git('rev-parse', 'HEAD'), self.delivery['head'])
        self.git('checkout', '--detach', '-q', self.delivery['evidence_head'])
        verify_integration(self.root, self.task, value)
        tasks = {'T174': self.ref_task, 'T175': self.provider_task, 'T176': self.task}
        with self.assertRaisesRegex(ValueError, 'close unchanged in this final batch'):
            accept_batch(self.board, {'suites': {}}, tasks, {'T176': value['head']}, 'supervisor', 'review')
        self.assertTrue(run_suite(self.root, 'build', self.suite)['passed'])
        result = accept_batch(self.board, {'suites': {'build': self.suite}}, tasks,
                              {'T175': value['head'], 'T176': value['head']}, 'supervisor', 'fixed closure')
        self.assertEqual(result['accepted'], ['T175', 'T176'])
        self.assertEqual(self.board.claims()['T176']['state'], 'accepted')
        self.assertEqual(self.board.claims()['T175']['state'], 'accepted')

    def test_no_enrollment_floating_identity_and_other_role_are_rejected(self):
        policy = self.task.pop('ao_composition')
        self.reject(self.delivery, 'outside the task scope')
        self.task['ao_composition'] = policy
        wrong = {**self.delivery, 'head': 'HEAD'}
        self.reject(wrong, 'full lowercase commit SHA')
        wrong = {**self.delivery, 'producer': 'unapproved-author'}
        self.reject(wrong, 'supervisor-enrolled fixed identities')
        self.task['ao_roles']['producer'] = ['src/']
        self.reject(self.delivery, 'role scopes are outside')

    def test_readonly_inputs_and_original_own_tests_cannot_change_in_combination(self):
        for path, pattern in (('src/reference.py', 'read-only inherited'),
                              ('tests/test_part.py', 'read-only inherited'),
                              ('tests/next/Old.cs', 'inherited own tests')):
            with self.subTest(path=path):
                self.git('checkout', '--detach', '-q', self.delivery['head'])
                head = self.commit(path, '// substituted object\n')
                final = self.commit('docs/requests/T176/testing/verdict.md', 'New descendant evidence.\n')
                wrong = {**self.delivery, 'head': head, 'evidence_head': final}
                policy = copy.deepcopy(self.task['ao_composition'])
                self.task['ao_composition']['identity'].update(head=head, evidence_head=final)
                self.reject(wrong, pattern)
                self.task['ao_composition'] = policy

    def test_provider_candidate_permission_is_checked_transactionally(self):
        self.task['consumes']['T175']['allow_candidate'] = False
        self.reject(self.delivery, 'no allowed AO submission')
        self.assertEqual(self.board.claims()['T175']['state'], 'submitted')
        self.assertEqual(self.board.claims()['T174']['state'], 'accepted')

    def test_fresh_tester_can_change_every_original_own_test_without_replacing_readonly_inputs(self):
        tested = self.commit('tests/next/Old.cs', '// new independently reviewed own assertion\n')
        evidence = self.commit('docs/requests/T176/testing/verdict.md', 'Updated own test passed.\n')
        self.delivery.update(test_head=tested, head=tested, evidence_head=evidence)
        self.task['ao_composition']['identity'].update(test_head=tested, head=tested, evidence_head=evidence)
        self.git('checkout', '--detach', '-q', tested)
        self.make_receipt(self.delivery)
        result = ingest(self.board, self.task, self.delivery)
        self.assertEqual(result['state'], 'submitted')
        self.assertEqual(result['review']['readonly_inherited_count'], 2)

    def test_recorded_paths_and_consume_bases_cannot_be_forged(self):
        ingest(self.board, self.task, self.delivery)
        value = json.loads(self.board.claims()['T176']['details'])
        self.git('checkout', '--detach', '-q', value['head'])
        wrong = copy.deepcopy(value)
        wrong['inherited_inputs'][0]['paths'] = []
        with self.assertRaisesRegex(ValueError, 'input records differ'):
            verify_integration(self.root, self.task, wrong)
        pin = value['dependency_pins'][0]
        actual = consumed_at(self.task, value, pin)
        self.assertEqual(actual, self.task['ao_composition']['dependency_bases']['T175'])
        self.assertNotEqual(actual, value['base'])
        with self.assertRaisesRegex(ValueError, 'consumption base differs'):
            consumed_at(self.task, value, {**pin, 'consumed_at': value['base']})
        self.commit('src/reference.py', 'reference = 9\n')
        with self.assertRaisesRegex(ValueError, 'integrated file content'):
            verify_integration(self.root, self.task, value, value['head'])


if __name__ == '__main__':
    unittest.main()
