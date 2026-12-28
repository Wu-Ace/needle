# Stage a new Windows player. Never sign or modify the raw Unity output in place.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Player,
    [Parameter(Mandatory)][string]$Destination,
    [scriptblock]$Sign,
    [switch]$TestOnly
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Player).Path.TrimEnd('\')
$parent = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Destination)
$exe = Join-Path $root 'Find That Needle!.exe'
$data = Join-Path $root 'Find That Needle!_Data'
$version = (Get-Content -LiteralPath (Join-Path $root 'VERSION.txt') -Raw).Trim()
$sourceVersion = (Get-Content -LiteralPath (Join-Path $PSScriptRoot '../VERSION.txt') -Raw).Trim()
# The Unity launcher PE has an engine version. The game version is the PlayerSettings bundleVersion.
$settings = Get-Content -LiteralPath (Join-Path $PSScriptRoot '../ProjectSettings/ProjectSettings.asset')
$bundle = ($settings -match '^  bundleVersion: ') -replace '^  bundleVersion: ', ''
if (!(Test-Path -LiteralPath $exe -PathType Leaf) -or $version -notmatch '^\d+\.\d+\.\d+$' -or
    $version -ne $sourceVersion -or $version -ne "$bundle") {
    throw 'Missing launcher or inconsistent game version.'
}
$boot = Get-Content -LiteralPath (Join-Path $data 'boot.config')
if (($boot -match '^gfx-enable-gfx-jobs=1') -or ($boot -notcontains 'gfx-threading-mode=2') -or
    @($boot -match '^gfx-threading-mode=').Count -ne 1 -or
    ($boot -match '^player-connection-mode=|^(player-connection-debug|wait-for-native-debugger)=1')) {
    throw 'Unexpected graphics threading or developer settings in boot.config.'
}
if (!(Test-Path -LiteralPath (Join-Path $data 'Managed/Assembly-CSharp.dll'))) { throw 'Missing game assembly.' }
if ($Sign -and $TestOnly) { throw 'Signing is disabled for test builds.' }
if (!$TestOnly -and ((Get-Content -LiteralPath (Join-Path $data 'app.info') -First 1) -ne 'RecoveryWorkspace')) {
    throw 'A QA build may not be released.'
}
if ($parent.StartsWith($root + '\',[StringComparison]::OrdinalIgnoreCase) -or $parent -eq $root) {
    throw 'Place the staged copy outside the player.'
}
$out = Join-Path $parent $version
if ((Test-Path -LiteralPath $out) -or (Test-Path -LiteralPath ($out + '.signatures.csv'))) {
    throw "Output or signature report already exists: $out"
}
$temp = Join-Path $parent ('.checking-' + [guid]::NewGuid())
New-Item -Path $temp -ItemType Directory -Force | Out-Null
$skip = @('PlayerSaves','ClearingPlaytestSave','FarmAutomationPreviewSave','IsolatedReview','LocalSaves',
          'lib_burst_generated.txt','MonoBleedingEdge_Debug')
function Copy-PlayerTree([string]$From, [string]$To) {
    foreach ($entry in Get-ChildItem -LiteralPath $From -Force) {
        if ($entry.Name -in $skip -or $entry.Name -match 'DoNotShip|_BackUpThisFolder_ButDontShipItWithYourGame|\.(pdb|log|dmp|mdb)$') { continue }
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link: $entry" }
        if ($entry.Name -in @('datachannel.dll','NativeWindowBridge.dll','AppUINativePlugin.dll','NativeTcpBridge.dll','NativeBrowser.dll','NativeIpcClient.dll','Unity.Services.Vivox.dll')) {
            throw "Excluded plugin in player: $entry"
        }
        $target = Join-Path $To $entry.Name
        if ($entry.PSIsContainer) {
            New-Item -ItemType Directory -Path $target | Out-Null
            Copy-PlayerTree $entry.FullName $target
        } else { Copy-Item -LiteralPath $entry.FullName -Destination $target }
    }
}
Copy-PlayerTree $root $temp
$signError = $null
if (!$TestOnly) {
    # Recheck the Unity output and retry only unsigned game files on the staged copy.
    try {
        & "$PSScriptRoot\SignWindows.ps1" -Directory $temp -Sign -CustomSigner $Sign
    } catch {
        $signError = $_.Exception.Message
    }
}
$report = foreach ($bin in Get-ChildItem -LiteralPath $temp -Recurse -File) {
    if ($bin.Extension -notin '.exe','.dll') { continue }
    if ($bin.Extension -eq '.dll' -and $bin.Name -notin 'Assembly-CSharp.dll','EmbeddedServer.dll','EmbeddedServer.Mod.dll') {
        # AssemblyName reads metadata without running the file. Skip third-party pure managed dependencies.
        try { [void][Reflection.AssemblyName]::GetAssemblyName($bin.FullName); continue }
        catch [BadImageFormatException] { }
    }
    $signature = Get-AuthenticodeSignature -LiteralPath $bin.FullName
    [pscustomobject]@{
        File = $bin.FullName.Substring($temp.Length + 1)
        Status = $signature.Status.ToString()
        Publisher = $signature.SignerCertificate.Subject
        Thumbprint = $signature.SignerCertificate.Thumbprint
        Timestamp = $null -ne $signature.TimeStamperCertificate
        SHA256 = (Get-FileHash -LiteralPath $bin.FullName -Algorithm SHA256).Hash
    }
}
$report | Export-Csv -NoTypeInformation -Encoding utf8 -LiteralPath ($temp + '.csv')
if ($signError) { throw "Release blocked. $signError See $temp.csv" }
$unsigned = @($report | Where-Object { $_.Status -ne 'Valid' -or !$_.Timestamp })
if (!$TestOnly -and $unsigned.Count) {
    throw "Release blocked. Verify $($unsigned.Count) signatures/timestamps in $temp.csv. The staging directory is not a release."
}
Move-Item -LiteralPath ($temp + '.csv') -Destination ($out + '.signatures.csv')
[IO.Directory]::Move($temp, $out)
[pscustomobject]@{ Output=$out; TestOnly=$TestOnly.IsPresent; Checked=$report.Count; Pending=$unsigned.Count }
