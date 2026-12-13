[CmdletBinding()]
param(
    [string] $Configuration = 'Debug',
    [switch] $Rebuild,
    [switch] $SkipFigures,
    [switch] $SkipDemo,
    [switch] $SkipHostFrame,
    [switch] $SkipBrowser
)

$ErrorActionPreference = 'Continue'
$env:VSLANG = '1033'
$env:DOTNET_CLI_UI_LANGUAGE = 'en'

$framework = $PSScriptRoot
$workspace = Split-Path -Parent $framework

$script:Results = New-Object System.Collections.ArrayList

function Record([string] $verdict, [string] $name, [string] $detail)
{
    $null = $script:Results.Add([pscustomobject]@{ Verdict = $verdict; Name = $name; Detail = $detail })

    $colour = 'Green'

    if ($verdict -eq 'FAIL')
    {
        $colour = 'Red'
    }

    if ($verdict -eq 'SKIP')
    {
        $colour = 'Yellow'
    }

    Write-Host ('  {0,-4} {1,-30} {2}' -f $verdict, $name, $detail) -ForegroundColor $colour
}

function Verdicts([string] $verdict)
{
    return @($script:Results | Where-Object { $_.Verdict -eq $verdict }).Count
}

function Show([object[]] $lines, [int] $keep)
{
    $shown = @($lines | Select-Object -First $keep)

    foreach ($line in $shown)
    {
        Write-Host ('       ' + $line)
    }
}

