$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$root=Split-Path $PSScriptRoot -Parent
$out=Join-Path $PSScriptRoot 'bin'
New-Item -ItemType Directory -Force $out | Out-Null
$fixture=Join-Path $out 'PatchFixture.exe'
$harness=Join-Path $out 'IntegrationTest.exe'
& $compiler /nologo /target:exe /platform:x64 "/out:$fixture" (Join-Path $PSScriptRoot 'PatchFixture.cs')
if($LASTEXITCODE -ne 0){throw 'Fixture build failed'}
$source=@(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' | ForEach-Object FullName)
& $compiler /nologo /codepage:65001 /target:exe /platform:x64 /main:IntegrationTest /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Xml.Linq.dll "/out:$harness" (Join-Path $PSScriptRoot 'IntegrationTest.cs') $source
if($LASTEXITCODE -ne 0){throw 'Harness build failed'}
& $harness $fixture
if($LASTEXITCODE -ne 0){throw 'Integration checks failed'}
