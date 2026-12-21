param(
    [Parameter(Mandatory = $true)][string]$Uxml,
    [Parameter(Mandatory = $true)][string]$Uss,
    [Parameter(Mandatory = $true)][string]$View,
    [Parameter(Mandatory = $true)][string]$Assets
)

$problems = 0
$text = Get-Content $Uxml -Raw

try { [xml]$text | Out-Null; "ok    $Uxml parses" } catch { "FAIL  $Uxml does not parse: $($_.Exception.Message)"; $problems++ }

$inline = [regex]::Matches($text, '<ui:\w+[^>]*\sstyle="([^"]*)"[^>]*>')
foreach ($tag in $inline) {
    $name = [regex]::Match($tag.Value, '\sname="([^"]*)"')
    $label = if ($name.Success) { "#$($name.Groups[1].Value)" } else { "." + ([regex]::Match($tag.Value, '\sclass="([^"]*)"').Groups[1].Value -replace ' ', '.') }
    "FAIL  inline style on ${label}: $($tag.Groups[1].Value)"
    $problems++
}
if ($inline.Count -eq 0) { "ok    no inline styles" }

$names = [regex]::Matches((Get-Content $View -Raw), 'Q(?:<\w+>)?\("([a-z0-9-]+)"\)') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$missing = $names | Where-Object { $text -notmatch "name=`"$_`"" }
foreach ($name in $missing) { "FAIL  element '$name' queried by $(Split-Path $View -Leaf) is missing"; $problems++ }
if (-not $missing) { "ok    all $($names.Count) element names queried by $(Split-Path $View -Leaf) exist" }

$css = Get-Content $Uss -Raw
$open = ([regex]::Matches($css, '\{')).Count
$close = ([regex]::Matches($css, '\}')).Count
if ($open -ne $close) { "FAIL  $Uss braces unbalanced ($open vs $close)"; $problems++ } else { "ok    $Uss braces balanced ($open rules)" }

$unitless = Select-String -Path $Uss -Pattern '-unity-slice-scale:\s*[0-9.]+;'
foreach ($hit in $unitless) { "FAIL  ${Uss}:$($hit.LineNumber) -unity-slice-scale needs px"; $problems++ }

$known = @{}
Get-ChildItem $Assets -Recurse -Filter *.meta | Select-String -Pattern '^guid: ([0-9a-f]{32})' | ForEach-Object { $known[$_.Matches[0].Groups[1].Value] = $true }
$guids = [regex]::Matches($css, 'guid=([0-9a-f]{32})') | ForEach-Object { $_.Groups[1].Value } | Sort-Object -Unique
$dangling = $guids | Where-Object { -not $known.ContainsKey($_) }
foreach ($guid in $dangling) { "FAIL  guid $guid in $Uss matches no asset under $Assets"; $problems++ }
if (-not $dangling) { "ok    all $($guids.Count) asset guids in $(Split-Path $Uss -Leaf) resolve" }

if ($problems -eq 0) { "PASS" } else { "$problems problem(s)"; exit 1 }
