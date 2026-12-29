#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$OutputDirectory,
    [string]$UpdateCheckerZip,
    [string]$PreviousIndex
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$releases = 'https://github.com/orz-Shop/Core/releases'
$indexUrl = "$releases/latest/download/index.json"
if (Test-Path -LiteralPath $OutputDirectory) { throw 'Choose a new output directory' }

# Each release carries the shared listing, but only builds the package being released.
if ($PreviousIndex) {
    $json = Get-Content -LiteralPath $PreviousIndex -Raw
} else {
    $response = Invoke-WebRequest -Uri $indexUrl -TimeoutSec 30 -ErrorAction Stop
    $json = [Text.Encoding]::UTF8.GetString($response.RawContentStream.ToArray())
}
$listing = $json | ConvertFrom-Json -AsHashtable
$allowed = @('com.orzshop.core', 'com.orzshop.update-checker')
if ($listing.id -cne 'com.orzshop.packages' -or $listing.url -cne $indexUrl -or
    !$listing.packages['com.orzshop.core'].versions.Count -or
    ($listing.packages.Keys | Where-Object { $_ -cnotin $allowed })) {
    throw 'Unexpected or incomplete orz_Shop repository listing'
}

if ($UpdateCheckerZip) {
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $UpdateCheckerZip).Path)
    try {
        $files = @('package.json', 'OrzShop.UpdateChecker.Editor.asmdef', 'UpdateChecker.cs', 'UpdateCheckerWindow.cs')
        $expected = $files + @($files[1..3] | ForEach-Object { "$_.meta" })
        if (Compare-Object $expected $archive.Entries.FullName -CaseSensitive) { throw 'Unexpected Update Checker ZIP contents' }
        $reader = [IO.StreamReader]::new($archive.GetEntry('package.json').Open())
        try { $package = $reader.ReadToEnd() | ConvertFrom-Json -AsHashtable }
        finally { $reader.Dispose() }
    } finally { $archive.Dispose() }
    $name = 'com.orzshop.update-checker'
    $tag = "update-checker-v$($package.version)"
} else {
    $commit = git -C $repo rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve Core HEAD' }
    $package = git -C $repo show "$($commit):package.json" | ConvertFrom-Json -AsHashtable
    if ($LASTEXITCODE -ne 0) { throw 'Cannot read Core package manifest' }
    $name = 'com.orzshop.core'
    $tag = "v$($package.version)"
}
if ($package.name -cne $name -or $package.version -notmatch '^\d+\.\d+\.\d+$' -or
    $package.vpmDependencies.Count -or $package.dependencies.Count) {
    throw 'Expected an independent orz_Shop package'
}
if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne $tag) { throw "Expected tag $tag" }
$filename = "$name-$($package.version).zip"
if ($package.url -cne "$releases/download/$tag/$filename") { throw "Check package.json download URL for $tag" }

$dest = New-Item -ItemType Directory -Path $OutputDirectory
$zip = Join-Path $dest.FullName $filename
if ($UpdateCheckerZip) {
    Copy-Item -LiteralPath $UpdateCheckerZip -Destination $zip
} else {
    git -C $repo archive --format=zip --output="$zip" $commit -- package.json Editor.meta Editor
    if ($LASTEXITCODE -ne 0) { throw 'Package build failed' }
}
$package.zipSHA256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
if (!$listing.packages.Contains($name)) { $listing.packages[$name] = @{ versions = @{} } }
$listing.packages[$name].versions[$package.version] = $package
$listing | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $dest.FullName 'index.json') -Encoding utf8NoBOM
Write-Output "$tag $filename SHA256 $($package.zipSHA256)"
