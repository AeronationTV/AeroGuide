# Builds the ordinary x64 .NET Framework application and its test harness.
# The only user-initiated runtime software download is the verified official MSI update.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$version = (Get-Content version.txt -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
if (!(Select-String -Path src/AeroGuide.cs -SimpleMatch "Current=`"$version`"" -Quiet)) { throw 'Source version mismatch' }
if (!(Select-String -Path src/AssemblyInfo.cs -SimpleMatch "AssemblyFileVersion(`"$version.0`")" -Quiet)) { throw 'Assembly version mismatch' }
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path $csc)) { throw '.NET Framework compiler unavailable' }
$sdkVersion = '1.0.3719.77'
$build = Join-Path $root 'build'
$out = Join-Path $build "release-$version"
$sdk = Join-Path $build "webview2-$sdkVersion"
$pkg = Join-Path $build "microsoft.web.webview2.$sdkVersion.nupkg"
New-Item -ItemType Directory -Force $build,$out,$sdk | Out-Null
Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$sdkVersion/microsoft.web.webview2.$sdkVersion.nupkg" -OutFile $pkg
# Validate the signed official package before extracting dependencies.
dotnet nuget verify $pkg --all
if ($LASTEXITCODE -ne 0) { throw 'WebView2 package signature verification failed' }
$sdkZip = Join-Path $build "webview2-$sdkVersion.zip"
Copy-Item $pkg $sdkZip -Force
Expand-Archive -LiteralPath $sdkZip -DestinationPath $sdk -Force
$managed = @('Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll')
foreach ($name in $managed) {
  $paths = @('lib/net462','lib_manual/net462','lib/net48','lib_manual/net48','lib/net472','lib_manual/net472','lib/net45','lib_manual/net45') | ForEach-Object { Join-Path (Join-Path $sdk $_) $name }
  $source = $paths | Where-Object { Test-Path $_ -PathType Leaf } | Select-Object -First 1
  if (!$source) { throw "Missing official SDK assembly $name" }
  Copy-Item $source (Join-Path $out $name) -Force
}
$native = @('runtimes/win-x64/native/WebView2Loader.dll','build/native/x64/WebView2Loader.dll') | ForEach-Object { Join-Path $sdk $_ } | Where-Object { Test-Path $_ -PathType Leaf } | Select-Object -First 1
if (!$native) { throw 'Missing official x64 WebView2 loader' }
Copy-Item $native (Join-Path $out 'WebView2Loader.dll') -Force
# Redistribute the SDK's license and third-party notices alongside its DLLs.
$notices = Get-ChildItem -LiteralPath $sdk -File | Where-Object { $_.Name -match 'license|notice|third.?party|redist' }
foreach ($notice in $notices) { Copy-Item $notice.FullName (Join-Path $out ("WebView2-" + $notice.Name)) -Force }
$references = @('/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll')
foreach ($name in $managed) { $references += "/r:$(Join-Path $out $name)" }
$core = Join-Path $root 'src\AeroGuide.cs'
$localStats = Join-Path $root 'src\SteamLocalAchievements.cs'
$info = Join-Path $root 'src\AssemblyInfo.cs'
$icon = Join-Path $root 'assets\AeroGuide.ico'
$manifest = Join-Path $root 'src\AeroGuide.manifest'
$exe = Join-Path $out 'AeroGuide.exe'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 @references "/win32icon:$icon" "/win32manifest:$manifest" "/out:$exe" $core $localStats $info
if ($LASTEXITCODE -ne 0) { throw 'AeroGuide compilation failed' }
# Ensure the result is actually a managed executable, not an embedded-source launcher.
$identity = [Reflection.AssemblyName]::GetAssemblyName($exe)
if ($identity.Name -ne 'AeroGuide' -or $identity.Version.ToString() -ne "$version.0") { throw 'Invalid compiled application identity' }
$testExe = Join-Path $out 'UpdaterTests.exe'
$tests = Join-Path $root 'src\UpdaterTests.cs'
& $csc /nologo /target:exe /platform:x64 /codepage:65001 /main:AeroGuide.UpdaterTests @references "/out:$testExe" $core $localStats $tests
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& $testExe
if ($LASTEXITCODE -ne 0) { throw 'Update metadata tests failed' }
Move-Item -LiteralPath $testExe -Destination (Join-Path $build "UpdaterTests.exe") -Force
Copy-Item $icon,(Join-Path $root 'assets\AeroGuide_Logo.png') $out -Force
Write-Host "PASS: direct managed x64 build, signed SDK package verification, and update tests. Output: $out"
