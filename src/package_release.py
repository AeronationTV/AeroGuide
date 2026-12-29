"""Package the precompiled WinForms app and its official build-time SDK files."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import hashlib, re, struct
root=Path(__file__).resolve().parent.parent
version=(root/'version.txt').read_text().strip()
assert re.fullmatch(r'(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})',version)
assert f'public const string Current="{version}"' in (root/'src/AeroGuide.cs').read_text()
folder=root/'build'/f'release-{version}'
exe=folder/'AeroGuide.exe'; data=exe.read_bytes()
pe=struct.unpack_from('<I',data,0x3c)[0]
assert data[:2]==b'MZ' and data[pe:pe+4]==b'PE\0\0'
assert struct.unpack_from('<H',data,pe+4)[0]==0x8664
assert struct.unpack_from('<H',data,pe+24)[0]==0x20b
# CLR header directory entry must exist in a direct managed PE32+ build.
assert struct.unpack_from('<I',data,pe+24+112+14*8)[0]!=0
assert b'AeroGuide.ReleaseLauncher.v1' not in data
required=['AeroGuide.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll','AeroGuide.ico','AeroGuide_Logo.png']
files={n:(folder/n).read_bytes() for n in required}
for p in folder.glob('WebView2-*'):
 if p.is_file():files[p.name]=p.read_bytes()
guide=rf"""AEROGUIDE {version}
Steam companion for Windows 11 x64 / CORSAIR XENEON EDGE

1. Extract the complete package into a new local folder. Keep the DLL files beside AeroGuide.exe.
2. Run AeroGuide.exe. This version is compiled on Windows before distribution;
   it does not compile code, install DLLs or replace itself when running.
3. Open Steam and select the EDGE display if needed. F11 toggles fullscreen.
4. The center browser uses the existing Microsoft Evergreen WebView2 runtime.
   If it is missing, get it from the official Microsoft page in AeroGuide.
5. AeroGuide checks GitHub for updates. Use Settings > Check updates, then select
   Install. The app downloads only the official Windows Installer MSI, validates
   its SHA-256 and identity, and hands it to Windows security and Windows Installer.
   AeroGuide closes once the installer is opened. Relaunch from the Start menu.
   The installer is per-user and preserves data in %LOCALAPPDATA%\AeroGuide.
   If you are using the portable ZIP, the first MSI update installs AeroGuide in
   the standard user Programs folder; it does not overwrite your portable files.

The release is unsigned. If Windows detects malware, stop and leave the file
quarantined. Do not disable protection, add an exception or restore a flagged file.
Report the detection name and hash to the project. SHA256SUMS.txt verifies
download integrity, not that a program is safe or independently code-signed.
Microsoft file review: https://www.microsoft.com/en-us/wdsi/filesubmission
Releases: https://github.com/AeronationTV/AeroGuide/releases
"""
files['START_HERE.txt']=guide.replace('\n','\r\n').encode()
files['SHA256.txt']=''.join(hashlib.sha256(b).hexdigest()+'  '+n+'\r\n' for n,b in files.items()).encode()
name=f'AeroGuide_v{version}_Windows_x64.zip'
with ZipFile(root/name,'w',ZIP_DEFLATED,compresslevel=9) as z:
 for n,b in files.items():z.writestr('AeroGuide/'+n,b)
with ZipFile(root/name) as z:
 assert z.testzip() is None and all(z.read('AeroGuide/'+n)==b for n,b in files.items())
msi=f'AeroGuide_v{version}_Windows_x64.msi'
assert (root/msi).exists() and (root/msi).read_bytes()[:8]==bytes.fromhex('D0CF11E0A1B11AE1')
(root/'SHA256SUMS.txt').write_text(''.join(hashlib.sha256((root/n).read_bytes()).hexdigest()+'  '+n+'\n' for n in [msi,name])+hashlib.sha256(data).hexdigest()+'  AeroGuide/AeroGuide.exe\n')
print('PASS: precompiled managed PE, complete redistribution ZIP, and checksums:',name)
