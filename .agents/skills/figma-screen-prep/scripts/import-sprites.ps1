param(
    [Parameter(Mandatory = $true)][string]$Screen,
    [Parameter(Mandatory = $true)][string]$Sprites,
    [Parameter(Mandatory = $true)][string]$MetaTemplate,
    [Parameter(Mandatory = $true)][string]$AtlasTemplate
)

$ErrorActionPreference = 'Stop'
$dir = Join-Path $Sprites $Screen
$template = Get-Content $MetaTemplate -Raw
$newGuid = { [guid]::NewGuid().ToString('N') }

$folderMeta = "$dir.meta"
if (-not (Test-Path $folderMeta)) {
    "fileFormatVersion: 2`nguid: $(& $newGuid)`nfolderAsset: yes`nDefaultImporter:`n  externalObjects: {}`n  userData: `n  assetBundleName: `n  assetBundleVariant: `n" | Set-Content -NoNewline -Path $folderMeta
}

$guids = @()
foreach ($png in Get-ChildItem $dir -Filter '*.png') {
    $meta = "$($png.FullName).meta"
    if (-not (Test-Path $meta)) {
        ($template -replace 'guid: [0-9a-f]{32}', "guid: $(& $newGuid)") | Set-Content -NoNewline -Path $meta
    }
    $guids += ((Get-Content $meta | Select-String '^guid:').Line -replace 'guid:\s*', '').Trim()
}

$atlasPath = Join-Path $Sprites "Atlases/UI_$Screen.spriteatlasv2"
$atlas = Get-Content $AtlasTemplate -Raw
$packables = ($guids | ForEach-Object { "    - {fileID: 2800000, guid: $_, type: 3}" }) -join "`n"
$atlas = [regex]::Replace($atlas, '(?s)(    packables:\r?\n).*?(\r?\n  m_IsVariant)', { param($m) $m.Groups[1].Value + $packables + $m.Groups[2].Value })
Set-Content -NoNewline -Path $atlasPath -Value $atlas
if (-not (Test-Path "$atlasPath.meta")) {
    ((Get-Content "$AtlasTemplate.meta" -Raw) -replace 'guid: [0-9a-f]{32}', "guid: $(& $newGuid)") | Set-Content -NoNewline -Path "$atlasPath.meta"
}

$all = Get-ChildItem $Sprites -Recurse -Filter '*.meta' | ForEach-Object { ((Get-Content $_.FullName -TotalCount 2)[1] -replace 'guid:\s*', '').Trim() }
$dupes = $all | Group-Object | Where-Object Count -gt 1
"$($guids.Count) sprites in $dir, atlas $atlasPath, duplicate guids: $($dupes.Count)"
