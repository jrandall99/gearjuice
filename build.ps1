# Builds BatteryTray.exe with the C# compiler that ships with Windows. Exit the tray app first.
# build.ps1 -Test runs the checks against simulated devices instead.
param([switch]$Test)
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$src = 'Hid.cs', 'Readers.cs', 'Settings.cs', 'Engine.cs', 'Art.cs', 'Look.cs', 'MainWindow.cs', 'Widget.cs', 'Tray.cs' | ForEach-Object { "$PSScriptRoot\$_" }
$common = @('/nologo', "/lib:$net\WPF", '/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,WindowsFormsIntegration.dll,System.Xaml.dll', "/resource:$PSScriptRoot\Theme.xaml,Theme.xaml")
if ($Test) {
    $exe = "$env:TEMP\BatteryTrayTests.exe"
    & "$net\csc.exe" $common /main:Tests "/out:$exe" "$PSScriptRoot\tests\Tests.cs" $src
    if ($LASTEXITCODE -eq 0) { & $exe }
} else {
    $icon = if (Test-Path "$PSScriptRoot\app.ico") { "/win32icon:$PSScriptRoot\app.ico" }
    & "$net\csc.exe" $common $icon /target:winexe /optimize+ "/out:$PSScriptRoot\BatteryTray.exe" $src
}
exit $LASTEXITCODE
