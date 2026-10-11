"""Install the pinned official Windows x64 SDK locally; verify SHA-512 before extraction."""
from pathlib import Path
import hashlib, os, shutil, urllib.request, zipfile, subprocess
ROOT=Path(__file__).resolve().parents[1]
VERSION='10.0.401'
URL=f'https://builds.dotnet.microsoft.com/dotnet/Sdk/{VERSION}/dotnet-sdk-{VERSION}-win-x64.zip'
SHA=('24b670ad3d923bfcf47df6c3b034152398b42f6dbc388e10d783aee1cfb5e5817d399f'
     'c0ae2a12cfa822a55e61d34830ccb15c50ef6efee437ab874bb7c79430')
# NENGINE_DOTNET_ROOT lets CI keep one SDK outside the workspace, which checkout cleans every job.
dest=Path(os.environ.get('NENGINE_DOTNET_ROOT') or ROOT/'.tools'/'dotnet').resolve()
archive=dest.parent/(dest.name+'-sdk.zip'); partial=dest.parent/(dest.name+'.partial')
dest.parent.mkdir(parents=True,exist_ok=True)
if ((dest/'dotnet.exe').exists() and
        subprocess.check_output([str(dest/'dotnet.exe'),'--version'],cwd=ROOT,text=True).strip()==VERSION):
 print('SDK already installed:',VERSION,dest);raise SystemExit(0)
if not archive.exists():
 print('Downloading official SDK',VERSION,flush=True)
 opener=urllib.request.build_opener(urllib.request.ProxyHandler({}))
 download=archive.with_name(archive.name+'.part')
 with opener.open(URL,timeout=60) as response,download.open('wb') as output:
  while chunk:=response.read(1024*1024):output.write(chunk)
 download.replace(archive) # A cancelled job never leaves a truncated archive behind.
h=hashlib.sha512()
with archive.open('rb') as f:
 while chunk:=f.read(1024*1024):h.update(chunk)
digest=h.hexdigest()
if digest!=SHA:raise SystemExit(f'SDK checksum mismatch; do not extract. Remove {archive} and retry.')
print('SHA-512 verified; extracting',flush=True)
# Extract beside the target and rename, so a cancelled job cannot leave a half-installed SDK that passes --version.
shutil.rmtree(partial,ignore_errors=True); shutil.rmtree(dest,ignore_errors=True)
with zipfile.ZipFile(archive) as z:
 for name in z.namelist():
  if not (partial/name).resolve().is_relative_to(partial.resolve()):raise ValueError('Unsafe archive path')
 z.extractall(partial)
partial.rename(dest)
print('Installed:',dest,flush=True)
