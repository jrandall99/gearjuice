# Builds BatteryTray.exe with the C# compiler that ships with Windows. Exit the tray app first.
# build.ps1 -Test runs the checks against simulated devices instead.
param([switch]$Test)
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = 'Hid.cs', 'Readers.cs', 'Art.cs', 'App.cs' | ForEach-Object { "$PSScriptRoot\$_" }
if ($Test) {
    $exe = "$env:TEMP\BatteryTrayTests.exe"
    & $csc /nologo /main:Tests "/out:$exe" "$PSScriptRoot\tests\Tests.cs" $src
    if ($LASTEXITCODE -eq 0) { & $exe }
} else {
    & $csc /nologo /target:winexe /optimize+ "/out:$PSScriptRoot\BatteryTray.exe" $src
}
exit $LASTEXITCODE
