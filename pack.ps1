# Builds, tests and creates the release ZIP in the dist folder.
$ErrorActionPreference = 'Stop'

function Invoke-Checked([scriptblock]$Command) {
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "Failed: $Command" }
}

Push-Location $PSScriptRoot
try {
    Invoke-Checked { dotnet build PcGraph.sln -c Release --no-incremental -warnaserror }
    Invoke-Checked { dotnet test PcGraph.sln -c Release --no-build }

    $output = 'PcGraph/bin/Release/net48'
    $files = @(Get-Item "$output/PcGraph.exe", "$output/PcGraph.exe.config", "$output/*.dll", 'LICENSE', 'THIRD-PARTY-NOTICES.txt')

    # Every DLL in the ZIP needs a notice, and every notice needs a DLL.
    $dlls = $files.Name -like '*.dll'
    $notices = Select-String -Path 'THIRD-PARTY-NOTICES.txt' -Pattern '^\S+\.dll$' | ForEach-Object Line
    $difference = Compare-Object $dlls $notices
    if ($difference) { throw "THIRD-PARTY-NOTICES.txt doesn't match the DLLs: $($difference.InputObject -join ', ')" }

    $version = (Get-Item "$output/PcGraph.exe").VersionInfo.FileVersion -replace '\.0$'
    $zip = "dist/PcGraph-$version.zip"
    New-Item dist -ItemType Directory -Force | Out-Null
    Compress-Archive -Path $files.FullName -DestinationPath $zip -Force

    '{0}: {1} files, {2:N2} MB' -f $zip, $files.Count, ((Get-Item $zip).Length / 1MB)
}
finally {
    Pop-Location
}
