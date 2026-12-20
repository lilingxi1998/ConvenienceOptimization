#requires -Version 7.0
param([string]$GameDir, [string]$PublicizedAssembly)
$ErrorActionPreference = 'Stop'
$name = 'ConvenienceOptimization'
$meta = Join-Path $PSScriptRoot Package
$manifest = Get-Content "$meta/manifest.json" -Raw | ConvertFrom-Json
$v = $manifest.version_number
if ($manifest.name -cne $name -or $v -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid package identity' }
$project = "$PSScriptRoot/$name.csproj"
$buildArgs = @()
if ($GameDir) { $buildArgs += "-p:GameDir=$GameDir" }
if ($PublicizedAssembly) { $buildArgs += "-p:PublicizedAssembly=$PublicizedAssembly" }
if (!(Select-String -LiteralPath "$PSScriptRoot/${name}Plugin.cs" -SimpleMatch "const string ModVersion = `"$v`";" -Quiet)) { throw 'Plugin version mismatch' }
dotnet build $project -c Release --no-incremental @buildArgs
if ($LASTEXITCODE) { throw 'Release build failed' }
$release = "$PSScriptRoot/bin/Release"
$dll = "$release/netstandard2.1/$name.dll"
$id = [Reflection.AssemblyName]::GetAssemblyName($dll)
if ($id.Name -cne $name -or $id.Version.ToString() -ne "$v.0") { throw 'Assembly mismatch' }
$base = "$release/package/lilingxi1998-$name-$v"
$files = @($dll, "$meta/README.md", "$meta/CHANGELOG.md", "$meta/manifest.json", "$meta/icon.png")
New-Item $base -ItemType Directory -Force | Out-Null
Copy-Item -LiteralPath $files -Destination $base -Force
$items = @($files | ForEach-Object { Join-Path $base (Split-Path $_ -Leaf) })
if (@(Get-ChildItem $base -Force).Count -ne 5) { throw 'Unexpected files in staging directory' }
Compress-Archive -LiteralPath $items -DestinationPath "$base.zip" -Force
$zip = [IO.Compression.ZipFile]::OpenRead("$base.zip")
try {
    if ($zip.Entries.Count -ne 5) { throw 'Invalid ZIP entry count' }
    foreach ($file in $files) {
        $stream = $zip.GetEntry((Split-Path $file -Leaf)).Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash $file).Hash) { throw "ZIP mismatch: $file" }
        } finally { $stream.Dispose() }
    }
} finally { $zip.Dispose() }
$dist = Join-Path (Split-Path $PSScriptRoot) '成品'
$plugins = "$dist/BepInEx/plugins/$name"
New-Item $plugins -ItemType Directory -Force | Out-Null
Copy-Item $dll $plugins -Force
Copy-Item "$meta/README.md" $dist -Force
Get-FileHash $dll, "$base.zip" | Format-List
