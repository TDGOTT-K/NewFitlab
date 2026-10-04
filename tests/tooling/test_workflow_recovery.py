import _thread
import json
import subprocess
import sys
import threading
import time
from pathlib import Path
from types import SimpleNamespace
from unittest.mock import Mock, patch

from support import BoardCase
from test_workflow_environment import reference
from workboard.dispatch import launch, poll
from workboard.environment import prepare_environment
from workboard.model import read_json, write_json
from workboard.processes import execute
from workboard.resources import alive


class WorkflowRecoveryTests(BoardCase):
    def setUp(self):
        super().setUp()
        (self.root / '.gitignore').write_text('evidence/\n.worktrees/\n.tools/\noracle/\n', encoding='utf-8')
        write_json(self.root / 'global.json', {'sdk': {'version': '10.0.401'}})
        (self.root / 'NEngine.slnx').write_text('restore fixture', encoding='utf-8')
        self.git('add', '.gitignore', 'global.json', 'NEngine.slnx')
        self.git('commit', '-qm', 'preflight fixture')
        reference(self.root)
        self.plan['worker_environment'] = {'references': True}
        self.model = Mock(return_value=SimpleNamespace(pid=112233))
        self.proxy = SimpleNamespace(Popen=self.model, STDOUT=subprocess.STDOUT,
                                     CREATE_NO_WINDOW=getattr(subprocess, 'CREATE_NO_WINDOW', 0))

    def prepare(self, source, root, profile, **kwargs):
        # Check real SQLite/request identity at preflight entry, not only after the failure handler ran.
        request = read_json(Path(kwargs['output']).parent / 'request.json')
        self.assertEqual(request, json.loads(self.board.claims()['T1']['details']))
        self.assertEqual(str(root), request['worktree'])
        self.assertEqual('gpt-6.1-sol', request['model'])
        self.assertIn('--model', request['command'])
        return prepare_environment(source, root, profile, **kwargs)

    def failed_request(self, kind, reason):
        self.model.assert_not_called()
        claim = self.board.claims()['T1']
        self.assertEqual('blocked', claim['state'])
        request = json.loads(claim['details'])
        run = Path(request['prompt']).parent
        self.assertEqual(request, read_json(run / 'request.json'))
        preflight = read_json(run / 'preflight/result.json')
        result = read_json(run / 'exit.json')
        for value in (preflight, result, request['preflight']):
            self.assertEqual(kind, value['error_type'])
            self.assertEqual(reason, value['error'])
            self.assertEqual(kind == 'KeyboardInterrupt', value['cancelled'])
        self.assertFalse(preflight['passed'])
        self.assertFalse(result['model_started'])
        self.assertEqual(125, result['exit_code'])
        for key in ('worktree', 'base'):
            self.assertEqual(request[key], result[key])
        for key in ('task', 'claim', 'branch', 'task_spec', 'suite_specs', 'git_dir', 'prompt_sha256'):
            self.assertIn(key, request)
        self.assertEqual('returned', poll(self.board, 'T1')['state'])
        self.assertEqual('blocked', self.board.claims()['T1']['state'])
        self.assertTrue(Path(request['worktree']).is_dir())
        self.assertFalse((run / 'events.jsonl').exists())
        self.assertFalse((run / 'wrapper.log').exists())
        return request, run

    def assert_resumable(self, request, run):
        original = {name: (run / name).read_bytes()
                    for name in ('request.json', 'exit.json', 'preflight/result.json')}
        draft = Path(request['worktree']) / 'source.txt'
        draft.write_text('original tree draft', encoding='utf-8')
        self.board.recover('T1', 'coordinator', 'test proved no model started and preflight tree drained')
        with patch('workboard.dispatch.prepare_environment', return_value={'environment': request['environment']}), \
                patch('workboard.dispatch.subprocess', self.proxy):
            resumed = launch(self.root, self.plan, self.tasks, self.board, 'T1', resume=True)
        self.assertEqual(request['worktree'], resumed['worktree'])
        self.assertEqual(request['base'], resumed['base'])
        self.assertEqual(request['branch'], resumed['branch'])
        self.assertEqual(1, resumed['resumed_from'])
        self.assertEqual('original tree draft', draft.read_text())
        for name, content in original.items():
            self.assertEqual(content, (run / name).read_bytes())

    def test_malformed_manifest_keeps_original_keyerror_and_complete_resume_identity(self):
        manifest = self.root / 'oracle/raw/ORACLE.json'
        value = read_json(manifest)
        del value['source_files']
        write_json(manifest, value)
        original = manifest.read_bytes()
        with patch('workboard.environment.sdk_executable', return_value=(Path(sys.executable), '10.0.401')), \
                patch('workboard.dispatch.prepare_environment', side_effect=self.prepare), \
                patch('workboard.dispatch.subprocess', self.proxy):
            with self.assertRaisesRegex(KeyError, 'source_files'):
                launch(self.root, self.plan, self.tasks, self.board, 'T1')
        request, run = self.failed_request('KeyError', "'source_files'")
        self.assertEqual(original, manifest.read_bytes())
        self.assertFalse((Path(request['worktree']) / 'oracle/raw').exists())
        self.assert_resumable(request, run)

    def test_real_preflight_restore_cancel_cleans_child_and_propagates_keyboardinterrupt(self):
        marker = self.root / '.tools/cancel-ready'
        marker.parent.mkdir()
        stop = threading.Event()

        def cancel():
            while not stop.wait(0.01):
                if marker.exists():
                    _thread.interrupt_main()
                    return

        def restore(command, root, log, timeout, **kwargs):
            # The process runner and actual checkout slot are real; SDK/network are outside this fixture.
            code = ('import os,time;from pathlib import Path;'
                    'Path(' + repr(str(marker)) + ').write_text(str(os.getpid()));time.sleep(20)')
            return execute([sys.executable, '-c', code], root, log, 5, **kwargs)

        thread = threading.Thread(target=cancel)
        thread.start()
        try:
            with patch('workboard.environment.sdk_executable', return_value=(Path(sys.executable), '10.0.401')), \
                    patch('workboard.environment.execute', side_effect=restore), \
                    patch('workboard.dispatch.prepare_environment', side_effect=self.prepare), \
                    patch('workboard.dispatch.subprocess', self.proxy):
                with self.assertRaises(KeyboardInterrupt):
                    launch(self.root, self.plan, self.tasks, self.board, 'T1')
        finally:
            stop.set()
            thread.join(timeout=5)
        self.assertFalse(thread.is_alive())
        request, run = self.failed_request('KeyboardInterrupt', '')
        self.assertFalse(alive(int(marker.read_text())))
        self.assertTrue((run / 'preflight/restore.log').exists())
        self.assertEqual('copied_and_verified', read_json(run / 'preflight/result.json')['references']['status']['raw'])
        self.assert_resumable(request, run)
