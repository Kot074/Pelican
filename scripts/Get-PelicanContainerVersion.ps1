$versionPath = Join-Path $PSScriptRoot '../pelican-container.version'
if (-not (Test-Path -LiteralPath $versionPath -PathType Leaf)) {
    throw "Missing container version file: $versionPath"
}

$version = [System.IO.File]::ReadAllText($versionPath) -creplace '\r?\n\z', ''
$number = '0|[1-9][0-9]*'
$identifier = "$number|[0-9]*[A-Za-z-][0-9A-Za-z-]*"
$semVerPattern = "\A(?:$number)\.(?:$number)\.(?:$number)(?:-(?:$identifier)(?:\.(?:$identifier))*)?\z"

if ($version.Length -gt 128 -or $version -cnotmatch $semVerPattern) {
    throw 'pelican-container.version must contain one Docker-compatible SemVer (without build metadata, up to 128 characters).'
}

$version
