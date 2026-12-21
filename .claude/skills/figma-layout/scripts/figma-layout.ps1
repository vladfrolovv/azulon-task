param(
    [Parameter(Mandatory = $true)][string]$Xml,
    [Parameter(Mandatory = $true)][string]$Sprites,
    [double]$Scale = 0.85
)

$ErrorActionPreference = 'Stop'
[System.Threading.Thread]::CurrentThread.CurrentCulture = [cultureinfo]::InvariantCulture
Add-Type -AssemblyName System.Drawing

function Num($value) { if ($value) { [math]::Round([double]$value, 1) } else { 0 } }

function Describe($node) {
    $parts = @()
    $con = $node.SelectSingleNode('constraints')
    if ($con) { $parts += "$($con.GetAttribute('horizontal'))/$($con.GetAttribute('vertical'))" }
    $fill = $node.SelectSingleNode('fills/fill')
    if ($fill -and $fill.GetAttribute('color')) { $parts += "fill=$($fill.GetAttribute('color'))" }
    if ($fill -and $fill.GetAttribute('type') -eq 'IMAGE') { $parts += "image-fill" }
    if ($node.GetAttribute('opacity')) { $parts += "opacity=$(Num $node.GetAttribute('opacity'))" }
    if ($node.GetAttribute('visible') -eq 'false') { $parts += "HIDDEN" }
    if ($node.GetAttribute('rotation')) { $parts += "rot=$(Num $node.GetAttribute('rotation'))" }
    if ($node.GetAttribute('strokeWeight')) { $parts += "stroke=$($node.GetAttribute('strokeWeight'))/$($node.GetAttribute('strokeAlign'))" }
    $shadow = $node.SelectSingleNode('effects/effect[@type="DROP_SHADOW"]/offset')
    if ($shadow) { $parts += "shadow=$($shadow.GetAttribute('x')),$($shadow.GetAttribute('y'))" }
    if ($node.LocalName -eq 'Text') {
        $parts += "'$($node.GetAttribute('characters'))' fs=$($node.GetAttribute('fontSize'))"
        if ($node.GetAttribute('textAlignHorizontal')) { $parts += "align=$($node.GetAttribute('textAlignHorizontal'))" }
    }
    $parts -join ' '
}

function Walk($children, $depth, $originX, $originY) {
    foreach ($node in $children.ChildNodes) {
        if ($node.NodeType -ne 'Element') { continue }
        $name = $node.GetAttribute('name')
        if (-not $name) { continue }
        $indent = '  ' * $depth
        if ($name -like 'IGNORE*') { "$indent$name (skipped)"; continue }
        $x = [double]$node.GetAttribute('x'); $y = [double]$node.GetAttribute('y')
        $absX = $x + $originX; $absY = $y + $originY
        $w = [double]$node.GetAttribute('width'); $h = [double]$node.GetAttribute('height')
        "{0}{1} [{2}] abs=({3},{4}) size={5}x{6} -> ui=({7},{8}) {9}x{10} {11}" -f $indent, $name, $node.LocalName,
            (Num $absX), (Num $absY), (Num $w), (Num $h),
            [math]::Round($absX * $Scale), [math]::Round($absY * $Scale), [math]::Round($w * $Scale), [math]::Round($h * $Scale),
            (Describe $node)
        $inner = $node.SelectSingleNode('children')
        if (-not $inner -or $name -like 'ICN_*') { continue }
        if ($node.LocalName -eq 'Frame') { Walk $inner ($depth + 1) $absX $absY } else { Walk $inner ($depth + 1) $originX $originY }
    }
}

[xml]$doc = Get-Content $Xml -Raw
$root = $doc.DocumentElement
"== $($root.GetAttribute('name')) $($root.GetAttribute('width'))x$($root.GetAttribute('height')), scale $Scale (abs = frame pixels, ui = panel pixels)"
Walk $root.SelectSingleNode('children') 1 0 0

""
"== Sprites for ICN_ nodes"
$icons = $doc.SelectNodes('//*[starts-with(@name,"ICN_")]') | ForEach-Object { $_.GetAttribute('name') } | Sort-Object -Unique
$files = Get-ChildItem $Sprites -Recurse -Filter 'ICN_*.png'
foreach ($icon in $icons) {
    $match = $files | Where-Object { $_.BaseName -eq $icon } | Select-Object -First 1
    if (-not $match) { "MISSING  $icon"; continue }
    $meta = Get-Content "$($match.FullName).meta"
    $guid = (($meta | Select-String '^guid:').Line -replace 'guid:\s*', '').Trim()
    $isSprite = [bool]($meta | Select-String '^\s+textureType: 8')
    $fileId = if ($isSprite) { 21300000 } else { 2800000 }
    $image = [System.Drawing.Image]::FromFile($match.FullName)
    $size = "$($image.Width)x$($image.Height)"
    $half = "{0}x{1}" -f [math]::Round($image.Width / 2 * $Scale), [math]::Round($image.Height / 2 * $Scale)
    $image.Dispose()
    $relative = (Resolve-Path -Relative $match.FullName) -replace '\\', '/' -replace '^\./', '' -replace '^.*?(Assets/)', '$1'
    $kind = if ($isSprite) { 'sprite ' } else { 'TEXTURE' }
    "$kind  $icon  $size  (sprite/2 in ui px: $half)"
    "         url(`"project://database/$relative`?fileID=$fileId&guid=$guid&type=3#$icon`")"
}
