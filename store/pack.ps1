# Builds the Microsoft Store package from the same code as the normal app. The result is store\out\BatteryTray.msix.
# Needs makeappx.exe and makepri.exe from Microsoft's Windows SDK build tools, in store\tools or an installed Windows SDK.
# pack.ps1 -Register also installs it for testing on this PC, which needs Developer Mode.
param([switch]$Register)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $out = "$PSScriptRoot\out"; $app = "$out\app"
$net = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"; $md = "$env:WINDIR\System32\WinMetadata"

function Find-Tool($name) {
    $t = Get-ChildItem "$PSScriptRoot\tools", "${env:ProgramFiles(x86)}\Windows Kits\10\bin" -Recurse -Filter $name -ErrorAction SilentlyContinue | Where-Object FullName -match '\\x64\\' | Sort-Object FullName | Select-Object -Last 1
    if (!$t) { throw "$name was not found. See the top of this script." }
    $t.FullName
}
function Invoke-Tool { $exe, $rest = $args; $o = & $exe $rest; if ($LASTEXITCODE) { $o | Write-Host; throw "$(Split-Path $exe -Leaf) failed" } }
$makepri = Find-Tool makepri.exe; $makeappx = Find-Tool makeappx.exe

# An earlier test copy runs from this folder, so close that one first. Any other copy is left alone.
Get-Process BatteryTray -ErrorAction SilentlyContinue | Where-Object Path -like "$app\*" | ForEach-Object { Stop-Process -Id $_.Id; $_.WaitForExit(5000) | Out-Null }
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
New-Item -ItemType Directory $app | Out-Null

$src = 'Hid', 'Readers', 'SteelSeries', 'HyperX', 'Corsair', 'Asus', 'Compx', 'RazerHeadsets', 'PageMice', 'AttackShark', 'Nintendo', 'Settings', 'Engine', 'History', 'Art', 'Look', 'Cell', 'Chart', 'Strip', 'Room', 'Card', 'Mic', 'Overlay', 'MainWindow', 'Widget', 'Store', 'Tray' | ForEach-Object { "$root\$_.cs" }
$refs = @('/nologo', '/optimize+', "/lib:$net\WPF", '/r:PresentationCore.dll,PresentationFramework.dll,WindowsBase.dll,WindowsFormsIntegration.dll,System.Xaml.dll,UIAutomationClient.dll,UIAutomationTypes.dll',
    "/r:$md\Windows.ApplicationModel.winmd,$md\Windows.Foundation.winmd,System.Runtime.dll,System.Runtime.WindowsRuntime.dll,System.Runtime.InteropServices.WindowsRuntime.dll", "/resource:$root\Theme.xaml,Theme.xaml")
Invoke-Tool "$net\csc.exe" @refs /target:winexe "/win32icon:$root\app.ico" "/out:$app\BatteryTray.exe" @src
Invoke-Tool "$net\csc.exe" @refs /main:Icons "/out:$out\Icons.exe" "$PSScriptRoot\Icons.cs" @src
Invoke-Tool "$out\Icons.exe" "$app\Assets"

$id = Get-Content "$PSScriptRoot\identity.json" -Raw | ConvertFrom-Json
$xml = Get-Content "$PSScriptRoot\AppxManifest.xml" -Raw
foreach ($p in $id.PSObject.Properties) { $xml = $xml.Replace("{$($p.Name)}", [Security.SecurityElement]::Escape($p.Value)) }
$version = [Reflection.AssemblyName]::GetAssemblyName("$app\BatteryTray.exe").Version.ToString(3) + '.0' # the Store keeps the last part for itself
[IO.File]::WriteAllText("$app\AppxManifest.xml", $xml.Replace('{Version}', $version))

Invoke-Tool $makepri createconfig /cf "$out\priconfig.xml" /dq en-GB /pv 10.0.0 /o
$config = [xml](Get-Content "$out\priconfig.xml" -Raw) # one package holds every icon size, so nothing is split off
$config.resources.RemoveChild($config.resources.packaging) | Out-Null; $config.Save("$out\priconfig.xml")
Invoke-Tool $makepri new /pr $app /cf "$out\priconfig.xml" /mn "$app\AppxManifest.xml" /of "$app\resources.pri" /o
Invoke-Tool $makeappx pack /d $app /p "$out\BatteryTray.msix" /o
Get-Item "$out\BatteryTray.msix" | ForEach-Object { "Built $($_.FullName), version $version, $([math]::Round($_.Length / 1KB)) KB" }

if ($Register) { Add-AppxPackage -Register "$app\AppxManifest.xml" -ForceApplicationShutdown; "Installed for testing as $($id.Name)" }
