#requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$LmbArchive,
    [ValidateRange(1,32)][int]$Jobs=6,
    [switch]$Offline
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$Work=(Resolve-Path -LiteralPath $Work).ProviderPath
$src="$Work\src"
$triplet='x86_64-pc-windows-msvc'
$pin=Get-Content "$PSScriptRoot\engine.lock.json" -Raw | ConvertFrom-Json -AsHashtable
$lib=Get-Content "$PSScriptRoot\runtime.lock.json" -Raw | ConvertFrom-Json -AsHashtable
$pkg=(Resolve-Path -LiteralPath $LmbArchive).ProviderPath
if((Get-FileHash -LiteralPath $pkg).Hash -ne $lib.sha256){throw 'Wrong LMB 0.8.1 archive'}
foreach($key in $pin.files.Keys) {
    if((Get-FileHash -LiteralPath "$src\$key").Hash -ne $pin.files[$key]){throw "Modified file $key"}
}
$dest="$Work\out\$triplet\debug\deps\D3D12"
[void][IO.Directory]::CreateDirectory($dest)
$file="$dest\D3D12Core.dll"
$entry='bin/D3D12/D3D12Core.dll'
if(!(Test-Path -LiteralPath $file)){
    $zip=[IO.Compression.ZipFile]::OpenRead($pkg)
    try { [IO.Compression.ZipFileExtensions]::ExtractToFile($zip.GetEntry($lib.prefix+$entry),$file,$false) }
    finally {$zip.Dispose()}
}
if((Get-FileHash -LiteralPath $file).Hash -ne $lib.files[$entry]){throw 'Wrong Agility SDK'}
Push-Location -LiteralPath $src
try {
    $tree=$Work
    foreach($pair in Get-ChildItem Env: | Where-Object Name -Match '^(LARP_|LMB_|VODKA_)'){
        [Environment]::SetEnvironmentVariable($pair.Name,$null,'Process')
    }
    # No external HLSL overrides in the community source tree.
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
    $env:LARP_R4_KEPT='1'
    $env:LARP_R4_RAY_SPAN='1'
    $env:LARP_R4_GLASS_MATCH='1'
    $env:LARP_R4_EDGE_RAYS='1'
    $env:LARP_R4_COMPACT_YIELD='1'
    $env:LARP_HOST_OFFLOCK_PREP='1'
    foreach($flag in 'S29_MENU','S29_TILES','S29_WAVE','S29_CONTACT','S29_RETRY','TABLE_RESERVE','SHADE_PLANE','SHADE_PRECISION') {
        [Environment]::SetEnvironmentVariable("LARP_R4_$flag",'1','Process')
    }
    $shaderArgs=@('test','-p','larp-shader','--lib')+$argsBuild
    & cargo @shaderArgs -- s29 rr_raw reserve_light raw_weight scoped --test-threads=1
    if($LASTEXITCODE){throw 'Shader checks failed'}
    $testArgs=@('test','-p','larp-gpu','--lib')+$argsBuild
    & cargo @testArgs -- legacy_windows_blobs_are_ignored_and_incomplete_identity_reuses_only_memory s27_ s28_ s29_ pending_compact static_compaction_ owned_compaction_ rrraw::guides::water:: --test-threads=1
    if($LASTEXITCODE){throw 'Engine checks failed'}
    & cargo @testArgs -- --ignored offlock_prep_tests:: rt::static_compaction_hardware_tests:: pipeline::blobs::hardware_test::native_windows_compute_blob_dispatch --test-threads=1
    if($LASTEXITCODE){throw 'GPU checks failed'}
}finally{Pop-Location}
