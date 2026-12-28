# Windows PowerShell 5.1 or newer. Without -Sign this only verifies existing signatures.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Directory,
    [switch]$Sign,
    [switch]$SkipIfNoCertificate,
    [scriptblock]$CustomSigner
)
$ErrorActionPreference = 'Stop'
$thumbprint = '8E5F26CEAC48D22B8C85AAE905D97FC7DE043390'
$root = (Get-Item -LiteralPath $Directory -Force).FullName
$data = 'Find That Needle!_Data'
$own = @(
    'Find That Needle!.exe'
    "$data\Managed\Assembly-CSharp.dll"
    "$data\Managed\EmbeddedServer.dll"
    "$data\Managed\EmbeddedServer.Mod.dll"
    "$data\Plugins\x86_64\lib_burst_generated.dll"
)

function Get-PlayerFile([string]$RelativePath) {
    $item = Get-Item -LiteralPath $root -Force
    foreach ($part in $RelativePath.Split('\')) {
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected player directory: $item"
        }
        $item = Get-Item -LiteralPath (Join-Path $item.FullName $part) -Force
    }
    if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "Unexpected player file: $item"
    }
    return $item.FullName
}

function Find-NeedleSignTool {
    $tool = $env:NEEDLE_SIGNTOOL
    if (!$tool) {
        $kits = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
        foreach ($folder in $kits,"$PSScriptRoot\..\Library\WindowsSdkTools\bin") {
            if (!(Test-Path -LiteralPath $folder -PathType Container)) { continue }
            $tool = Get-ChildItem -LiteralPath $folder -Directory |
                Where-Object { $_.Name -match '^\d+\.\d+\.\d+\.\d+$' } |
                Sort-Object { [version]$_.Name } -Descending |
                ForEach-Object { Join-Path $_.FullName 'x64\signtool.exe' } |
                Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } |
                Select-Object -First 1
            if ($tool) { break }
        }
    }
    if (!$tool) { throw 'Install Windows SDK Signing Tools or set NEEDLE_SIGNTOOL to signtool.exe.' }
    $tool = (Get-Item -LiteralPath $tool).FullName
    $sig = Get-AuthenticodeSignature -LiteralPath $tool
    if ((Split-Path $tool -Leaf) -ne 'signtool.exe' -or $sig.Status -ne 'Valid' -or
        $sig.SignerCertificate.Subject -notmatch 'O=Microsoft Corporation,') {
        throw "Cannot verify Microsoft SignTool: $tool"
    }
    return $tool
}

function Assert-NeedleSignature([string]$Path) {
    $sig = Get-AuthenticodeSignature -LiteralPath $Path
    if ($sig.Status -ne 'Valid' -or !$sig.TimeStamperCertificate -or
        $sig.SignerCertificate.Thumbprint -ne $thumbprint) {
        throw "Expected a valid timestamped LORKULUP signature: $Path ($($sig.Status))"
    }
    # Windows has verified trust. Check the digest and embedded RFC 3161 attribute as well.
    $reader = [IO.BinaryReader]::new([IO.File]::OpenRead($Path))
    try {
        $reader.BaseStream.Position = 60
        $optional = $reader.ReadUInt32() + 24
        $reader.BaseStream.Position = $optional
        $magic = $reader.ReadUInt16()
        if ($magic -notin 0x10b,0x20b) { throw "Unsupported PE: $Path" }
        $offset = if ($magic -eq 0x20b) { 144 } else { 128 }
        $reader.BaseStream.Position = $optional + $offset
        $reader.BaseStream.Position = $reader.ReadUInt32()
        $size = $reader.ReadUInt32()
        $reader.BaseStream.Position += 4
        if ($size -le 8 -or $size -gt 16MB -or $size - 8 -gt $reader.BaseStream.Length - $reader.BaseStream.Position) {
            throw "Invalid WIN_CERTIFICATE: $Path"
        }
        $cms = [Security.Cryptography.Pkcs.SignedCms]::new()
        $cms.Decode($reader.ReadBytes($size - 8))
        $signer = $cms.SignerInfos[0]
        if ($signer.Certificate.Thumbprint -ne $thumbprint -or $signer.DigestAlgorithm.Value -ne '2.16.840.1.101.3.4.2.1' -or
            '1.3.6.1.4.1.311.3.3.1' -notin $signer.UnsignedAttributes.Oid.Value) {
            throw "Expected embedded SHA256 and RFC3161 signature: $Path"
        }
    } finally { $reader.Dispose() }
}

if ($PSVersionTable.PSEdition -eq 'Core') { Add-Type -AssemblyName System.Security.Cryptography.Pkcs }
else { Add-Type -AssemblyName System.Security }
$app = @(Get-Content -LiteralPath (Get-PlayerFile "$data\app.info"))
$boot = Get-Content -LiteralPath (Get-PlayerFile "$data\boot.config")
if ($app[0] -ne 'RecoveryWorkspace' -or $app[1] -ne 'Find That Needle!' -or
    ($boot -match '^player-connection-mode=|^(player-connection-debug|wait-for-native-debugger)=1')) {
    throw 'Not a production Find That Needle! player. Refusing to sign QA or development builds.'
}
$version = (Get-Content -LiteralPath (Get-PlayerFile 'VERSION.txt') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid game version.' }

# Validate additional launchers (e.g. UnityCrashHandler64) without signing them with our key.
foreach ($exe in Get-ChildItem -LiteralPath $root -Filter '*.exe' -File -Recurse -Force) {
    $relative = $exe.FullName.Substring($root.Length + 1)
    if ($relative -in $own -or $relative -match 'DoNotShip[\\/]') { continue }
    $upstream = Get-AuthenticodeSignature -LiteralPath $exe.FullName
    if ($upstream.Status -ne 'Valid' -or !$upstream.TimeStamperCertificate) {
        throw "Unexpected unsigned or untrusted executable: $relative"
    }
}

# Inspect the entire allowlist before using the certificate. Reject invalid and foreign signatures.
$paths = @($own | ForEach-Object { Get-PlayerFile $_ })
$pending = @(foreach ($path in $paths) {
    if ((Get-AuthenticodeSignature -LiteralPath $path).Status -eq 'NotSigned') { $path }
    else { Assert-NeedleSignature $path }
})
if ($pending.Count -and $Sign) {
    if ($CustomSigner) {
        foreach ($path in $pending) { & $CustomSigner $path | Out-Host }
    } else {
        $storePath = "Cert:\CurrentUser\My\$thumbprint"
        if (!(Test-Path -LiteralPath $storePath)) {
            if ($SkipIfNoCertificate) { exit 42 }
            throw 'Connect SimplySign Desktop and check the LORKULUP certificate.'
        }
        $cert = Get-Item -LiteralPath $storePath
        $now = Get-Date
        if (!$cert.HasPrivateKey -or $now -lt $cert.NotBefore -or $now -ge $cert.NotAfter) {
            throw 'LORKULUP signing certificate is unavailable or expired.'
        }
        $tool = Find-NeedleSignTool
        & $tool sign /sha1 $thumbprint /fd SHA256 /tr http://time.certum.pl /td SHA256 @pending | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "SignTool failed with exit code $LASTEXITCODE. Check SimplySign and timestamp connectivity." }
    }
}
foreach ($path in $paths) {
    Assert-NeedleSignature $path
    Write-Host "Verified $path"
}