function FindMsBuild
{
    $installer = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'

    if (-not (Test-Path $installer))
    {
        return $null
    }

    $found = @(& $installer -latest -products * -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe')

    if ($LASTEXITCODE -ne 0 -or $found.Count -eq 0)
    {
        return $null
    }

    return $found[0]
}

function TestCount([object[]] $lines)
{
    $line = @($lines | Where-Object { $_ -match 'Passed:\s+(\d+)' })

    if ($line.Count -eq 0)
    {
        return -1
    }

    if ($line[$line.Count - 1] -match 'Passed:\s+(\d+)')
    {
        return [int] $Matches[1]
    }

    return -1
}

function SkippedCount([object[]] $lines)
{
    $line = @($lines | Where-Object { $_ -match 'Skipped:\s+(\d+)' })

    if ($line.Count -eq 0)
    {
        return 0
    }

    if ($line[$line.Count - 1] -match 'Skipped:\s+(\d+)')
    {
        return [int] $Matches[1]
    }

    return 0
}

function RunSuite([string] $name, [string] $project)
{
    $out = @(& dotnet test (Join-Path $framework $project) --no-build --nologo -c $Configuration 2>&1)
    $code = $LASTEXITCODE
    $count = TestCount $out

    if ($code -eq 0)
    {
        $skipped = SkippedCount $out

        if ($skipped -gt 0)
        {
            Record 'OK' $name ('{0} tests, {1} skipped' -f $count, $skipped)
        }
        else
        {
            Record 'OK' $name ('{0} tests' -f $count)
        }

        return
    }

    Show @($out | Where-Object { $_ -match '^\s+Failed |: error ' }) 12
    Record 'FAIL' $name ('exit {0}, {1} passed' -f $code, $count)
}

Write-Host ''
Write-Host ('Ixen verify - ' + $Configuration + ' - ' + $framework)
Write-Host ''

$msbuild = FindMsBuild
$built = $false

if ($null -eq $msbuild)
{
    Record 'FAIL' 'msbuild is available' 'vswhere found no MSBuild carrying the C++ component'
}
else
{
    $out = @(& $msbuild (Join-Path $framework 'Ixen.sln') '-t:Restore' ('-p:Configuration=' + $Configuration) '-nologo' '-v:m' 2>&1)
    $code = $LASTEXITCODE
    $advisories = @($out | Where-Object { $_ -match ': warning NU' })

    if ($code -eq 0)
    {
        $detail = 'msbuild restores what the dotnet cli cannot evaluate'

        if ($advisories.Count -gt 0)
        {
            Show $advisories 6
            $detail = '{0} nuget advisories, above, not fatal' -f $advisories.Count
        }

        Record 'OK' 'packages restore' $detail
    }
    else
    {
        Show @($out | Where-Object { $_ -match ': error ' }) 8
        Record 'FAIL' 'packages restore' ('exit ' + $code)
    }

    $target = '-t:Build'

    if ($Rebuild)
    {
        $target = '-t:Rebuild'
    }

    $out = @(& $msbuild (Join-Path $framework 'Ixen.sln') $target ('-p:Configuration=' + $Configuration) '-warnaserror' '-nologo' '-v:m' 2>&1)
    $code = $LASTEXITCODE

    if ($code -eq 0)
    {
        $built = $true
        $count = @(Select-String -Path (Join-Path $framework 'Ixen.sln') -Pattern '^Project\(').Count
        Record 'OK' 'solution, warning-free' ("$count projects, C++ and Android included")
    }
    else
    {
        Show @($out | Where-Object { $_ -match ': (error|warning) ' }) 12
        Record 'FAIL' 'solution, warning-free' ('exit ' + $code)
    }
}

if ($built)
{
    RunSuite 'core tests' 'UnitTests\Ixen.Core.UT\Ixen.Core.UT.csproj'
    RunSuite 'controls tests' 'UnitTests\Ixen.Controls.UT\Ixen.Controls.UT.csproj'
    RunSuite 'language server tests' 'UnitTests\Ixen.LanguageServer.UT\Ixen.LanguageServer.UT.csproj'
}
else
{
    Record 'SKIP' 'core tests' 'the solution did not build'
    Record 'SKIP' 'controls tests' 'the solution did not build'
    Record 'SKIP' 'language server tests' 'the solution did not build'
}

$harness = @(Get-ChildItem -Path $framework -Filter *.cs -Recurse |
    Where-Object { $_.FullName -notmatch '\\(obj|bin)\\' } |
    Where-Object { Select-String -Path $_.FullName -Pattern 'GetAllocatedBytesForCurrentThread' -Quiet })

if ($harness.Count -eq 1 -and $harness[0].Name -eq 'Allocations.cs')
{
    Record 'OK' 'one allocation harness' 'Allocations.cs'
}
else
{
    Record 'FAIL' 'one allocation harness' (@($harness | ForEach-Object { $_.Name }) -join ', ')
}

$aotProject = Join-Path $framework 'ci\AotApp\Ixen.AotApp.csproj'
$aotExe = Join-Path $framework 'ci\AotApp\bin\Release\net10.0\win-x64\publish\Ixen.AotApp.exe'
$aotPublished = $false

if ($null -eq $msbuild)
{
    Record 'SKIP' 'aot publish, warning-free' 'vswhere found no MSBuild'
}
elseif (-not $built)
{
    Record 'SKIP' 'aot publish, warning-free' 'the solution did not build'
}
else
{
    $installerDir = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    $savedPath = $env:PATH
    $env:PATH = $env:PATH + ';' + $installerDir

    Remove-Item $aotExe -ErrorAction SilentlyContinue

    $out = @(& $msbuild $aotProject '-restore' '-t:Publish' '-p:Configuration=Release' '-warnaserror' '-nologo' '-v:m' 2>&1)
    $code = $LASTEXITCODE
    $env:PATH = $savedPath
    $warnings = @($out | Where-Object { $_ -match ': (error|warning) ' } | Sort-Object -Unique)

    if ($code -eq 0 -and $warnings.Count -eq 0 -and (Test-Path $aotExe))
    {
        $aotPublished = $true
        $size = [Math]::Round((Get-Item $aotExe).Length / 1MB, 1)
        Record 'OK' 'aot publish, warning-free' ('the template app with the controls, {0} MB, no trim or aot warning' -f $size)
    }
    else
    {
        Show $warnings 12
        Record 'FAIL' 'aot publish, warning-free' ('exit {0}, {1} warning or error line(s)' -f $code, $warnings.Count)
    }
}

if ($SkipHostFrame)
{
    Record 'SKIP' 'aot app paints' 'asked to skip'
}
elseif (-not $aotPublished)
{
    Record 'SKIP' 'aot app paints' 'the nativeaot app was not published'
}
else
{
    $aotShot = Join-Path ([System.IO.Path]::GetTempPath()) 'ixen-verify-aot.png'

    Remove-Item $aotShot -ErrorAction SilentlyContinue

    $run = Start-Process -FilePath $aotExe -ArgumentList '--capture', ('"' + $aotShot + '"') -Wait -PassThru
    $code = $run.ExitCode

    if ($code -eq 0 -and (Test-Path $aotShot) -and (Get-Item $aotShot).Length -gt 0)
    {
        Record 'OK' 'aot app paints' 'the published exe opened a window and captured a frame'
    }
    else
    {
        Record 'FAIL' 'aot app paints' ('no frame, exit ' + $code + ' - a runner with no interactive desktop needs -SkipHostFrame')
    }

    Remove-Item $aotShot -ErrorAction SilentlyContinue
}

$templates = Join-Path $framework 'Ixen.Templates\templates'
$core = Join-Path $framework 'Directory.Build.props'

if (-not (Test-Path $templates) -or -not (Test-Path $core))
{
    Record 'SKIP' 'template versions match' 'Ixen.Templates is not beside Ixen.Core'
}
else
{
    $version = ''
    $found = @(Select-String -Path $core -Pattern '<IxenVersion>([^<]+)</IxenVersion>')

    if ($found.Count -gt 0)
    {
        $version = $found[0].Matches[0].Groups[1].Value
    }

    $named = @(Get-ChildItem -Path $templates -Recurse -Include *.csproj, template.json)
    $versions = New-Object System.Collections.ArrayList
    $silent = New-Object System.Collections.ArrayList

    foreach ($file in $named)
    {
        $before = $versions.Count

        if ($file.Extension -eq '.csproj')
        {
            $label = $file.Name

            foreach ($hit in @(Select-String -Path $file.FullName -Pattern 'Include="Ixen\.[A-Za-z.]+"\s+Version="([^"]+)"'))
            {
                $null = $versions.Add([pscustomobject]@{ Where = $label; Value = $hit.Matches[0].Groups[1].Value })
            }
        }
        else
        {
            $label = Split-Path -Leaf (Split-Path -Parent $file.DirectoryName)
            $declared = (Get-Content -Raw -Path $file.FullName | ConvertFrom-Json).symbols.IxenVersion.defaultValue

            if ($null -ne $declared)
            {
                $null = $versions.Add([pscustomobject]@{ Where = $label; Value = $declared })
            }
        }

        if ($versions.Count -eq $before)
        {
            $null = $silent.Add($label)
        }
    }

    $wrong = @($versions | Where-Object { $_.Value -ne $version })

    if ($version -eq '')
    {
        Record 'FAIL' 'template versions match' 'Directory.Build.props declares no <IxenVersion>'
    }
    elseif ($named.Count -lt 4 -or $silent.Count -gt 0)
    {
        Record 'FAIL' 'template versions match' ('{0} file(s), and these name no version : {1}' -f $named.Count, (@($silent) -join ', '))
    }
    elseif ($wrong.Count -eq 0)
    {
        Record 'OK' 'template versions match' ('{0} references at {1}' -f $versions.Count, $version)
    }
    else
    {
        Record 'FAIL' 'template versions match' ((@($wrong | ForEach-Object { '{0} says {1}' -f $_.Where, $_.Value }) -join ', ') + (' - Ixen is at {0}' -f $version))
    }
}

$tools = Join-Path $workspace 'Tools\Ixen.Docs\Ixen.Docs.csproj'
$docs = Join-Path $workspace 'Documentation'
$toolBuilt = $false

if (-not (Test-Path $tools))
{
    Record 'SKIP' 'Ixen.Docs, warning-free' 'Tools is not beside Framework'
}
elseif (-not $built)
{
    Record 'SKIP' 'Ixen.Docs, warning-free' 'the solution did not build'
}
else
{
    $out = @(& dotnet build $tools -c $Configuration --nologo -warnaserror 2>&1)
    $code = $LASTEXITCODE

    if ($code -eq 0)
    {
        $toolBuilt = $true
        Record 'OK' 'Ixen.Docs, warning-free' 'the figure renderer, a real consumer of Core'
    }
    else
    {
        Show @($out | Where-Object { $_ -match ': (error|warning) ' }) 8
        Record 'FAIL' 'Ixen.Docs, warning-free' ('exit ' + $code)
    }
}

if ($SkipFigures)
{
    Record 'SKIP' 'figures byte-identical' 'asked to skip'
}
elseif (-not (Test-Path $docs))
{
    Record 'SKIP' 'figures byte-identical' 'Documentation is not beside Framework'
}
elseif (-not $toolBuilt)
{
    Record 'SKIP' 'figures byte-identical' 'Ixen.Docs was not built'
}
else
{
    $out = @(& dotnet run --project $tools -c $Configuration --no-build 2>&1)
    $code = $LASTEXITCODE

    if ($code -ne 0)
    {
        Show @($out | Select-Object -Last 8) 8
        Record 'FAIL' 'figures byte-identical' ('the renderer failed, exit ' + $code)
    }
    else
    {
        $status = @(& git -C $docs status --porcelain -- images 2>&1)
        $moved = @($status | Where-Object { $_ -notmatch '^\?\?' })
        $added = @($status | Where-Object { $_ -match '^\?\?' })
        $total = @(Get-ChildItem (Join-Path $docs 'images') -Filter *.png).Count

        if ($moved.Count -eq 0)
        {
            $detail = '{0} figures' -f $total

            if ($added.Count -gt 0)
            {
                $detail = '{0} figures, {1} of them new and untracked' -f $total, $added.Count
            }

            Record 'OK' 'figures byte-identical' $detail
        }
        else
        {
            Show $moved 12
            Record 'FAIL' 'figures byte-identical' ('{0} of {1} moved' -f $moved.Count, $total)
        }
    }
}

$api = Join-Path $docs 'api'
$surfaces = @(
    (Join-Path $framework ('Ixen.Core\bin\' + $Configuration + '\netstandard2.0\Ixen.Core.dll')),
    (Join-Path $framework ('Ixen.Controls\bin\' + $Configuration + '\netstandard2.0\Ixen.Controls.dll')),
    (Join-Path $framework ('Ixen.Platform\bin\' + $Configuration + '\net10.0\Ixen.Platform.dll'))
)

$absent = @($surfaces | Where-Object { -not (Test-Path $_) })

if (-not (Test-Path $docs))
{
    Record 'SKIP' 'api reference byte-identical' 'Documentation is not beside Framework'
}
elseif (-not $toolBuilt)
{
    Record 'SKIP' 'api reference byte-identical' 'Ixen.Docs was not built'
}
elseif ($absent.Count -gt 0)
{
    Record 'SKIP' 'api reference byte-identical' ('{0} was not built' -f (Split-Path -Leaf $absent[0]))
}
else
{
    $out = @(& dotnet run --project $tools -c $Configuration --no-build -- --api $api @surfaces 2>&1)
    $code = $LASTEXITCODE

    if ($code -ne 0)
    {
        Show @($out | Select-Object -Last 8) 8
        Record 'FAIL' 'api reference byte-identical' ('the generator failed, exit ' + $code)
    }
    else
    {
        $status = @(& git -C $docs status --porcelain -- api 2>&1)
        $moved = @($status | Where-Object { $_ -notmatch '^\?\?' })
        $members = 0

        foreach ($line in @($out | Where-Object { $_ -match '^\S+\s+\d+ types\s+\d+ members' }))
        {
            $members += [int] ($line -replace '^\S+\s+\d+ types\s+(\d+) members.*$', '$1')
        }

        if ($moved.Count -eq 0)
        {
            Record 'OK' 'api reference byte-identical' ('{0} public members over {1} assemblies' -f $members, $surfaces.Count)
        }
        else
        {
            Show $moved 12
            Record 'FAIL' 'api reference byte-identical' ('{0} of {1} pages moved' -f $moved.Count, $surfaces.Count)
        }
    }
}

$solution = Join-Path $workspace 'Demo App\Ixen.DemoApp.sln'
$demoSolutionBuilt = $false

if (-not (Test-Path $solution))
{
    Record 'SKIP' 'demo solution, warning-free' 'Demo App is not beside Framework'
}
elseif ($null -eq $msbuild)
{
    Record 'SKIP' 'demo solution, warning-free' 'vswhere found no MSBuild'
}
else
{
    $out = @(& $msbuild $solution ('-p:Configuration=' + $Configuration) '-warnaserror' '-nologo' '-v:m' 2>&1)
    $code = $LASTEXITCODE

    if ($code -eq 0)
    {
        $demoSolutionBuilt = $true
        Record 'OK' 'demo solution, warning-free' 'the Android demo lives only in this one'
    }
    else
    {
        Show @($out | Where-Object { $_ -match ': (error|warning) ' }) 12
        Record 'FAIL' 'demo solution, warning-free' ('exit ' + $code)
    }
}

$demo = Join-Path $workspace 'Demo App\Ixen.DemoApp\Ixen.DemoApp.csproj'
$reference = Join-Path $framework 'ci\demo-frame.md5'

if ($SkipDemo)
{
    Record 'SKIP' 'demo frame unchanged' 'asked to skip'
}
elseif (-not (Test-Path $demo))
{
    Record 'SKIP' 'demo frame unchanged' 'Demo App is not beside Framework'
}
elseif (-not $toolBuilt)
{
    Record 'SKIP' 'demo frame unchanged' 'Ixen.Docs was not built'
}
elseif (-not (Test-Path $reference))
{
    Record 'FAIL' 'demo frame unchanged' ('no reference hash at ' + $reference)
}
else
{
    $out = @(& dotnet build $demo -c $Configuration --nologo -warnaserror 2>&1)
    $code = $LASTEXITCODE

    if ($code -ne 0)
    {
        Show @($out | Where-Object { $_ -match ': (error|warning) ' }) 8
        Record 'FAIL' 'demo frame unchanged' ('the demo did not build, exit ' + $code)
    }
    else
    {
        $expected = ((Get-Content $reference -TotalCount 1) -replace '\s', '').ToUpperInvariant()
        $dll = Join-Path $workspace ('Demo App\Ixen.DemoApp\bin\' + $Configuration + '\net10.0\Ixen.DemoApp.dll')
        $shot = Join-Path ([System.IO.Path]::GetTempPath()) 'ixen-verify-demo.png'

        $out = @(& dotnet run --project $tools -c $Configuration --no-build -- --render $dll 1282 753 $shot --component MainComponent 2>&1)
        $code = $LASTEXITCODE

        if ($code -ne 0 -or -not (Test-Path $shot))
        {
            Show @($out | Select-Object -Last 8) 8
            Record 'FAIL' 'demo frame unchanged' ('the render failed, exit ' + $code)
        }
        else
        {
            $actual = (Get-FileHash $shot -Algorithm MD5).Hash.ToUpperInvariant()

            if ($actual -eq $expected)
            {
                Record 'OK' 'demo frame unchanged' $actual
            }
            else
            {
                Record 'FAIL' 'demo frame unchanged' ('{0}, the reference says {1}' -f $actual, $expected)
            }

            Remove-Item $shot -ErrorAction SilentlyContinue
        }
    }
}

$exe = Join-Path $workspace ('Demo App\Ixen.DemoApp.Desktop\bin\' + $Configuration + '\net10.0\Ixen.DemoApp.Desktop.exe')

if ($SkipHostFrame)
{
    Record 'SKIP' 'host frame matches library' 'asked to skip'
}
elseif ($SkipDemo -or -not (Test-Path $exe))
{
    Record 'SKIP' 'host frame matches library' 'no desktop demo beside Framework'
}
elseif (-not $toolBuilt)
{
    Record 'SKIP' 'host frame matches library' 'Ixen.Docs was not built'
}
elseif (-not $demoSolutionBuilt)
{
    Record 'SKIP' 'host frame matches library' 'the demo solution did not build'
}
else
{
    $shot = Join-Path ([System.IO.Path]::GetTempPath()) 'ixen-verify-host.png'
    $said = $shot + '.txt'
    $lib = Join-Path ([System.IO.Path]::GetTempPath()) 'ixen-verify-lib.png'

    Remove-Item $shot -ErrorAction SilentlyContinue
    Remove-Item $said -ErrorAction SilentlyContinue

    $run = Start-Process -FilePath $exe -ArgumentList '--capture', ('"' + $shot + '"') -Wait -PassThru
    $code = $run.ExitCode

    if ($code -ne 0 -or -not (Test-Path $shot) -or -not (Test-Path $said))
    {
        Record 'FAIL' 'host frame matches library' ('the host produced no frame, exit ' + $code + ' - a runner with no interactive desktop needs -SkipHostFrame')
    }
    else
    {
        $geometry = @(((Get-Content $said -TotalCount 1) -split '\s+') | Where-Object { $_ -ne '' })
        $device_w = $geometry[0]
        $device_h = $geometry[1]
        $scale = $geometry[2]
        $fonts = if ($geometry.Count -gt 3) { $geometry[3] } else { '1' }
        $backend = if ($geometry.Count -gt 4) { $geometry[4] } else { 'unknown' }
        $dll = Join-Path $workspace ('Demo App\Ixen.DemoApp\bin\' + $Configuration + '\net10.0\Ixen.DemoApp.dll')

        $out = @(& dotnet run --project $tools -c $Configuration --no-build -- --render $dll $device_w $device_h $lib --component MainComponent --scale $scale --font-scale $fonts 2>&1)
        $code = $LASTEXITCODE

        if ($code -ne 0 -or -not (Test-Path $lib))
        {
            Show @($out | Select-Object -Last 6) 6
            Record 'FAIL' 'host frame matches library' ('the render failed, exit ' + $code)
        }
        else
        {
            $one = (Get-FileHash $shot -Algorithm MD5).Hash.ToUpperInvariant()
            $two = (Get-FileHash $lib -Algorithm MD5).Hash.ToUpperInvariant()

            if ($one -eq $two)
            {
                Record 'OK' 'host frame matches library' ('{0}, {1} x {2} at scale {3}, font scale {4}, {5}' -f $backend, $device_w, $device_h, $scale, $fonts, $one)
            }
            else
            {
                $out = @(& dotnet run --project $tools -c $Configuration --no-build -- --diff $shot $lib 2>&1)

                Show @($out | Where-Object { $_ -match '^difference' }) 2
                Record 'FAIL' 'host frame matches library' ('the {0} path and the library disagree at {1} x {2} scale {3} font scale {4}' -f $backend, $device_w, $device_h, $scale, $fonts)
            }

            Remove-Item $lib -ErrorAction SilentlyContinue
        }

        Remove-Item $shot -ErrorAction SilentlyContinue
        Remove-Item $said -ErrorAction SilentlyContinue
    }
}

$browserHead = Join-Path $workspace 'Demo App\Ixen.DemoApp.Browser\Ixen.DemoApp.Browser.csproj'
$browserBuilt = $false

if ($SkipBrowser)
{
    Record 'SKIP' 'browser head, warning-free' 'asked to skip'
}
elseif (-not (Test-Path $browserHead))
{
    Record 'SKIP' 'browser head, warning-free' 'Demo App is not beside Framework'
}
elseif (@(& dotnet workload list 2>&1 | Where-Object { $_ -match '^\s*wasm-tools' }).Count -eq 0)
{
    Record 'SKIP' 'browser head, warning-free' 'no wasm-tools workload (dotnet workload install wasm-tools)'
}
else
{
    $out = @(& dotnet build $browserHead -c $Configuration --nologo -warnaserror 2>&1)
    $code = $LASTEXITCODE

    if ($code -eq 0)
    {
        $browserBuilt = $true
        Record 'OK' 'browser head, warning-free' 'the browser host and the demo relinked to WebAssembly'
    }
    else
    {
        Show @($out | Where-Object { $_ -match ': (error|warning) ' } | Sort-Object -Unique) 8
        Record 'FAIL' 'browser head, warning-free' ('exit ' + $code)
    }
}

$driver = Join-Path $workspace 'Misc\web\drive.mjs'
$edgeKey = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe'

if ($SkipBrowser)
{
    Record 'SKIP' 'browser driver' 'asked to skip'
}
elseif (-not $browserBuilt)
{
    Record 'SKIP' 'browser driver' 'the browser head was not built'
}
elseif (-not (Test-Path $driver))
{
    Record 'SKIP' 'browser driver' 'Misc\web\drive.mjs is not beside Framework'
}
elseif ($null -eq (Get-Command node -ErrorAction SilentlyContinue))
{
    Record 'SKIP' 'browser driver' 'node is not on PATH'
}
elseif (-not (Test-Path $edgeKey))
{
    Record 'SKIP' 'browser driver' 'Microsoft Edge is not installed'
}
else
{
    $serverLog = Join-Path ([System.IO.Path]::GetTempPath()) 'ixen-verify-browser.log'
    $serverErr = $serverLog + '.err'
    $driveOut = Join-Path ([System.IO.Path]::GetTempPath()) 'ixen-verify-drive'

    Remove-Item $serverLog, $serverErr -ErrorAction SilentlyContinue

    $server = Start-Process -FilePath 'dotnet' -ArgumentList 'run', '--project', ('"' + $browserHead + '"'), '-c', $Configuration, '--no-build' -RedirectStandardOutput $serverLog -RedirectStandardError $serverErr -PassThru -WindowStyle Hidden
    $url = $null

    for ($i = 0; $i -lt 180 -and $null -eq $url -and -not $server.HasExited; $i++)
    {
        Start-Sleep -Seconds 1

        $hit = @(Select-String -Path $serverLog -Pattern 'App url: (http://\S+)' -ErrorAction SilentlyContinue)

        if ($hit.Count -gt 0)
        {
            $url = $hit[0].Matches[0].Groups[1].Value
        }
    }

    if ($null -eq $url)
    {
        Show @(Get-Content $serverLog, $serverErr -ErrorAction SilentlyContinue | Select-Object -Last 6) 6
        Record 'FAIL' 'browser driver' 'the development server gave no address'
    }
    else
    {
        $out = @(& node $driver $url $driveOut 2>&1)
        $code = $LASTEXITCODE
        $checks = @($out | Where-Object { $_ -match '^(ok|FAIL) ' })
        $failures = @($checks | Where-Object { $_ -match '^FAIL ' })

        if ($code -eq 0 -and $checks.Count -gt 0 -and $failures.Count -eq 0)
        {
            Record 'OK' 'browser driver' ('{0} checks in headless Edge' -f $checks.Count)
        }
        else
        {
            Show @($failures + @($out | Select-Object -Last 3)) 10
            Record 'FAIL' 'browser driver' ('{0} of {1} checks failed, exit {2}' -f $failures.Count, $checks.Count, $code)
        }
    }

    if (-not $server.HasExited)
    {
        $null = & taskkill /T /F /PID $server.Id 2>&1
    }

    Remove-Item $serverLog, $serverErr -ErrorAction SilentlyContinue
}

Record 'SKIP' 'vs extension' 'net472 and the VSSDK, and its six MEF warnings are pre-existing'

$passed = Verdicts 'OK'
$failed = Verdicts 'FAIL'
$skipped = Verdicts 'SKIP'

Write-Host ''
Write-Host ('verify : {0} passed, {1} failed, {2} skipped' -f $passed, $failed, $skipped)

if ($skipped -gt 0)
{
    Write-Host 'a green run claims only what it checked - the SKIP lines say what it did not'
}

Write-Host ''

if ($failed -gt 0)
{
    exit 1
}

exit 0
