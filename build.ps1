# Rebuilds BatteryTray.exe with the C# compiler that ships with Windows. Exit the tray app first.
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /target:winexe /optimize+ "/out:$PSScriptRoot\BatteryTray.exe" "$PSScriptRoot\BatteryTray.cs"
