#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Work,
    [string]$Dxc,
    [ValidateRange(1,32)][int]$Jobs = 6,
    [switch]$Offline,
    [string]$Mirror,
    [switch]$PrepareOnly
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$here = $PSScriptRoot
$pin = Get-Content -LiteralPath "$here\engine.lock.json" -Raw | ConvertFrom-Json -AsHashtable
$tree = [IO.Path]::GetFullPath($Work)
if (!$IsWindows -or ![Environment]::Is64BitProcess) { throw 'Use an x64 Windows PowerShell 7 process.' }
$src = Join-Path $tree 'src'
$triplet = 'x86_64-pc-windows-msvc'
function Invoke-Checked([string]$Command, [string[]]$Params) {
    & $Command @Params
    if ($LASTEXITCODE -ne 0) { throw "$Command failed with exit code $LASTEXITCODE" }
}
function Assert-Hash([string]$File, [string]$Expected) {
    if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -ne $Expected) {
        throw "SHA-256 mismatch for $File"
    }
}
$basePatch = Join-Path $here 'LMB-0.8.1-to-OX-S27.patch'
$patch = Join-Path $here 'OX-S27-to-S29.patch'
Assert-Hash $basePatch $pin.basePatch
Assert-Hash $patch $pin.patch
if (Test-Path -LiteralPath $tree) { throw 'Work must be a NEW folder. Nothing is overwritten.' }
if ($tree.StartsWith([IO.Path]::GetFullPath("$here\..")+'\',[StringComparison]::OrdinalIgnoreCase)) {throw 'Build outside the source checkout.'}
if ($Offline -and !$Mirror) { throw 'Provide a local Git mirror for offline mode.' }
if ($Mirror) {
    $from = (Resolve-Path -LiteralPath $Mirror).ProviderPath
    if (!(Test-Path -LiteralPath $from -PathType Container)) {throw 'Mirror must be a local Git folder.'}
} else { $from = $pin.upstream }
if (!$PrepareOnly -and $Dxc) {
    $Dxc = (Resolve-Path -LiteralPath $Dxc).ProviderPath
    $sdk = Split-Path $Dxc -Parent
    foreach($name in $pin.dxc.Keys) { Assert-Hash "$sdk\$name" $pin.dxc[$name] }
    Assert-Hash $Dxc $pin.dxc['dxc.exe']
}
[void][IO.Directory]::CreateDirectory($tree)
[void][IO.Directory]::CreateDirectory("$tree\empty-hooks")
$git = @('-c','core.autocrlf=false','-c','core.longpaths=true','-c',"core.hooksPath=$tree\empty-hooks")
Invoke-Checked git ($git + @('init','--quiet',$src))
$git += @('-C',$src)
Invoke-Checked git ($git + @('fetch','--no-tags','--depth=1',$from,('refs/tags/'+$pin.tag)))
$commit = & git @git rev-parse 'FETCH_HEAD^{commit}'
if ($LASTEXITCODE -ne 0 -or $commit -ne $pin.commit) {throw 'Unexpected upstream commit'}
$upTree = & git @git rev-parse 'FETCH_HEAD^{tree}'
if ($LASTEXITCODE -ne 0 -or $upTree -ne $pin.tree) {throw 'Unexpected upstream tree'}
Invoke-Checked git ($git + @('checkout','-q','--detach',$commit))
foreach($delta in @($basePatch,$patch)) {
    Invoke-Checked git ($git + @('apply','--check','--whitespace=nowarn',$delta))
    Invoke-Checked git ($git + @('apply','--whitespace=nowarn',$delta))
}
foreach($key in $pin.files.Keys) { Assert-Hash "$src\$key" $pin.files[$key] }
Assert-Hash "$src\Cargo.lock" $pin.cargo
Write-Output "OX S29 verified $($pin.files.Count) changed sources against $commit"
if ($PrepareOnly) { return }
Push-Location -LiteralPath $src
try {
    foreach($pair in Get-ChildItem Env: | Where-Object Name -Match '^(LARP_|LMB_|VODKA_)'){
        [Environment]::SetEnvironmentVariable($pair.Name,$null,'Process')
    }
    # No external HLSL overrides in the community source tree.
    $env:DXC=$null
    if ($Dxc) {
        $env:DXC=$Dxc
        $env:LARP_DXIL="$sdk\dxil.dll"
        $env:Path=$sdk+';'+$env:Path
    }
    $env:LARP_DXC_JOBS='2'
    $env:CARGO_TARGET_DIR="$tree\out"
    $env:CARGO_INCREMENTAL='0'
    $env:CARGO_PROFILE_RELEASE_DEBUG='0'
    $env:CARGO_PROFILE_TEST_DEBUG='0'
    $env:CARGO_PROFILE_DEV_DEBUG='0'
    $env:RUSTFLAGS=$null
    $env:RUSTUP_TOOLCHAIN=$pin.rust
    $env:CARGO_BUILD_JOBS="$Jobs"
    $env:CARGO_NET_OFFLINE=if($Offline){'true'}else{'false'}
    $env:SOURCE_DATE_EPOCH='1798329600'
    $env:TMP=$env:TEMP=[IO.Directory]::CreateDirectory("$tree\tmp").FullName
    $cargoHome = if($env:CARGO_HOME){$env:CARGO_HOME}else{Join-Path $HOME '.cargo'}
    $env:CARGO_ENCODED_RUSTFLAGS = @('-Ctarget-cpu=x86-64-v3','-Clink-arg=/Brepro',"--remap-path-prefix=$tree=/ox","--remap-path-prefix=$cargoHome=/cargo") -join [char]31
    $rv=& rustc -Vv
    if ($LASTEXITCODE -ne 0 -or $rv -notcontains "commit-hash: $($pin.rustCommit)") {throw 'Wrong Rust version'}
    $rv | Set-Content -LiteralPath "$tree\rust.txt" -Encoding utf8
    $argsBuild=@('--target',$triplet,'--locked','--message-format','short')
    if ($Offline) { $argsBuild+='--offline' }
    Invoke-Checked cargo (@('build','--release','-p','larp','--bin','larp')+$argsBuild)
    $exe="$tree\out\$triplet\release\larp.exe"
    $hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    [ordered]@{ upstream=$commit; basePatch=$pin.basePatch; patch=$pin.patch; exe=$hash; msvc=$env:VCToolsVersion; sdk=$env:WindowsSDKVersion; rust=$pin.rust; sourceFiles=$pin.files.Count } | ConvertTo-Json | Set-Content -LiteralPath "$tree\result.json" -Encoding utf8
    Write-Output "SHA-256 $hash $exe"
} finally { Pop-Location }
