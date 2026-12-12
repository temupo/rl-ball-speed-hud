# Builds BallSpeedHUD.exe with the C# compiler that ships with Windows (.NET Framework 4).
$ErrorActionPreference = 'Stop'
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /optimize+ /platform:anycpu `
    "/out:$here\BallSpeedHUD.exe" `
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.Core.dll `
    "$here\src\BallSpeedHUD.cs"
if ($LASTEXITCODE -ne 0) { throw "Build failed" }
Write-Host "Built $here\BallSpeedHUD.exe"
