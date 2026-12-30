param(
    [switch]$Release,
    [switch]$AllowMissingNative,
    [string]$Output = ''
)

$ErrorActionPreference = 'Stop'

$framework = $PSScriptRoot

if ($Output -eq '')
{
    $Output = Join-Path (Split-Path -Parent $framework) 'Packages'
}

if (-not (Test-Path $Output))
{
    $null = New-Item -ItemType Directory -Path $Output
}

$Output = (Resolve-Path $Output).Path

$props = Join-Path $framework 'Directory.Build.props'
$found = @(Select-String -Path $props -Pattern '<IxenVersion>([^<]+)</IxenVersion>')

if ($found.Count -eq 0)
{
    Write-Error 'Directory.Build.props declares no <IxenVersion>'
}

$version = $found[0].Matches[0].Groups[1].Value
$dev = ''

if (-not $Release)
{
    $date = Get-Date -Format 'yyyyMMdd'
    $prefix = 'Ixen.Core.{0}.dev.{1}.' -f $version, $date
    $taken = @(Get-ChildItem -Path $Output -Filter ($prefix + '*.nupkg') | ForEach-Object {
        $rest = $_.Name.Substring($prefix.Length) -replace '\.nupkg$', ''
        $number = 0
        if ([int]::TryParse($rest, [ref]$number)) { $number } else { 0 }
    })
    $next = 1

    if ($taken.Count -gt 0)
    {
        $next = ($taken | Measure-Object -Maximum).Maximum + 1
    }

    $dev = 'dev.{0}.{1}' -f $date, $next
}

$full = $version

if ($dev -ne '')
{
    $full = '{0}.{1}' -f $version, $dev
}

$linuxNative = Join-Path $framework 'Ixen.Platform.Linux.Native\bin'
$natives = @()

foreach ($runtime in @('linux-x64', 'linux-arm64'))
{
    foreach ($library in @('libixen.so', 'libixen-screen.so', 'libixen-drmshare.so'))
    {
        $path = Join-Path (Join-Path $linuxNative $runtime) $library

        if ($runtime -eq 'linux-x64' -and -not (Test-Path (Join-Path $linuxNative $runtime)))
        {
            $path = Join-Path $linuxNative $library
        }

        $natives += @{ Name = ('{0} ({1})' -f $library, $runtime); Path = $path }
    }
}

$natives += @{ Name = 'libixen.dylib (macOS)'; Path = (Join-Path $framework 'Ixen.Platform.Mac.Native\bin\libixen.dylib') }

$missing = @($natives | Where-Object { -not (Test-Path $_.Path) })

foreach ($native in $natives)
{
    if (Test-Path $native.Path)
    {
        Write-Host ('native  {0}  built {1}' -f $native.Name, (Get-Item $native.Path).LastWriteTime)
    }
    else
    {
        Write-Host ('native  {0}  MISSING, its package will carry no native library' -f $native.Name)
    }
}

if ($Release -and $missing.Count -gt 0 -and -not $AllowMissingNative)
{
    Write-Error 'A release needs every native library. Build them first, or pass -AllowMissingNative.'
}

$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$msbuild = @(& $vswhere -latest -prerelease -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe')

if ($msbuild.Count -eq 0)
{
    Write-Error 'MSBuild was not found (vswhere). The Windows host needs it to build its native library.'
}

$projects = @(
    'Ixen.Core\Ixen.Core.csproj',
    'Ixen.Generators\Ixen.Generators.csproj',
    'Ixen.Controls\Ixen.Controls.csproj',
    'Ixen.Platform\Ixen.Platform.csproj',
    'Ixen.Platform.Windows\Ixen.Platform.Windows.csproj',
    'Ixen.Platform.Mac\Ixen.Platform.Mac.csproj',
    'Ixen.Platform.Linux\Ixen.Platform.Linux.csproj',
    'Ixen.Platform.Desktop\Ixen.Platform.Desktop.csproj',
    'Ixen.Platform.Browser\Ixen.Platform.Browser.csproj',
    'Ixen.View.Android\Ixen.View.Android.csproj',
    'Ixen.View.iOS\Ixen.View.iOS.csproj',
    'Ixen.Templates\Ixen.Templates.csproj'
)

if ($Release)
{
    $cache = Join-Path $env:USERPROFILE '.nuget\packages'
    foreach ($project in $projects)
    {
        $id = [System.IO.Path]::GetFileNameWithoutExtension($project).ToLowerInvariant()
        $cached = Join-Path (Join-Path $cache $id) $version.ToLowerInvariant()
        if (Test-Path $cached)
        {
            Remove-Item -Recurse -Force $cached
        }
    }
}

Write-Host ('packing {0} into {1}' -f $full, $Output)

foreach ($project in $projects)
{
    $path = Join-Path $framework $project
    Write-Host ('pack    {0}' -f [System.IO.Path]::GetFileNameWithoutExtension($project))

    & $msbuild[0] $path -restore -t:Pack -p:Configuration=Release ('-p:IxenDev=' + $dev) ('-p:PackageOutputPath=' + $Output) -v:q -nologo

    if ($LASTEXITCODE -ne 0)
    {
        Write-Error ('Packing {0} failed.' -f $project)
    }
}

$made = @(Get-ChildItem -Path $Output -Filter ('*.' + $full + '.nupkg'))
Write-Host ('{0} packages at {1}' -f $made.Count, $full)

if ($Release)
{
    Write-Host ''
    Write-Host 'These are for checking only. nuget.org is published by the publish workflow:'
    Write-Host ('  git tag v{0}' -f $version)
    Write-Host ('  git push origin v{0}' -f $version)
}
