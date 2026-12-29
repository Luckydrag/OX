#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$LmbArchive,
    [Parameter(Mandatory)][string]$Destination
)
# Private local installation only. No driver, no game files, no network fetches.
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$here=$PSScriptRoot
$assets=Get-Content -LiteralPath "$here\runtime.lock.json" -Raw|ConvertFrom-Json -AsHashtable
$lock=Get-Content -LiteralPath "$here\engine.lock.json" -Raw|ConvertFrom-Json -AsHashtable
$Work=(Resolve-Path -LiteralPath $Work).ProviderPath
$zip=(Resolve-Path -LiteralPath $LmbArchive).ProviderPath
$out=[IO.Path]::GetFullPath($Destination)
if(Test-Path -LiteralPath $out){throw 'Use a new empty destination path.'}
if($out.StartsWith([IO.Path]::GetFullPath("$here\..")+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Stage outside the repository.'}
if((Get-FileHash -LiteralPath $zip).Hash -ne $assets.sha256){throw 'Expected the original full LarpMoreBetter-0.8.1.zip'}
$evidence=Get-Content -LiteralPath "$Work\result.json" -Raw|ConvertFrom-Json -AsHashtable
$exe="$Work\out\x86_64-pc-windows-msvc\release\larp.exe"
if($evidence.basePatch -ne $lock.basePatch -or $evidence.patch -ne $lock.patch -or $evidence.upstream -ne $lock.commit -or
   $evidence.exe -ne (Get-FileHash -LiteralPath $exe).Hash){throw 'Engine or build receipt mismatch'}
$private="$out\R4"
$dest="$private\release-r4"
[void][IO.Directory]::CreateDirectory("$dest\bin")
$hashes=[ordered]@{}
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try {
    foreach($key in $assets.files.Keys){
        if($key -notmatch '^bin/([a-zA-Z0-9_-]+/)?[a-zA-Z0-9_.-]+\.(dll|ini|txt|json)$'){throw "Unexpected asset path $key"}
        $item=$archive.GetEntry($assets.prefix+$key)
        if(!$item){throw "Missing $key"}
        $file=Join-Path $dest $key
        [void][IO.Directory]::CreateDirectory((Split-Path -Parent $file))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($item,$file,$false)
        $h=(Get-FileHash -LiteralPath $file).Hash
        if($h -ne $assets.files[$key]){throw "Mismatch $key"}
        $hashes[$key]=$h
    }
} finally {$archive.Dispose()}
Copy-Item -LiteralPath $exe -Destination "$dest\bin\larp.exe"
Copy-Item -LiteralPath "$here\..\profiles\shader_tune_table.json" -Destination "$dest\bin"
foreach($key in 'bin/larp.exe','bin/shader_tune_table.json'){$hashes[$key]=(Get-FileHash -LiteralPath "$dest\$key").Hash}
if($hashes['bin/larp.exe'] -ne $evidence.exe){throw 'Bad engine copy'}
foreach($profile in 'lmb.toml','lmb-4060.toml'){Copy-Item -LiteralPath "$here\..\profiles\$profile" -Destination $private}
$receipt="$private\receipt-r4.json"
$hashes|ConvertTo-Json -Compress|Set-Content -LiteralPath $receipt -NoNewline -Encoding utf8
$pin=(Get-FileHash -LiteralPath $receipt).Hash
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$project="$here\..\Launcher\OX.csproj"
& dotnet publish $project -c Release -o $out --self-contained false --artifacts-path "$Work\dotnet-artifacts" -p:OXReceiptSHA256=$pin -p:DebugType=None -p:DebugSymbols=false -p:ContinuousIntegrationBuild=true --nologo
if($LASTEXITCODE -ne 0 -or !(Test-Path -LiteralPath "$out\OX.exe")){throw 'Launcher failed to build'}
foreach($doc in 'LICENSE','README.md'){Copy-Item -LiteralPath "$here\..\$doc" -Destination $out}
Copy-Item -LiteralPath "$Work\src\CREDITS.md" -Destination $out
# Only our launcher and the verified local engine are executable programs.
$allowed=@("$out\OX.exe","$dest\bin\larp.exe")
foreach($file in Get-ChildItem -LiteralPath $out -File -Recurse -Force) {
    if($file.Extension -in '.inf','.sys','.cat','.msi','.cab','.msix','.msu' -or
       ($file.Extension -eq '.exe' -and $file.FullName -notin $allowed)) {
        throw "Unexpected installer or driver component in output: $($file.Name)"
    }
}
Write-Output "OX S29 Community built in $out with $($hashes.Count) files checked. Receipt $pin"
