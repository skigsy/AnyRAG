# Ask a local model the scripted conversations from answer_collections.py through the packaged window.
# Run in PowerShell 7 (STA) against an extracted Windows ZIP, with an OpenAI-compatible
# chat server already running on 127.0.0.1:8080. Every document is synthetic.
param([Parameter(Mandatory)][string]$Directory, [Parameter(Mandatory)][string]$Output, [string]$Label = 'candidate')
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$root = (Resolve-Path -LiteralPath $Directory).Path
[Reflection.Assembly]::LoadFile((Join-Path $root 'AnyRAG.exe')) | Out-Null
$work = Join-Path ([IO.Path]::GetTempPath()) ('anyrag-eval-' + [guid]::NewGuid())
python -B (Join-Path $PSScriptRoot 'answer_collections.py') $work
if ($LASTEXITCODE) { throw 'Could not write the collections.' }
$cases = Get-Content -Raw -LiteralPath (Join-Path $work 'cases.json') | ConvertFrom-Json -AsHashtable
$window = [FirstSearch]::Create((Join-Path $work 'app'))
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new($window.Dispatcher))
function Control($name) { $window.FindName($name) }
function Text-Of($block) { [Windows.Documents.TextRange]::new($block.ContentStart, $block.ContentEnd).Text }
function Press($button) {
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $timeout = [DateTime]::UtcNow.AddSeconds(240)
    while (!(Control Panel).IsEnabled) {
        if ([DateTime]::UtcNow -gt $timeout) { throw 'The window did not finish.' }
        $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 15
    }
}
$results = [Collections.Generic.List[object]]::new()
try {
    foreach ($name in $cases.Keys) {
        if ((Control Library).Visibility -eq 'Visible') { Press (Control Change) }
        (Control Folder).Text = Join-Path $work $name
        Press (Control Start)
        Press (Control ChatToggle)
        (Control Manual).IsExpanded = $true
        (Control Provider).SelectedIndex = 1
        Press (Control Connect)
        if ((Control Ask).Visibility -ne 'Visible') { throw 'Start a chat model on 127.0.0.1:8080 first.' }
        $model = [string](Control Models).SelectedItem
        $conversation = 0
        foreach ($turns in $cases[$name]) {
            $conversation++
            Press (Control ClearChat)
            foreach ($case in $turns) {
                $before = if ((Control Turns).Children.Count) { (Control Turns).Children[0] } else { $null }
                (Control Question).Text = $case.ask
                $clock = [Diagnostics.Stopwatch]::StartNew()
                Press (Control Ask)
                $seconds = [Math]::Round($clock.Elapsed.TotalSeconds, 1)
                $card = $null
                if ((Control Turns).Children.Count -and ![object]::ReferenceEquals((Control Turns).Children[0], $before)) {
                    $card = (Control Turns).Children[0].Child
                }
                $kind = if (!$card) { 'none' } elseif ($card.Tag) { [string]$card.Tag } else { 'answer' }
                $answer = if ($card) { (Text-Of $card.Children[1]).Trim() } else { ((Control Message).Text + ' ' + (Control ErrorText).Text).Trim() }
                $cited = @(if ($card -and $kind -ne 'insufficient') {
                    $card.Children | Where-Object { $_ -is [Windows.Controls.Button] } | ForEach-Object { Split-Path $_.ToolTip -Leaf }
                })
                if ($case.decline) {
                    $facts = $sources = $null
                    $passed = $kind -in 'insufficient', 'none' -or
                        $answer -match "(?i)\b(no|not|doesn't|does not|isn't|cannot|can't|unable|don't)\b"
                } else {
                    $stated = $answer -replace '\[\d+\]'
                    $facts = @($case.facts | Where-Object { $stated -notmatch $_ }).Count -eq 0
                    $sources = @($case.files | Where-Object { $cited -notcontains $_ }).Count -eq 0
                    $passed = $kind -in 'answer', 'quoted' -and $facts -and $sources
                }
                $results.Add([ordered]@{
                    collection = $name; conversation = $conversation; question = $case.ask; kind = $kind
                    answer = $answer; cited = $cited; facts = $facts; sources = $sources; passed = $passed; seconds = $seconds
                })
                '{0,-5} {1,-12} {2,5}s  {3}' -f $(if ($passed) { 'PASS' } else { 'MISS' }), $kind, $seconds, $case.ask
            }
        }
    }
    $answerable = @($results | Where-Object { $_.facts -ne $null })
    $byFolder = [ordered]@{}
    foreach ($group in $results | Group-Object { $_.collection }) {
        $byFolder[$group.Name] = '{0} of {1}' -f @($group.Group | Where-Object passed).Count, $group.Count
    }
    $summary = [ordered]@{
        label = $Label; model = $model; passed = @($results | Where-Object passed).Count; total = $results.Count
        answered = @($answerable | Where-Object { $_.kind -in 'answer', 'quoted' }).Count; answerable = $answerable.Count
        declined_correctly = @($results | Where-Object { $_.facts -eq $null -and $_.passed }).Count
        by_folder = $byFolder
        median_seconds = ($results | ForEach-Object seconds | Sort-Object)[[int][Math]::Floor($results.Count / 2)]
    }
    [ordered]@{ summary = $summary; results = $results } | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $Output -Encoding utf8NoBOM
    "$Label passed $($summary.passed) of $($summary.total), answered $($summary.answered) of $($summary.answerable) answerable questions"
} finally {
    $window.Close()
    if ((Split-Path $work -Leaf) -match '^anyrag-eval-[0-9a-f-]{36}$' -and
        (Split-Path $work -Parent) -eq [IO.Path]::GetTempPath().TrimEnd('\')) {
        Remove-Item -LiteralPath $work -Force -Recurse
    }
}
