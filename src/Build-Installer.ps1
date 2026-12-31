# Build a conventional per-user Windows Installer package. The sole custom
# action opens the installed executable after interactive success; no embedded
# scripts or helper executables. Tests run only on the isolated CI runner.
param([switch]$TestInstall)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$version = (Get-Content version.txt -Raw).Trim()
$out = (Resolve-Path "build/release-$version").Path
$build = (Resolve-Path build).Path
$wixDir = Join-Path $build 'wix-tool'
# Build tooling is pinned; it is not redistributed or invoked on users' machines.
dotnet tool install wix --version 4.0.6 --tool-path $wixDir --add-source 'https://api.nuget.org/v3/index.json'
if ($LASTEXITCODE -ne 0) { throw 'WiX build tool installation failed' }
$wix = Join-Path $wixDir 'wix.exe'
$notices = @(Get-ChildItem -LiteralPath $out -File | Where-Object { $_.Name -like 'WebView2-*' -and $_.Name -ne 'WebView2-Notices.txt' })
$noticeFile = Join-Path $out 'WebView2-Notices.txt'
'Microsoft WebView2 SDK 1.0.3719.77 — official package: https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.3719.77' | Set-Content -LiteralPath $noticeFile
foreach ($notice in $notices) {
 Add-Content -LiteralPath $noticeFile ("`n--- " + $notice.Name + " ---")
 Add-Content -LiteralPath $noticeFile (Get-Content -LiteralPath $notice.FullName -Raw)
}
function Build-Msi([string]$ver,[string]$destination) {
  & $wix build -arch x64 -d "ProductVersion=$ver" -d "PackageDir=$out" -o $destination (Join-Path $root 'installer\AeroGuide.wxs')
  if ($LASTEXITCODE -ne 0) { throw "MSI build failed ($ver)" }
}
$msi = Join-Path $root "AeroGuide_v${version}_Windows_x64.msi"
Build-Msi $version $msi
$h = (Get-FileHash -LiteralPath $msi -Algorithm SHA256).Hash
$size = (Get-Item -LiteralPath $msi).Length
$tests = Join-Path $build 'UpdaterTests.exe'
& $tests --verify-msi $msi $version $size $h
if ($LASTEXITCODE -ne 0) { throw 'Application MSI identity/hash verification tests failed' }
# MSI integrity in the package's authored Property and CustomAction tables.
$installer = New-Object -ComObject WindowsInstaller.Installer
Add-Type -TypeDefinition @'
using System.Runtime.InteropServices;
public static class InstallerState {
 [DllImport("msi.dll", CharSet=CharSet.Unicode, EntryPoint="MsiQueryProductStateW")]
 public static extern int Query(string productCode);
}
'@
function Get-MsiProperty([string]$file,[string]$name) {
 $db = $installer.OpenDatabase($file,0)
 $query = 'SELECT `Value` FROM `Property` WHERE `Property` = ''{0}''' -f $name
 $view = $db.OpenView($query)
 try { [void]$view.Execute(); $record = $view.Fetch(); if ($null -ne $record) { return ([string]$record.StringData(1)).Trim() } } finally { [void]$view.Close() }
}
function Read-MsiRow([string]$file,[string]$query,[int]$columns) {
 $db = $installer.OpenDatabase($file,0); $view = $db.OpenView($query)
 try {
  [void]$view.Execute(); $record = $view.Fetch()
  if ($null -ne $record) { for($i=1;$i -le $columns;$i++) { [string]$record.StringData($i) } }
 } finally { [void]$view.Close() }
}
$launch = @(Read-MsiRow $msi 'SELECT `Type`, `Source`, `Target` FROM `CustomAction` WHERE `Action` = ''LaunchAeroGuide''' 3)
$success = @(Read-MsiRow $msi 'SELECT `Condition`, `Sequence` FROM `InstallUISequence` WHERE `Action` = ''LaunchAeroGuide''' 2)
$execute = @(Read-MsiRow $msi 'SELECT `Action` FROM `InstallExecuteSequence` WHERE `Action` = ''LaunchAeroGuide''' 1)
if ($launch.Count -ne 3 -or [int]$launch[0] -ne 210 -or $launch[1] -ne 'AppExe' -or $launch[2] -ne '--after-install [WIX_UPGRADE_DETECTED]' -or $success.Count -ne 2 -or $success[0] -ne 'NOT Installed AND NOT REMOVE' -or [int]$success[1] -ne -1 -or $execute.Count -ne 0) { throw "Invalid MSI success-only restart action: $launch ; $success ; $execute" }
Write-Host 'PASS: native installed-file action runs asynchronously only on interactive MSI success; absent from silent execute sequence.'
$currentCode = Get-MsiProperty $msi 'ProductCode'
if ($currentCode -notmatch '^\{[0-9A-Fa-f-]{36}\}$') { throw 'MSI product code missing or invalid' }; Write-Host "Current product: $currentCode"
if ($TestInstall) {
 # Simulate an older MSI with the same UpgradeCode; all installed payload hashes must
 # match after a real upgrade. The test runner is disposable, not the user's PC.
 $oldMsi = Join-Path $build 'AeroGuide-upgrade-fixture.msi'
 $cur = [version]$version
 if ($cur.Build -gt 0) { $oldVer = "$($cur.Major).$($cur.Minor).$($cur.Build-1)" }
 elseif ($cur.Minor -gt 0) { $oldVer = "$($cur.Major).$($cur.Minor-1).99" }
 else { $oldVer = "$($cur.Major-1).99.99" }
 Build-Msi $oldVer $oldMsi
 $oldCode = Get-MsiProperty $oldMsi 'ProductCode'
 if ($oldCode -notmatch '^\{[0-9A-Fa-f-]{36}\}$' -or $oldCode -eq $currentCode) { throw "Invalid distinct MSI product code" }; Write-Host "Test predecessor product: $oldCode"
 $target = Join-Path $env:LOCALAPPDATA 'Programs\AeroGuide'
 $testData = Join-Path $env:LOCALAPPDATA 'AeroGuide'
 $dataExists = Test-Path $testData
 if ($dataExists -or (Test-Path $target)) { throw 'Installer test requires a fresh isolated CI user' }
 New-Item -ItemType Directory $testData | Out-Null
 $marker = Join-Path $testData 'ci-keep-settings.txt'
 'Do not alter this application data.' | Set-Content -LiteralPath $marker
 $msiexec = Join-Path $env:WINDIR 'System32\msiexec.exe'
 function Invoke-Msi([string]$verb,[string]$argument,[string]$log) {
   $p = Start-Process -FilePath $msiexec -ArgumentList @($verb,('"' + $argument + '"'),'/qn','/norestart','/L*v',('"' + $log + '"')) -PassThru -Wait
   if ($p.ExitCode -ne 0) { if(Test-Path $log){ Get-Content $log -Tail 100 }; throw "Installer test failed with $($p.ExitCode)" }
 }
 try {
   Invoke-Msi '/i' $oldMsi (Join-Path $build 'msi-old-install.log')
   Write-Host "Old install state $([InstallerState]::Query($oldCode)); target $target"
   if (!(Test-Path (Join-Path $target 'AeroGuide.exe'))) { throw 'Old per-user installation missing' }
   if (Get-Process -Name AeroGuide -ErrorAction SilentlyContinue) { throw 'Silent install unexpectedly launched AeroGuide' }
   # Test the real reduced-UI upgrade success path. Wait for MSI itself, not
   # its process tree, because AeroGuide is intentionally left running.
   $upgradeLog = Join-Path $build 'msi-upgrade.log'
   $upgradeStarted = Get-Date
   $upgrade = Start-Process -FilePath $msiexec -ArgumentList @('/i',('"' + $msi + '"'),'/qr','/norestart','/L*v',('"' + $upgradeLog + '"')) -PassThru
   if (!$upgrade.WaitForExit(90000)) { throw 'Interactive MSI upgrade timed out' }
   if ($upgrade.ExitCode -ne 0) { if(Test-Path $upgradeLog){Get-Content $upgradeLog -Tail 100};throw "Interactive MSI failed ($($upgrade.ExitCode))" }
   # The MSI success action is asynchronous. Do not start the application
   # ourselves: observe only the executable actually reopened by Windows Installer.
   # Slower hosted machines can take longer to create or expose this process.
   $installedExe = Join-Path $target 'AeroGuide.exe'
   function Find-ReopenedApp {
     foreach ($candidate in @(Get-Process -Name AeroGuide -ErrorAction SilentlyContinue)) {
       try {
         $exePath = $candidate.Path
         if (!$exePath) {
           $processInfo = Get-CimInstance -ClassName Win32_Process -Filter "ProcessId = $($candidate.Id)" -ErrorAction SilentlyContinue
           if ($processInfo) { $exePath = $processInfo.ExecutablePath }
         }
         if ($exePath -eq $installedExe -and !$candidate.HasExited) { return $candidate }
       } catch { }
     }
     return $null
   }
   $reopened = $null
   $watch = [Diagnostics.Stopwatch]::StartNew()
   while ($watch.Elapsed.TotalSeconds -lt 45 -and $null -eq $reopened) {
     $reopened = Find-ReopenedApp
     if ($null -eq $reopened) { Start-Sleep -Milliseconds 500 }
   }
   $watch.Stop()
   if (Test-Path $upgradeLog) {
     Write-Host 'Native MSI success-action trace:'
     Select-String -LiteralPath $upgradeLog -Pattern 'LaunchAeroGuide|UILevel =|CustomAction.*returned actual error' | ForEach-Object { Write-Host $_.Line }
   }
   if ($null -eq $reopened) {
     Write-Warning 'The upgraded application did not appear at its exact installed path after 45 seconds.'
     Get-Process -Name AeroGuide -ErrorAction SilentlyContinue | Select-Object Id,SessionId,Path | Format-Table | Out-Host
     try {
       Get-WinEvent -FilterHashtable @{LogName='Application';StartTime=$upgradeStarted;Id=1000,1001,1026} -ErrorAction Stop |
         Where-Object { $_.Message -match 'AeroGuide' } |
         Select-Object -First 8 TimeCreated,Id,ProviderName,Message | Format-List | Out-Host
     } catch { Write-Host 'No relevant application crash events available.' }
     if (Test-Path $upgradeLog) { Get-Content $upgradeLog -Tail 100 }
     throw 'MSI succeeded but the installed app did not reopen'
   }
   Write-Host "PASS: interactive major upgrade actually reopened the installed AeroGuide process (PID $($reopened.Id))."
   # Close only the just-installed instance on this disposable runner so
   # uninstall can proceed. Never run this process management on the user's PC.
   [void]$reopened.CloseMainWindow()
   if (!$reopened.WaitForExit(10000)) { $reopened.Kill();$reopened.WaitForExit() }
   Write-Host "New install state $([InstallerState]::Query($currentCode)); predecessor $([InstallerState]::Query($oldCode))"
   foreach ($name in @('AeroGuide.exe','Microsoft.Web.WebView2.Core.dll','Microsoft.Web.WebView2.WinForms.dll','WebView2Loader.dll')) {
     if ((Get-FileHash -LiteralPath (Join-Path $target $name)).Hash -ne (Get-FileHash -LiteralPath (Join-Path $out $name)).Hash) { throw "Installed file mismatch: $name" }
   }
   if ([InstallerState]::Query($currentCode) -ne 5 -or [InstallerState]::Query($oldCode) -eq 5) { throw 'Major upgrade registration failed' }
   $shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'AeroGuide.lnk'
   if (!(Test-Path $shortcut)) { throw 'Start menu shortcut missing' }
   if (!(Test-Path $marker)) { throw 'User data changed during update' }
   Invoke-Msi '/x' $currentCode (Join-Path $build 'msi-uninstall.log')
   if ((Test-Path (Join-Path $target 'AeroGuide.exe')) -or !(Test-Path $marker)) { throw 'Uninstall failed or changed application data' }
   Write-Host 'PASS: real per-user MSI installation, major upgrade, shortcut, payload verification, uninstall, and preserved app data.'
 } finally {
   # Clean only products and the fixture-owned data created on the CI runner.
   Get-Process -Name AeroGuide -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq (Join-Path $target 'AeroGuide.exe')} | ForEach-Object {try{$_.Kill();$_.WaitForExit()}catch{}}
   if ([InstallerState]::Query($currentCode) -eq 5) { Invoke-Msi '/x' $currentCode (Join-Path $build 'msi-clean-new.log') }
   if ([InstallerState]::Query($oldCode) -eq 5) { Invoke-Msi '/x' $oldCode (Join-Path $build 'msi-clean-old.log') }
   if (Test-Path $marker) { Remove-Item -LiteralPath $marker }
   if ((Test-Path $testData) -and !(Get-ChildItem -LiteralPath $testData -Force)) { Remove-Item -LiteralPath $testData }
 }
}
Write-Host "PASS: Windows Installer package: $msi"
