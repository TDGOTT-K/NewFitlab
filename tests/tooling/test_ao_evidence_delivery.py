"""Real Git/SQLite proof that evidence commits preserve actual tested pins and narrow ownership."""
import copy
import json
import unittest

import test_ao_delivery as implementation
from ao_delivery import ingest


class EvidenceDeliveryTests(unittest.TestCase):
    setUp = implementation.DeliveryTests.setUp
    tearDown = implementation.DeliveryTests.tearDown
    git = implementation.DeliveryTests.git
    write = implementation.DeliveryTests.write
    make_receipt = implementation.DeliveryTests.make_receipt
    successor = implementation.DeliveryTests.successor

    def evidence(self, path, value='{"actual_receipts":true}\n', *, leave_checkout=False):
        self.git('checkout', '--detach', '-q', self.delivery['head'])
        self.write(path, value)
        self.git('add', path)
        self.git('commit', '-qm', 'separate tester evidence')
        head = self.git('rev-parse', 'HEAD')
        if not leave_checkout:
            self.git('checkout', '--detach', '-q', self.delivery['head'])
        return head

    def test_required_evidence_and_candidate_pin_keep_original_tested_combination(self):
        path = 'docs/requests/T175/testing/verdict.md'
        self.task['write'].append('docs/requests/T175/testing/')
        self.task['outputs'].append(path)
        code = self.delivery['head']
        self.delivery['evidence_head'] = self.evidence(path, 'Final tester verdict with actual receipt links.\n')
        result = ingest(self.board, self.task, self.delivery)
        details = json.loads(self.board.claims()['T175']['details'])
        self.assertEqual(result['head'], self.delivery['evidence_head'])
        self.assertEqual(details['tested_head'], code)
        self.assertEqual(details['ao_submission']['head'], code)
        self.assertEqual(details['head'], self.delivery['evidence_head'])
        self.assertTrue(ingest(self.board, self.task, self.delivery)['duplicate'])
        task, delivery = self.successor()
        delivery.pop('evidence_head')
        task['outputs'] = ['src/next.py', 'tests/test_next.py']
        ingest(self.board, task, delivery)
        pin = json.loads(self.board.claims()['T176']['details'])['dependency_pins'][0]
        self.assertEqual(pin['head'], self.delivery['evidence_head'])
        self.assertEqual(pin['source']['tested_head'], code)
        self.assertEqual(pin['source']['production_head'], self.delivery['production_head'])
        self.assertEqual(self.board.db.execute('SELECT COUNT(*) FROM acceptances').fetchone()[0], 0)

    def test_evidence_cannot_modify_code_configuration_or_another_role(self):
        self.task['write'].append('docs/requests/T175/testing/')
        for path in ('src/part.py', 'tests/test_part.py', 'docs/requests/T175/testing/Code.cs',
                     'docs/requests/T175/testing/packages.lock.json', 'docs/requests/T175/testing/global.json',
                     'docs/requests/T175/Capture.json', 'docs/requests/T176/testing/verdict.md'):
            with self.subTest(path=path):
                wrong = copy.deepcopy(self.delivery)
                wrong['evidence_head'] = self.evidence(path)
                with self.assertRaisesRegex(ValueError, 'evidence commit changes'):
                    ingest(self.board, self.task, wrong)
                self.assertEqual(self.board.claims(), {})

    def test_evidence_pin_does_not_allow_moving_validation_or_reusing_failed_receipts(self):
        self.task['write'].append('docs/requests/T175/testing/')
        wrong = copy.deepcopy(self.delivery)
        wrong['evidence_head'] = None
        with self.assertRaisesRegex(ValueError, 'full lowercase commit SHA'):
            ingest(self.board, self.task, wrong)
        wrong['evidence_head'] = self.evidence('docs/requests/T175/testing/receipt-index.json',
                                              leave_checkout=True)
        with self.assertRaisesRegex(ValueError, 'test checkout moved'):
            ingest(self.board, self.task, wrong)
        self.git('checkout', '--detach', '-q', self.delivery['head'])
        self.make_receipt(wrong, {'total': 1, 'passed': 0, 'failed': 1, 'notExecuted': 0})
        with self.assertRaisesRegex(ValueError, 'independent test proof'):
            ingest(self.board, self.task, wrong)
        self.assertEqual(self.board.claims(), {})


if __name__ == '__main__':
    unittest.main()
