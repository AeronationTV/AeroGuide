"""Create a redistribution ZIP and checksum manifest for the built executable."""
from pathlib import Path
from zipfile import ZipFile, ZIP_DEFLATED
import hashlib, re
root=Path(__file__).resolve().parent.parent
version=(root/'version.txt').read_text().strip()
assert re.fullmatch(r'(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})',version)
source=(root/'src/AeroGuide.cs').read_bytes()
assert f'public const string Current="{version}"'.encode() in source
assert f'bin-v{version}'.encode() in (root/'src/launcher.c').read_bytes()
exe=root/'AeroGuide.exe'; data=exe.read_bytes()
assert data[:2]==b'MZ' and source in data and b'AeroGuide.ReleaseLauncher.v1' in data
guide=rf"""AEROGUIDE {version}
Steam companion for Windows 11 x64 / CORSAIR XENEON EDGE

QUICK START
1. Extract this ZIP into a permanent writable folder, e.g. Documents\AeroGuide.
2. Run AeroGuide.exe. First launch compiles the core with Windows' built-in
   .NET Framework compiler; no administrator installation is normally required.
3. Open Steam. Choose your EDGE display in Settings if needed. F11 toggles fullscreen.
4. Enable YouTube to approve the optional official WebView2 SDK download.
   For achievements, connect your own SteamID64 and personal Steam Web API key.
   Never share API keys or Steam passwords.
5. AeroGuide checks GitHub for stable releases at startup and every six hours.
   Use Settings > Check updates to check immediately, or toggle Auto update.
   If an update is available, tap Install and approve the restart. Downloads
   are verified against GitHub's SHA-256 asset digest, and the old executable
   is saved beside the new one as a .previous-...exe backup.
   No game, Steam settings or browser profile is removed.

The package includes the launcher, logo, and this setup guide. It contains no
credentials, user profile, Steam history, browser data, or personal settings.
Data and cache are stored in %LOCALAPPDATA%\AeroGuide per Windows user.
The application is unsigned. Verify its source and scan it normally before
running. Don't disable Windows security protections.
Steam and public artwork availability, private achievement data, WebView2, and
network access may affect functionality. Some games have no Steam achievements.
On a fresh Windows PC, Internet access is needed for Steam data and YouTube.
The project is available at https://github.com/AeronationTV/AeroGuide.
Releases: https://github.com/AeronationTV/AeroGuide/releases
If the one-time compilation fails, preserve the log at
%LOCALAPPDATA%\AeroGuide\bin-v{version}\build.log.
"""
name=f'AeroGuide_v{version}_Windows_x64.zip'
files={'AeroGuide.exe':data,'START_HERE.txt':guide.replace('\n','\r\n').encode(),
       'AeroGuide_Logo.png':(root/'assets/AeroGuide_Logo.png').read_bytes(),
       'AeroGuide.ico':(root/'assets/AeroGuide.ico').read_bytes()}
files['SHA256.txt']=(hashlib.sha256(data).hexdigest()+'  AeroGuide.exe\r\n').encode()
with ZipFile(root/name,'w',ZIP_DEFLATED,compresslevel=9) as z:
 for n,b in files.items():z.writestr('AeroGuide/'+n,b)
with ZipFile(root/name) as z:
 assert z.testzip() is None and z.read('AeroGuide/AeroGuide.exe')==data
 assert set(z.namelist())=={'AeroGuide/'+n for n in files}
(root/'SHA256SUMS.txt').write_text(''.join(hashlib.sha256((root/n).read_bytes()).hexdigest()+'  '+n+'\n' for n in ['AeroGuide.exe',name]))
print('PASS: checked redistribution ZIP:',name)
