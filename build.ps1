# Builds GearJuice.exe with the C# compiler that ships with Windows. Exit the tray app first.
# build.ps1 -Test runs the checks against simulated devices instead.
param([switch]$Test)
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$src = 'Hid.cs', 'Readers.cs', 'SteelSeries.cs', 'HyperX.cs', 'Corsair.cs', 'Asus.cs', 'Compx.cs', 'RazerHeadsets.cs', 'PageMice.cs', 'AttackShark.cs', 'Nintendo.cs', 'Settings.cs', 'Engine.cs', 'History.cs', 'Art.cs', 'Look.cs', 'Brand.cs', 'Cell.cs', 'Chart.cs', 'Strip.cs', 'Room.cs', 'Card.cs', 'Mic.cs', 'Overlay.cs', 'MainWindow.cs', 'Widget.cs', 'Store.cs', 'Tray.cs' | ForEach-Object { "$PSScriptRoot\$_" }
$md = "$env:WINDIR\System32\WinMetadata" # describes the parts of Windows that Store apps use
$common = @('/nologo', "/lib:$net\WPF", '/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,WindowsFormsIntegration.dll,System.Xaml.dll,UIAutomationClient.dll,UIAutomationTypes.dll', "/r:$md\Windows.ApplicationModel.winmd,$md\Windows.Foundation.winmd,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll", "/resource:$PSScriptRoot\Theme.xaml,Theme.xaml")
if ($Test) {
    $exe = "$env:TEMP\GearJuiceTests.exe"
    & "$net\csc.exe" $common /main:Tests "/out:$exe" "$PSScriptRoot\tests\Tests.cs" "$PSScriptRoot\tests\DeviceTests.cs" $src
    if ($LASTEXITCODE -eq 0) { & $exe }
} else {
    $icon = if (Test-Path "$PSScriptRoot\app.ico") { "/win32icon:$PSScriptRoot\app.ico" }
    & "$net\csc.exe" $common $icon /target:winexe /optimize+ "/out:$PSScriptRoot\GearJuice.exe" $src
}
exit $LASTEXITCODE
