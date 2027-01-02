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
# Windows 10/11 inbox Global System Media Transport Controls (Spotify only).
# The SDK metadata is a compile-time reference, not a redistributable DLL.
$unionRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\UnionMetadata'
# Ignore the obsolete unversioned Windows.winmd at the root.
$sdkDir = Get-ChildItem -LiteralPath $unionRoot -Directory |
  Where-Object { $_.Name -match '^10\.0\.\d+\.\d+$' -and [version]$_.Name -ge [version]'10.0.17763.0' -and (Test-Path (Join-Path $_.FullName 'Windows.winmd')) } |
  Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
if (!$sdkDir) { throw 'Windows SDK 1809+ versioned union metadata not found' }
$winmd = Get-Item (Join-Path $sdkDir.FullName 'Windows.winmd')
Write-Host "Using Windows SDK metadata: $($winmd.FullName)" 
$frameworkDir = Split-Path $csc -Parent
$runtime = Join-Path $frameworkDir 'System.Runtime.WindowsRuntime.dll'
if (!(Test-Path $runtime)) {
  $runtime = (Get-ChildItem -Path (Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Runtime.WindowsRuntime') -Filter System.Runtime.WindowsRuntime.dll -Recurse -File | Select-Object -First 1).FullName
}
if (!$runtime -or !(Test-Path $runtime)) { throw 'Windows Runtime projection reference not found' }
$references += "/r:$($winmd.FullName)", "/r:$runtime"
# WinRT metadata uses portable System.Runtime interfaces/attributes.
$referenceRoot = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework'
$facades = @((Join-Path $referenceRoot 'v4.8\Facades'), (Join-Path $referenceRoot 'v4.8.1\Facades'), (Join-Path $frameworkDir 'Facades')) |
  Where-Object { Test-Path (Join-Path $_ 'System.Runtime.dll') } | Select-Object -First 1
if (!$facades) { throw '.NET Framework reference-assembly facades not found' }
Write-Host "Using .NET Framework facades: $facades"
foreach ($facade in (Get-ChildItem -LiteralPath $facades -Filter '*.dll' -File)) { $references += "/r:$($facade.FullName)" }
$spotifyMedia = Join-Path $root 'src\SpotifyMedia.cs'
$core = Join-Path $root 'src\AeroGuide.cs'
$localStats = Join-Path $root 'src\SteamLocalAchievements.cs'
$info = Join-Path $root 'src\AssemblyInfo.cs'
$icon = Join-Path $root 'assets\AeroGuide.ico'
$manifest = Join-Path $root 'src\AeroGuide.manifest'
$exe = Join-Path $out 'AeroGuide.exe'
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 @references "/win32icon:$icon" "/win32manifest:$manifest" "/out:$exe" $core $localStats $spotifyMedia $info
if ($LASTEXITCODE -ne 0) { throw 'AeroGuide compilation failed' }
# Ensure the result is actually a managed executable, not an embedded-source launcher.
$identity = [Reflection.AssemblyName]::GetAssemblyName($exe)
if ($identity.Name -ne 'AeroGuide' -or $identity.Version.ToString() -ne "$version.0") { throw 'Invalid compiled application identity' }
$testExe = Join-Path $out 'UpdaterTests.exe'
$tests = Join-Path $root 'src\UpdaterTests.cs'
& $csc /nologo /target:exe /platform:x64 /codepage:65001 /main:AeroGuide.UpdaterTests @references "/out:$testExe" $core $localStats $spotifyMedia $tests
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& $testExe
if ($LASTEXITCODE -ne 0) { throw 'Update metadata tests failed' }
Move-Item -LiteralPath $testExe -Destination (Join-Path $build "UpdaterTests.exe") -Force
Copy-Item $icon,(Join-Path $root 'assets\AeroGuide_Logo.png') $out -Force
Write-Host "PASS: direct managed x64 build, signed SDK package verification, and update tests. Output: $out"
