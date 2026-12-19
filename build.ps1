$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(-not (Test-Path -LiteralPath $compiler)){throw 'The .NET Framework C# compiler is missing.'}
$bin=Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$source=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
$exe=Join-Path $bin 'ItemDelayFix.exe'
$icon=Join-Path $PSScriptRoot 'assets\app.ico'
$profile=Join-Path $PSScriptRoot 'profiles\original.xml'
& $compiler /nologo /codepage:65001 /target:winexe /main:ItemDelayFix.Program /platform:x64 /optimize+ /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Xml.Linq.dll "/win32icon:$icon" "/resource:$profile,ItemDelayFix.original.xml" "/out:$exe" $source
if($LASTEXITCODE -ne 0){throw 'Build failed.'}
Write-Output "Built: $exe"
