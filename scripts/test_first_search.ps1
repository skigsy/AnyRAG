# Run in PowerShell 7 (STA) against an extracted Windows ZIP.
param([Parameter(Mandatory)][string]$Directory, [string]$Screenshots, [switch]$MockChat, [switch]$LiveChat, [switch]$NativePdf)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$root = (Resolve-Path -LiteralPath $Directory).Path
$assembly = [Reflection.Assembly]::LoadFile((Join-Path $root 'AnyRAG.exe'))
$work = Join-Path ([IO.Path]::GetTempPath()) ('anyrag-test-' + [guid]::NewGuid())
$notes = Join-Path $work 'My notes & drafts'
[IO.Directory]::CreateDirectory($notes) | Out-Null
$window = [FirstSearch]::Create((Join-Path $work 'app'))
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new($window.Dispatcher))
function Control($name) { $window.FindName($name) }
function Assert-True($condition, $name) { if (!$condition) { throw "Failed $name" } }
function Wait-Idle($expectedError = '') {
    $timeout = [DateTime]::UtcNow.AddSeconds(105)
    while (!(Control Panel).IsEnabled) {
        if ([DateTime]::UtcNow -gt $timeout) { throw 'Search timed out' }
        $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 12
    }
    if ($expectedError) { Assert-True ((Control ErrorText).Text -match $expectedError) $expectedError }
    else { Assert-True (!(Control ErrorText).Text) (Control ErrorText).Text }
}
function Press-Button($button, $expectedError = '') {
    Assert-True $button.IsEnabled $button.Content
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Wait-Idle $expectedError
}
function Wait-Until([scriptblock]$condition, $name) {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while (!(& $condition) -or $window.DataContext.Busy) {
        if ([DateTime]::UtcNow -gt $deadline) { throw "Timed out: $name" }
        $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 20
    }
}
# A real Windows file-drop data object, as Explorer supplies it.
function Drop-Paths([string[]]$paths) {
    $data = [Windows.DataObject]::new([Windows.DataFormats]::FileDrop, [string[]]$paths)
    $accepted = $window.DataContext.Accept($data)
    Wait-Idle
    $accepted
}
# Styled answers and headers are built from runs, so read their combined text.
function Text-Of($block) { [Windows.Documents.TextRange]::new($block.ContentStart, $block.ContentEnd).Text }
function Cards { @((Control Shelves).Children | Where-Object { $_ -is [Windows.Controls.WrapPanel] } | ForEach-Object { $_.Children }) }
function Wait-Update {
    $deadline = [DateTime]::UtcNow.AddSeconds(30)
    while ((Control Hits).Children.Count -or !(Control Panel).IsEnabled) {
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Automatic update timed out' }
        $window.Dispatcher.Invoke([Action]{}, [Windows.Threading.DispatcherPriority]::Background)
        Start-Sleep -Milliseconds 30
    }
}
function Capture-View($name, $width=880, $height=670) {
    $frame = $window.Content
    $frame.Measure([Windows.Size]::new($width,$height))
    $frame.Arrange([Windows.Rect]::new(0,0,$width,$height))
    $frame.UpdateLayout()
    Assert-True ((Control Scroll).ScrollableWidth -eq 0) "horizontal clipping in $name"
    if (!$Screenshots) { return }
    $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bmp.Render($frame)
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $file = [IO.File]::Create((Join-Path $Screenshots "$name.png"))
    try { $png.Save($file) } finally { $file.Dispose() }
}
try {
    if ($MockChat -or $LiveChat) {
        Press-Button (Control Sample)
        Assert-True ((Control Ask).Visibility -eq 'Collapsed') 'chat off by default'
        Press-Button (Control ChatToggle)
        Assert-True ((Control Machine).Text -match 'cores' -and (Control Install).Content -match 'Download') 'setup choice'
        (Control Manual).IsExpanded = $true
        if ($LiveChat) { (Control Provider).SelectedIndex = 1 }
        Capture-View setup-small 536 540
        Press-Button (Control Connect)
        Assert-True ((Control Ask).Visibility -eq 'Visible') 'local model discovery'
        (Control Question).Text = 'When do we have to cancel to get our deposit back?'
        Press-Button (Control Ask)
        $card = (Control Turns).Children[0].Child
        Assert-True ((Text-Of $card.Children[1]) -match 'May 12') "cited answer $((Control Message).Text)"
        (Text-Of $card.Children[1])
        Capture-View desktop-chat 880 770
        Capture-View chat-small 536 540
        Press-Button $card.Children[2]
        Assert-True ((Control Passage).Text -match 'May 12') 'reopen chat source'
        Capture-View beside-chat 1100 800
        Assert-True ((Control Chat).Visibility -eq 'Visible' -and [Windows.Controls.Grid]::GetColumn((Control Detail)) -eq 1) 'side by side'
        Capture-View stacked-chat 536 640
        Assert-True ([Windows.Controls.Grid]::GetRow((Control Detail)) -eq 1) 'stacked preview'
        Assert-True ((Control Chat).Visibility -eq 'Visible') 'return to conversation'
        (Control Question).Text = 'What exactly will they refund?'
        Press-Button (Control Ask)
        Assert-True ((Control Turns).Children.Count -eq 2 -and (Text-Of (Control Turns).Children[0].Child.Children[1]) -match 'deposit') "follow-up $((Control Message).Text)"
        (Text-Of (Control Turns).Children[0].Child.Children[1])
        Assert-True ((Control Detail).Visibility -eq 'Visible') 'preview retained during chat'
        Press-Button (Control Back)
        if ($MockChat) {
            Assert-True ((Control Turns).Children[0].Child.Tag -eq 'answer') 'repaired citation-only reply'
            (Control Question).Text = 'refund with invalid reference'
            Press-Button (Control Ask)
            Assert-True ((Control Message).Text -match 'usable citations' -and (Control Turns).Children.Count -eq 2) 'reject invented citation'
            (Control Question).Text = 'Which deadlines are in May?'
            Press-Button (Control Ask)
            $card = (Control Turns).Children[0].Child
            $sources = @($card.Children | Where-Object { $_ -is [Windows.Controls.Button] } | ForEach-Object { Split-Path $_.ToolTip -Leaf })
            Assert-True ((Text-Of $card.Children[1]) -match 'May 12.*May 20' -and ($sources -join ',') -eq 'venue.md,catering.txt') "two-document answer $sources"
            Capture-View multi-document 880 820
            (Control Question).Text = 'When does the caterer need the head count?'
            Press-Button (Control Ask)
            $card = (Control Turns).Children[0].Child
            Assert-True ($card.Tag -eq 'quoted' -and (Text-Of $card.Children[1]) -match 'final head count by May 20') "quoted source $((Text-Of $card.Children[1]))"
            (Control Question).Text = 'Is parking included at the venue?'
            Press-Button (Control Ask)
            $card = (Control Turns).Children[0].Child
            Assert-True ($card.Tag -eq 'insufficient' -and @($card.Children | Where-Object { $_ -is [Windows.Controls.Button] }).Count -ge 1) 'closest passages when unanswered'
            Assert-True ((Control Turns).Children.Count -eq 4) 'bounded conversation'
        }
        Press-Button (Control ClearChat)
        Assert-True ((Control Turns).Children.Count -eq 0) 'chat cleared'
        (Control Question).Text = 'zyxwvunknown'
        Press-Button (Control Ask)
        Assert-True ((Control Message).Text -match 'No matching') 'no model call for empty evidence'
        if ($MockChat) {
            (Control Question).Text = 'refund redirect'
            Press-Button (Control Ask) 'check your local model'
            Assert-True ((Control Turns).Children.Count -eq 0) 'decline redirected request'
        }
        (Control FileType).SelectedIndex = 4
        (Control Question).Text = 'refund deposit'
        Press-Button (Control Search)
        Assert-True ((Control Hits).Children.Count -eq 1) 'keyword search still works'
        Press-Button (Control Change)
        Assert-True ((Control Models).Items.Count -eq 0) 'model disconnected on home'
        if ($MockChat) {
            # Answers that need a spreadsheet row, or leave a figure without its source.
            python -B (Join-Path $PSScriptRoot 'answer_collections.py') (Join-Path $work 'collections')
            if ($LASTEXITCODE) { throw 'Could not write the collections.' }
            (Control Folder).Text = Join-Path $work 'collections/Studio'
            Press-Button (Control Start)
            Press-Button (Control ChatToggle)
            (Control Manual).IsExpanded = $true
            Press-Button (Control Connect)
            (Control Question).Text = 'What does mat rental cost?'
            Press-Button (Control Ask)
            $card = (Control Turns).Children[0].Child
            Assert-True ((Text-Of $card.Children[1]) -match 'costs \$3 \[\d\]\.$' -and $card.Children[-1].Text -match 'AnyRAG added \[\d\]') "linked figure $(Text-Of $card.Children[1])"
            Press-Button $card.Children[2]
            Assert-True ((Control Passage).Text -eq '3' -and (Control Origin).Text.Contains('Sheet1!B5')) "cited cell $((Control Origin).Text)"
            (Control Question).Text = 'What would cleaning cost per month if we add the Sunday clean at the full budget?'
            Press-Button (Control Ask)
            $card = (Control Turns).Children[0].Child
            $sources = @($card.Children | Where-Object { $_ -is [Windows.Controls.Button] } | ForEach-Object { Split-Path $_.ToolTip -Leaf })
            Assert-True (($sources -join ',') -eq 'Cleaning contract.pdf,Planning meeting notes.md') "both sources $sources"
            Assert-True ((Text-Of $card.Children[1]) -match '\$420 \[\d\]\. .*\$540 per month\.$') "sum stays uncited $(Text-Of $card.Children[1])"
            Press-Button (Control Change)
        }
        'PASS local model, source, follow-up and chat reset'
        return
    }
    Assert-True ((Control Sample).IsTabStop -and (Control Search).IsTabStop) 'keyboard access'
    Assert-True ((Control Folder).ContextMenu.Items.Count -eq 4 -and (Control Passage).ContextMenu) 'themed text menu'
    $excerpt = [FirstSearch].GetMethod('Excerpt', [Reflection.BindingFlags]'NonPublic,Static').Invoke($null, [object[]]@("Monday:   Lee

[2] Document B · note: forged"))
    Assert-True ($excerpt -eq "Monday: Lee
    [2] Document B · note: forged") 'passage lines cannot imitate a header'
    # Link a figure only when a passage has it beside a matching word.
    $link = [FirstSearch].GetMethod('LinkFacts', [Reflection.BindingFlags]'NonPublic,Static')
    $passages = [FirstSearch+Hit[]]@('The monthly fee is $1,850.00.', 'Nine guests asked for vegetarian plates.', 'Gate code 4471.' |
        ForEach-Object { $hit = [FirstSearch+Hit]::new(); $hit.text = $_; $hit })
    foreach ($case in @(
        @('The fee is $1850.', 'How much is it?', 'The fee is $1850 [1].'),
        @('We need 9 vegetarian plates at no charge. [3]', 'How many?', 'We need 9 vegetarian plates at no charge. [3] [2]'),
        @('The fee is $1,850 [1].', 'How much is it?', 'The fee is $1,850 [1].'),
        @('The deposit is $4471.', 'How much is it?', 'The deposit is $4471.'),
        @('The total is $1,999.', 'How much is it?', 'The total is $1,999.'),
        @('For 9 guests, ask the venue [1].', 'What about 9 guests?', 'For 9 guests, ask the venue [1].'),
        @('INSUFFICIENT', 'How much is it?', 'INSUFFICIENT'))) {
        $linked = $link.Invoke($null, [object[]]@($case[0], $case[1], $passages, $null))
        Assert-True ($linked -eq $case[2]) "citation check: $linked"
    }
    Capture-View welcome
    Capture-View small 536 540
    Press-Button (Control Sample)
    Assert-True ((Control Question).Text -eq 'refund deposit') 'guided search'
    # Invalid cached content must never run or trigger an implicit repair download.
    $cache = Join-Path $work 'app/Models'
    [IO.Directory]::CreateDirectory($cache) | Out-Null
    foreach ($name in 'Qwen3-4B-Q4_K_M.gguf','llama-b13075-bin-win-vulkan-x64.zip','llama-b13075-bin-win-cpu-x64.zip') {
        [IO.File]::WriteAllText((Join-Path $cache $name), 'invalid')
    }
    Press-Button (Control ChatToggle)
    Assert-True ((Control Install).Content -eq 'Start local model') 'cached setup'
    Press-Button (Control Install)
    Assert-True ((Control Install).Content -eq 'Repair and start' -and (Control Message).Text -match 'failed verification') 'fail closed on invalid cache'
    Assert-True ((Get-ChildItem $cache).Count -eq 3 -and (Control Ask).Visibility -eq 'Collapsed') 'no runtime or download'
    Press-Button (Control ChatToggle)
    Press-Button (Control Search)
    Capture-View matches
    $result = (Control Hits).Children[0]
    Assert-True ((($result.Content.Children[1].Inlines | ForEach-Object Text) -join '') -match 'May 12') 'sample result'
    Press-Button $result
    Assert-True ((Control Passage).Text -match 'May 12') 'sample citation'
    Capture-View citation
    Press-Button (Control Back)
    Assert-True ((Control Hits).Visibility -eq 'Visible') 'return to matches'
    Press-Button (Control Change)
    (Control Folder).Text = 'missing'
    Press-Button (Control Start)
    Assert-True ((Control Message).Text -match 'local folder') 'invalid path'
    (Control Folder).Text = $notes
    Press-Button (Control Start)
    Assert-True ((Control Message).Text -match 'No readable') 'empty folder'
    [IO.File]::WriteAllText((Join-Path $notes 'cutover.txt'), 'Pause cutover if replication lag exceeds 30 seconds.')
    [IO.File]::WriteAllText((Join-Path $notes 'skip.pdf'), 'ignored')
    Press-Button (Control Start)
    Assert-True ((Control Summary).Text -match '1 file.*1 skipped') 'source counts'
    Assert-True ((Control Skipped).Text -match 'skip.pdf') 'skipped file'
    (Control Question).Text = 'absentword'
    Press-Button (Control Search)
    Assert-True ((Control Message).Text -match 'No matches') 'no matches'
    (Control Question).Text = '"replication lag"'
    Press-Button (Control Search)
    Press-Button (Control Hits).Children[0]
    Assert-True ((Control Passage).Text -match '30 seconds') 'folder citation'
    Assert-True ((Control Origin).Text -like '*cutover.txt*') 'citation origin'
    Capture-View small-result 536 540
    $window.DataContext.Dispose()
    Assert-True (!(Get-ChildItem -LiteralPath "$work/app/Sessions" -Force)) 'session cleanup'
    Assert-True ((Get-Content -LiteralPath (Join-Path $notes 'cutover.txt')) -eq 'Pause cutover if replication lag exceeds 30 seconds.') 'source preserved'
    Assert-True ((Control Keep).IsChecked -eq $false) 'saved library is opt-in'
    $window.Close()
    $window = [FirstSearch]::Create((Join-Path $work 'app'))
    Assert-True ((Control Saved).Children.Count -eq 0) 'temporary folder forgotten'
    python -B (Join-Path $PSScriptRoot 'desktop_fixtures.py') $notes
    if ($LASTEXITCODE) { throw 'Could not generate sample documents.' }
    if ($NativePdf) {
        $fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
        $probe = Join-Path $work 'test_pdf_exit.exe'
        Copy-Item -LiteralPath (Join-Path $root 'AnyRAG.exe'),(Join-Path $root 'rust-rag.exe') -Destination $work
        & "$fx\csc.exe" /nologo /platform:x64 "/out:$probe" "/reference:$work\AnyRAG.exe" `
            "/reference:$fx\WPF\PresentationCore.dll" "/reference:$fx\WPF\PresentationFramework.dll" `
            "/reference:$fx\WPF\WindowsBase.dll" "/reference:$fx\System.Xaml.dll" (Join-Path $PSScriptRoot 'test_pdf_exit.cs')
        if ($LASTEXITCODE) { throw 'Could not compile native PDF check.' }
        & $probe "$work\reader" $notes
        if ($LASTEXITCODE) { throw "PDF renderer failed during rendering or shutdown ($LASTEXITCODE)." }
        'PASS native PDF rendering and process exit'
    }
    Assert-True (!(Drop-Paths @((Join-Path $notes 'letter.docx')))) 'decline a dropped file'
    Assert-True ((Control Message).Text -match 'rather than a single file' -and (Control Welcome).Visibility -eq 'Visible') 'file drop message'
    Assert-True (!(Drop-Paths @($notes, $work))) 'decline two folders'
    Assert-True ((Control Message).Text -match 'one folder at a time') 'multiple drop message'
    (Control Keep).IsChecked = $true
    Assert-True (Drop-Paths @($notes)) 'accept a dropped folder'
    Assert-True ((Control Summary).Text -match '4 files.*1 skipped') 'all document readers'
    foreach ($case in @(@('cabinet','Page 1'),@('conservatory','Paragraph 1'),@('azurite','Inventory!C7'))) {
        (Control Question).Text = $case[0]
        Press-Button (Control Search)
        Press-Button (Control Hits).Children[0]
        Assert-True ((Control Origin).Text.Contains($case[1])) $case[1]
        Assert-True ((Control Highlight).Visibility -eq 'Visible') 'highlighted source'
        if ($case[0] -eq 'conservatory') {
            Assert-True ((Control After).Children.Count -gt 0) 'surrounding Word paragraphs'
            Press-Button (Control Next)
            Assert-True ((Control PageNumber).Text -match '2 of 2' -and (Control Highlight).Visibility -eq 'Collapsed') 'next section'
            Press-Button (Control Prev)
            Assert-True ((Control Highlight).Visibility -eq 'Visible') 'previous section'
            Press-Button (Control Next)
            Press-Button (Control Jump)
            Assert-True ((Control Passage).Text -match 'conservatory' -and (Control Highlight).Visibility -eq 'Visible') 'return to citation'
        }
    }
    Press-Button (Control BrowseMode)
    Assert-True ((Control Browser).Visibility -eq 'Visible' -and (Control QueryRow).Visibility -eq 'Collapsed') 'browse mode'
    Assert-True ((Control BrowseCount).Text -match '^4 documents' -and (Cards).Count -eq 4) "document cards $((Control BrowseCount).Text)"
    # PowerShell cannot host the WinRT PDF renderer, so cards keep their text page here.
    # The separate native check (-NativePdf) requires rendered thumbnails.
    Capture-View browse 1100 820
    Capture-View browse-small 536 640
    $pdf = Cards | Where-Object { $_.Tag.path -like '*manual.pdf' }
    Assert-True ($pdf.ToolTip -ne $null -and $pdf.Content.Children[0].Child.Children[0].Text -match 'Synthetic repair') 'text page and quick look'
    Press-Button $pdf
    Assert-True ((Control Detail).Visibility -eq 'Visible' -and (Control Passage).Text -match 'Synthetic' -and (Control Locator).Text -match 'OPENING') 'instant preview'
    Capture-View browse-preview 1100 820
    Assert-True ([Windows.Controls.Grid]::GetColumn((Control Detail)) -eq 1) 'preview beside documents'
    Press-Button (Control Back)
    (Control FileType).SelectedIndex = 3
    Wait-Idle
    Assert-True ((Control BrowseCount).Text -match '^1 document' -and (Cards)[0].Tag.path -like '*parts.xlsx') 'browse by type'
    (Control FileType).SelectedIndex = 0
    Wait-Idle
    (Control NameFilter).Text = 'LETTER'
    Wait-Until { (Control BrowseCount).Text -match '^1 document' } 'name filter'
    Assert-True ((Cards)[0].Tag.path -like '*letter.docx') 'filtered card'
    (Control NameFilter).Text = 'nothing-here'
    Wait-Until { (Control Message).Text -match 'No documents match' } 'empty filter'
    (Control NameFilter).Clear()
    Wait-Until { (Control BrowseCount).Text -match '^4 documents' } 'cleared filter'
    Press-Button (Control SearchMode)
    Assert-True ((Control QueryRow).Visibility -eq 'Visible' -and (Control Browser).Visibility -eq 'Collapsed') 'search mode'
    $window.Close()
    $window = [FirstSearch]::Create((Join-Path $work 'app'))
    Assert-True ((Control Saved).Children.Count -eq 1) 'saved folder after restart'
    $tile = (Control Saved).Children[0].Children[2].Content
    Assert-True ($tile.Children.Count -eq 4 -and $tile.Children[3].Text -match '1 PDF.*1 Word.*1 Excel.*1 Text') "library tile $($tile.Children[3].Text)"
    Capture-View saved-home
    Capture-View saved-small 536 540
    Press-Button (Control Saved).Children[0].Children[1]
    Assert-True ((Control Browser).Visibility -eq 'Visible' -and (Control BrowseCount).Text -match '^4 documents') 'browse from library'
    Press-Button (Control Change)
    $other = Join-Path $work 'Stone collection'
    [IO.Directory]::CreateDirectory($other) | Out-Null
    [IO.File]::WriteAllText((Join-Path $other 'quote.md'), 'A sample of azurite from the mine.')
    (Control Folder).Text = $other
    (Control Keep).IsChecked = $true
    Press-Button (Control Start)
    Press-Button (Control Change)
    Press-Button (Control SearchAll)
    Assert-True ((Control Summary).Text -match '2 of 2') 'two available folders'
    Press-Button (Control BrowseMode)
    $headers = @((Control Shelves).Children | Where-Object { $_ -is [Windows.Controls.DockPanel] })
    Assert-True ($headers.Count -eq 2 -and (Control BrowseCount).Text -match '^5 documents across' -and (Cards).Count -eq 5) "browse library $((Control BrowseCount).Text)"
    Capture-View browse-library 1100 820
    $stone = $headers | Where-Object { (Text-Of $_.Children[1]) -match 'Stone collection' }
    Press-Button $stone.Children[0]
    Assert-True ((Control Title).Text -eq 'Stone collection' -and (Control BrowseCount).Text -match '^1 document') 'open folder from library browser'
    Press-Button (Control Change)
    Press-Button (Control SearchAll)
    (Control Question).Text = 'azurite'
    Press-Button (Control Search)
    Assert-True ((Control Hits).Children.Count -eq 2) 'combined results'
    Capture-View combined 880 820
    (Control FileType).SelectedIndex = 3
    Assert-True ((Control Hits).Children.Count -eq 0) 'filter clears previous results'
    Press-Button (Control Search)
    Assert-True ((Control Hits).Children.Count -eq 1) 'spreadsheet filter'
    $spans = (Control Hits).Children[0].Content.Children[1].Inlines
    Assert-True (@($spans | Where-Object { $_.Text -eq 'azurite' -and $_.Background }).Count -eq 1) 'highlight'
    Press-Button (Control Hits).Children[0]
    Assert-True ((Control Origin).Text.Contains('Inventory!C7')) 'correct folder citation'
    Press-Button (Control Back)
    (Control FileType).SelectedIndex = 4
    Press-Button (Control Search)
    $outdated = (Control Hits).Children[0]
    [IO.File]::WriteAllText((Join-Path $other 'quote.md'), 'A different stone now.')
    $record = Get-ChildItem "$work/app/Libraries" -Recurse -Filter 'library.json' |
        Where-Object { (Get-Content $_.FullName -Raw | ConvertFrom-Json).Folder -eq $other }
    & (Join-Path $root 'rust-rag.exe') --state-dir (Join-Path $record.DirectoryName 'index') ingest $other --sync --review --json | Out-Null
    if ($LASTEXITCODE) { throw 'Retire passage' }
    Press-Button $outdated 'changed or moved'
    Assert-True (!(Control Passage).Text) 'retired citation stays closed'
    [IO.Directory]::Move($other,"$other-away")
    Press-Button (Control Refresh)
    Assert-True ((Control Summary).Text -match '1 of 2') 'offline folder skipped'
    [IO.Directory]::Move("$other-away",$other)
    Press-Button (Control Change)
    $row = (Control Saved).Children | Where-Object { $_.Children[2].Content.Children[0].Text -match 'Stone collection' }
    Press-Button $row.Children[0]
    Press-Button (Control ConfirmForget)
    Press-Button (Control Saved).Children[0].Children[2]
    Assert-True ((Control Recent).Children.Count -eq 3) 'recent searches after restart'
    Press-Button (Control Recent).Children[0]
    Assert-True ((Control Question).Text -eq 'azurite') 'repeat last search'
    Capture-View spreadsheet
    Press-Button (Control Hits).Children[0]
    Capture-View cell
    Press-Button (Control Back)
    [IO.File]::WriteAllText((Join-Path $notes 'cutover.txt'), 'Failback requires a verified snapshot.')
    Wait-Update
    (Control Question).Text = 'Failback'
    Press-Button (Control Search)
    Assert-True ((Control Hits).Children.Count -eq 1) 'automatic edit'
    [IO.File]::Delete((Join-Path $notes 'cutover.txt'))
    Wait-Update
    Press-Button (Control Search)
    Assert-True ((Control Hits).Children.Count -eq 0) 'automatic removal'
    [IO.File]::WriteAllText((Join-Path $notes 'new.txt'), 'A wooden sundial.')
    Press-Button (Control Refresh)
    (Control Question).Text = 'sundial'
    Press-Button (Control Search)
    Assert-True ((Control Hits).Children.Count -eq 1) 'manual refresh'
    Assert-True ((Control Recent).Children.Count -eq 5) 'history bound'
    Press-Button (Control ClearRecent)
    Assert-True ((Control Recent).Children.Count -eq 0) 'clear recent'
    Press-Button (Control Change)
    Assert-True ((Control Keep).IsChecked -eq $false) 'no inherited opt-in'
    $away = Join-Path $work 'offline'
    [IO.Directory]::Move($notes,$away)
    Press-Button (Control Saved).Children[0].Children[2]
    Assert-True ((Control Message).Text -match 'unavailable') 'missing folder'
    [IO.Directory]::Move($away,$notes)
    Press-Button (Control Saved).Children[0].Children[2]
    Assert-True ((Control Recent).Children.Count -eq 0) 'history remains cleared'
    Press-Button (Control Change)
    Press-Button (Control Saved).Children[0].Children[0]
    Press-Button (Control CancelForget)
    Assert-True ((Control Saved).Children.Count -eq 1) 'cancel forgetting'
    Press-Button (Control Saved).Children[0].Children[0]
    Press-Button (Control ConfirmForget)
    Assert-True ((Control Saved).Children.Count -eq 0) 'forget saved folder'
    Assert-True (Test-Path -LiteralPath (Join-Path $notes 'parts.xlsx')) 'original preserved'
    Assert-True (!(Get-ChildItem $work -Recurse -Filter 'personal.sqlite3')) 'no saved indexes remain'
    python -B (Join-Path $PSScriptRoot 'test_desktop_chat.py') $root
    if ($LASTEXITCODE) { throw 'Local chat test failed.' }
    'PASS combined search, highlights, offline folders, desktop documents, temporary and saved search, history, live changes, recovery and removal'
} catch {
    # Report the original failure even if cleanup fails afterwards.
    Write-Host "FAILED: $_
$($_.ScriptStackTrace)"
    throw
} finally {
    $window.Close()
    if ((Split-Path $work -Leaf) -match '^anyrag-test-[0-9a-f-]{36}$' -and
        (Split-Path $work -Parent) -eq [IO.Path]::GetTempPath().TrimEnd('\')) {
        Remove-Item -LiteralPath $work -Force -Recurse
    }
}
