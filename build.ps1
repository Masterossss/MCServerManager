$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$sdk=dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.+)\]'){throw 'Install a recent .NET SDK'}
$csc=Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
$fx=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$refs=foreach($lib in 'mscorlib','System','System.Core','System.Xml','System.Xaml','System.Management','System.Web.Extensions','System.Drawing','System.Windows.Forms','System.IO.Compression','System.IO.Compression.FileSystem','System.Net.Http','System.Runtime.Serialization','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase'){
    "/reference:$fx\$lib.dll"
}
$src=Get-ChildItem -Path src\*.cs -Exclude IconMaker.cs | ForEach-Object {$_.FullName}
New-Item -ItemType Directory -Path bin -Force | Out-Null
& dotnet $csc /nologo /nostdlib /target:winexe /platform:x64 /optimize+ /codepage:65001 /out:bin\MCServerManager.exe /win32icon:src\Cobblemon.ico /resource:src\Panel.xaml,Panel.xaml /resource:src\Cobblemon.ico,Cobblemon.ico @refs @src
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Copy-Item -LiteralPath 'Launch.ps1','使用说明.txt' -Destination bin -Force
