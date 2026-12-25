# Rebuilds the compiled shaders. Needed only after editing the .hlsl files; requires a Windows SDK.
$root = Split-Path $PSScriptRoot
$fxc = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\fxc.exe" | Sort-Object FullName | Select-Object -Last 1
foreach ($name in 'Sky', 'Tunnel') {
    & $fxc.FullName /nologo /T ps_4_0 /O3 /E main /Fo "$root\World\$name.cso" "$root\World\$name.hlsl"
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
