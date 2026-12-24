# Makes dist\release\TITAN-Setup.exe: the whole program in one file, for PCs without .NET.
# Include the compact multilingual recognizer when available. Larger optional models stay separate.
$ErrorActionPreference = 'Stop'
$userSdk = Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet'
if (Test-Path (Join-Path $userSdk 'sdk\10.*')) { $env:PATH = "$userSdk;$env:PATH" }
$root = Split-Path $PSScriptRoot; $stage = Join-Path $root 'dist\stage'; $out = Join-Path $root 'dist\release'
if (Test-Path -LiteralPath $stage) {
    $resolved = (Resolve-Path -LiteralPath $stage).Path
    if ($resolved -ne [IO.Path]::GetFullPath((Join-Path $root 'dist\stage'))) { throw 'Unexpected staging path.' }
    foreach ($dir in $root, (Join-Path $root 'dist'), $resolved) {
        if ((Get-Item -LiteralPath $dir).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Cannot clear a linked staging folder.' }
    }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
New-Item -ItemType Directory -Force $stage, $out | Out-Null
# The settings window comes last: its WindowsBase.dll is the complete one, and the others get by with it.
foreach ($p in 'Titan.Service', 'Titan.Cli', 'Titan.Spatial', 'Titan.Control') { dotnet publish (Join-Path $root "src\$p") -c Release -r win-x64 --self-contained true -v q --nologo -p:DebugType=none -p:GenerateDocumentationFile=false -o (Join-Path $stage 'app'); if ($LASTEXITCODE) { throw "Publishing $p failed." } }

$web=Join-Path $root 'src\Titan.Browser'
if (!(Test-Path "$web\node_modules\playwright-core")) { npm.cmd ci --prefix $web --ignore-scripts --no-fund --no-audit; if ($LASTEXITCODE){throw 'Browser dependency failed'} }
Copy-Item -LiteralPath $web -Destination "$stage\app\browser" -Recurse
# Optional Vulkan speech worker. The main app can always run on the bundled CPU runtime.
$asrOutput = Join-Path $stage 'app\asr'
dotnet publish (Join-Path $root 'src\Titan.ASR') -c Release -r win-x64 --self-contained false -v q --nologo -p:DebugType=none -o $asrOutput
if ($LASTEXITCODE) { throw 'Publishing the GPU voice worker failed.' }
# Beside the program: fonts and sounds, the three small voice models (21 MB), the guides.
New-Item -ItemType Directory -Force (Join-Path $stage 'assets'), (Join-Path $stage 'docs'), (Join-Path $stage 'models\audio') | Out-Null
Copy-Item (Join-Path $root 'assets\cues.json'), (Join-Path $root 'assets\titan.ico') (Join-Path $stage 'assets'); Copy-Item -Recurse (Join-Path $root 'assets\fonts') (Join-Path $stage 'assets'); New-Item -ItemType Directory (Join-Path $stage 'assets\sounds') | Out-Null; Copy-Item -Recurse (Join-Path $root 'assets\sounds\v2') (Join-Path $stage 'assets\sounds')
$small = Join-Path $root 'models\audio'; $kws = 'sherpa-onnx-kws-zipformer-gigaspeech-3.3M-2024-01-01'; if (-not (Test-Path (Join-Path $small 'silero_vad.onnx'))) { throw 'The small voice models are missing. Run: bash scripts/get-models.sh small' }
Copy-Item (Join-Path $small 'silero_vad.onnx'), (Join-Path $small 'gtcrn_simple.onnx') (Join-Path $stage 'models\audio'); New-Item -ItemType Directory (Join-Path $stage "models\audio\$kws") | Out-Null
$speech = Get-Content (Join-Path $root 'src\Titan.Service\Voice\Speech.cs') -Raw; foreach ($f in ([regex]::Matches($speech, 'Where\.Kws\("([^"]+)"\)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique)) { Copy-Item (Join-Path $small "$kws\$f") (Join-Path $stage "models\audio\$kws") }
$asr = Join-Path $root 'models\asr\ggml-small-q5_1.bin'
$cpu = Join-Path $root 'models\bin\whisper\Release'
if ((Test-Path -LiteralPath $asr) -and (Test-Path -LiteralPath (Join-Path $cpu 'whisper-server.exe'))) {
    if ((Get-FileHash -LiteralPath $asr).Hash -ne 'ae85e4a935d7a567bd102fe55afc16bb595bdb618e11b2fc7591bc08120411bb') { throw 'Incomplete Whisper model.' }
    $runtime = Join-Path $stage 'models\bin\whisper\Release'
    $models = Join-Path $stage 'models\asr'
    New-Item -ItemType Directory -Force $runtime,$models | Out-Null
    Copy-Item -LiteralPath $asr -Destination $models
    Copy-Item -Path "$cpu\*.dll","$cpu\whisper-server.exe" -Destination $runtime
    Copy-Item -Path "$root\docs\whisper*-LICENSE.txt" -Destination (Join-Path $stage 'docs')
}
foreach ($f in 'INTEGRATIONS.md', 'SECURITY.md', 'THIRD_PARTY_LICENSES.md') { Copy-Item (Join-Path $root "docs\$f") (Join-Path $stage 'docs') }; Copy-Item (Join-Path $root 'LICENSE'), (Join-Path $root 'NOTICE.md') $stage; Copy-Item -Recurse (Join-Path $root 'extension'), (Join-Path $root 'cloud') $stage

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'; $src = Join-Path $root 'src\Titan.Setup\Setup.cs'; $icon = Join-Path $root 'assets\titan.ico'; $manifest = Join-Path $root 'src\Titan.Setup\app.manifest'
$refs = '/r:System.IO.Compression.dll', '/r:System.IO.Compression.FileSystem.dll', '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll'
& $csc /nologo /target:winexe /optimize+ /platform:x64 "/win32icon:$icon" "/win32manifest:$manifest" $refs "/out:$(Join-Path $stage 'Uninstall.exe')" $src; if ($LASTEXITCODE) { throw 'Building the uninstaller failed.' }
$zip = Join-Path $root 'dist\payload.zip'; if (Test-Path $zip) { Remove-Item $zip }; Add-Type -AssemblyName System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, 'Optimal', $false)
$exe = Join-Path $out "TITAN-Setup.exe"; & $csc /nologo /target:winexe /optimize+ /platform:x64 "/win32icon:$icon" "/win32manifest:$manifest" $refs "/resource:$zip,payload.zip" "/out:$exe" $src; if ($LASTEXITCODE) { throw 'Building the installer failed.' }
$portable = Join-Path $out 'TITAN.exe'
& $csc /nologo /target:winexe /optimize+ /platform:x64 "/win32icon:$icon" "/win32manifest:$manifest" $refs "/resource:$zip,payload.zip" "/out:$portable" (Join-Path $root 'src\Titan.Setup\Portable.cs')
if ($LASTEXITCODE) { throw 'Building portable TITAN failed.' }
Remove-Item -LiteralPath $zip
@($exe,$portable) | ForEach-Object {
    '{0}  {1}' -f (Get-FileHash -LiteralPath $_).Hash, (Split-Path $_ -Leaf)
} | Set-Content -Encoding ASCII (Join-Path $out 'SHA256.txt')
"{0}  {1:0} MB, installed {2:0} MB" -f $exe, ((Get-Item $exe).Length / 1MB), ((Get-ChildItem -Recurse $stage | Measure-Object Length -Sum).Sum / 1MB)
