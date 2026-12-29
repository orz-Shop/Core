#Requires -Version 7.0
param([Parameter(Mandatory)][string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$commit = git -C $repo rev-parse --verify HEAD
if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve Core HEAD' }
$package = git -C $repo show "$($commit):package.json" | ConvertFrom-Json -AsHashtable
if ($LASTEXITCODE -ne 0 -or $package.name -cne 'com.orzshop.core' -or
    $package.version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid Core package manifest' }

$tag = "v$($package.version)"
if ($env:GITHUB_REF_TYPE -eq 'tag' -and $env:GITHUB_REF_NAME -cne $tag) {
    throw "Expected tag $tag"
}
$releases = 'https://github.com/orz-Shop/Core/releases'
$filename = "$($package.name)-$($package.version).zip"
if ($package.url -cne "$releases/download/$tag/$filename") {
    throw "Check package.json download URL for $tag"
}

if (Test-Path -LiteralPath $OutputDirectory) { throw 'Choose a new output directory' }
$dest = New-Item -ItemType Directory -Path $OutputDirectory
$zip = Join-Path $dest.FullName $filename
git -C $repo archive --format=zip --output="$zip" $commit -- package.json Editor.meta Editor
if ($LASTEXITCODE -ne 0) { throw 'Package build failed' }

$package.zipSHA256 = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
$listing = [ordered]@{
    name = 'orz_Shop'
    id = 'com.orzshop.packages'
    author = 'orz_Shop'
    url = "$releases/latest/download/index.json"
    packages = @{ $package.name = @{ versions = @{ $package.version = $package } } }
}
$listing | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath (Join-Path $dest.FullName 'index.json') -Encoding utf8NoBOM
Write-Output "$filename SHA256 $($package.zipSHA256)"
