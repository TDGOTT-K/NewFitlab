from pathlib import Path
from support import BoardCase
from workboard.environment import checkout_environment, stored_environment


class SharedPackagesTests(BoardCase):
    def test_linked_checkout_reuses_packages_but_keeps_http_cache_local(self):
        checkout = self.root / '.worktrees/storage-check'
        self.git('worktree', 'add', '--detach', str(checkout), 'HEAD')
        sdk = self.root / 'sdk/dotnet.exe'
        main = checkout_environment(self.root, sdk)
        worker = checkout_environment(checkout, sdk)
        self.assertEqual(str(self.root / '.tools/nuget-packages'), main['NUGET_PACKAGES'])
        self.assertEqual(main['NUGET_PACKAGES'], worker['NUGET_PACKAGES'])
        self.assertNotEqual(main['NUGET_HTTP_CACHE_PATH'], worker['NUGET_HTTP_CACHE_PATH'])
        self.assertEqual(str(checkout / '.tools/nuget-http'), worker['NUGET_HTTP_CACHE_PATH'])

    def test_pruned_checkout_requires_restore_before_reuse(self):
        marker = self.root / '.tools/nuget-packages/.pruned-rebuild-required'
        marker.parent.mkdir(parents=True)
        marker.write_text('reclaimed', encoding='utf-8')
        with self.assertRaisesRegex(ValueError, 'run board prepare'):
            stored_environment(self.root)
