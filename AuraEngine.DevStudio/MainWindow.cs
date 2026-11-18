using AuraEngine.DevStudio.Core;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;

namespace AuraEngine.DevStudio;

internal sealed class MainWindow : Window
{
    private readonly StudioController _controller;
    private readonly ComboBox _versions = new() { DisplayMemberPath = nameof(StudioVersion.Title) };
    private readonly ComboBox _nodes = new() { DisplayMemberPath = nameof(StudioNode.Title) };
    private readonly ComboBox _snapshots = new() { DisplayMemberPath = nameof(SnapshotChoice.Title) };
    private readonly TextBox _snapshotName = new() { Text = "checkpoint_01" };
    private readonly CheckBox _buildBefore = new() { IsChecked = true };
    private readonly TextBox _log = Viewer();
    private readonly TextBox _data = Viewer();
    private readonly TextBlock[] _summaryRows = Enumerable.Range(0, 5).Select(_ => new TextBlock
    { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#E7EDF7"), Margin = new Thickness(0, 0, 0, 6) }).ToArray();
    private readonly TextBlock[] _summaryLabels = Enumerable.Range(0, 5).Select(_ => new TextBlock
    { Foreground = Brush("#93A4BD"), Margin = new Thickness(0, 0, 16, 6) }).ToArray();
    private readonly TextBox _errorDetail = Viewer();
    private readonly ListBox _errors = new() { DisplayMemberPath = nameof(ErrorEntry.Title) };
    private readonly TextBlock _status = new();
    private readonly System.Windows.Shapes.Ellipse _statusDot = new() { Width = 8, Height = 8, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _statusPill = new() { CornerRadius = new CornerRadius(16), Padding = new Thickness(13, 6, 14, 7), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center };
    private StudioStatusTone? _statusTone;
    private readonly TextBlock _identity = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _freshness = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _sessionLogWarning = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#FFD2C2"), Visibility = Visibility.Collapsed };
    private readonly TextBlock _gameLogWarning = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#FFD2C2"), Visibility = Visibility.Collapsed };
    private readonly TextBlock _commandLogWarning = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#FFD2C2"), Visibility = Visibility.Collapsed };
    private readonly TextBlock _session = new();
    private readonly TextBlock _fps = new();
    private readonly TextBlock _memory = new();
    private readonly TextBlock _scene = new();
    private readonly TextBlock _sceneNamespace = new() { Foreground = Brush("#7386A1"), FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly TextBlock _sessionHint = new() { Foreground = Brush("#93A4BD"), FontSize = 12, Margin = new Thickness(10, 0, 0, 0) };
    private readonly TextBlock _errorCount = new() { Foreground = Brush("#FFD2C2"), FontSize = 11, FontWeight = FontWeights.SemiBold };
    private readonly Border _errorBadge = new() { Background = Brush("#5A2F2A"), CornerRadius = new CornerRadius(8), Padding = new Thickness(6, 1, 6, 1), Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
    private readonly TextBlock _errorsEmpty = new() { Foreground = Brush("#93A4BD"), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 460, LineHeight = 21 };
    private readonly GridSplitter _errorSplitter = new() { Height = 11, HorizontalAlignment = HorizontalAlignment.Stretch, ResizeDirection = GridResizeDirection.Rows, ResizeBehavior = GridResizeBehavior.PreviousAndNext };
    private readonly List<Button> _idleButtons = [];
    private readonly List<Button> _liveButtons = [];
    private readonly BoundedUiLog _lines = new();
    private readonly GameLogFailureMemory _gameLogMemory = new();
    private readonly Dictionary<string, string> _pending = new();
    private readonly HashSet<string> _seenErrors = new();
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };
    private bool _busy;
    private readonly OperationFailureStatus _operationFailure = new();
    private bool _closingAfterStop;
    private long _sourcePreviewGeneration;
    private string? _observedSession;
    private long _logPosition;
    private string _partialLine = "";
    private string _lastState = "";

    private sealed record SnapshotChoice(string? Name, string Title);
    private sealed record ErrorEntry(string Title, string Detail, string? File, int Line);
    private enum ButtonKind { Default, Primary, Danger }

    public MainWindow(string repositoryRoot)
    {
        _controller = new(repositoryRoot);
        _controller.Output += line => _lines.Enqueue(line);
        _controller.SourceResolved += description => { ++_sourcePreviewGeneration; _identity.Text = description; };
        Title = T("WindowTitle");
        Width = 1280; Height = 850; MinWidth = 1040; MinHeight = 680;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Brush("#0D1422"); Foreground = Brush("#E7EDF7");
        FontFamily = new FontFamily("Microsoft YaHei UI"); FontSize = 13;
        Content = BuildLayout();
        _versions.SelectionChanged += async (_, _) => await SelectVersionAsync();
        _errors.SelectionChanged += (_, _) => _errorDetail.Text = (_errors.SelectedItem as ErrorEntry)?.Detail ?? "";
        _errorDetail.TextWrapping = TextWrapping.Wrap;
        _errorDetail.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        _buildBefore.Content = T("BuildBefore");
        Closing += async (_, e) =>
        {
            if (_closingAfterStop || !_controller.IsRunning) return;
            e.Cancel = true;
            if (_busy) return;
            if (MessageBox.Show(T("CloseWithGame"), T("WindowTitle"), MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            await Guard(async () =>
            {
                if (await _controller.StopAsync()) { _closingAfterStop = true; Close(); }
            });
        };
        Closed += (_, _) => _timer.Stop();
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        Loaded += async (_, _) => await Guard(() =>
        {
            var manifest = StudioManifest.Read(Path.Combine(repositoryRoot, "development", "versions.json"));
            _versions.ItemsSource = manifest.Versions;
            _versions.SelectedIndex = 0;
            _lines.Enqueue(T("Welcome"));
            return Task.CompletedTask;
        });
    }

    private UIElement BuildLayout()
    {
        var root = new Grid { Margin = new Thickness(24, 20, 24, 18) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Children.Add(BuildHeader());

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(320) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(body, 1); root.Children.Add(body);
        body.Children.Add(BuildSidebar());
        var workspace = BuildWorkspace(); Grid.SetColumn(workspace, 2); body.Children.Add(workspace);

        var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0) };
        var open = Button("OpenSession", () =>
        {
            var directory = _controller.SessionDirectory ?? _controller.DataRoot;
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
            return Task.CompletedTask;
        });
        open.Margin = new Thickness(15, 0, 0, 0); DockPanel.SetDock(open, Dock.Right); footer.Children.Add(open);
        _session.Text = T("NoSession"); _session.Foreground = Brush("#93A4BD"); _session.TextTrimming = TextTrimming.CharacterEllipsis; _session.VerticalAlignment = VerticalAlignment.Center;
        footer.Children.Add(_session); Grid.SetRow(footer, 2); root.Children.Add(footer);
        return root;
    }

    private UIElement BuildHeader()
    {
        var header = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = T("Brand"), Foreground = Brush("#7DCCCA"), FontWeight = FontWeights.SemiBold, FontSize = 11 });
        title.Children.Add(new TextBlock { Text = T("Heading"), FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 3) });
        title.Children.Add(new TextBlock { Text = T("Subtitle"), Foreground = Brush("#93A4BD"), FontSize = 12 });
        header.Children.Add(title);
        _status.FontSize = 13; _status.FontWeight = FontWeights.SemiBold; _status.VerticalAlignment = VerticalAlignment.Center;
        var pill = new StackPanel { Orientation = Orientation.Horizontal };
        pill.Children.Add(_statusDot); pill.Children.Add(_status);
        _statusPill.Child = pill; _statusPill.Margin = new Thickness(16, 0, 0, 0);
        Grid.SetColumn(_statusPill, 1); header.Children.Add(_statusPill);
        var warnings = new StackPanel();
        foreach (var warning in new[] { _sessionLogWarning, _gameLogWarning, _commandLogWarning }) warnings.Children.Add(WarningBanner(warning));
        Grid.SetRow(warnings, 1); Grid.SetColumnSpan(warnings, 2); header.Children.Add(warnings);
        return header;
    }

    private UIElement BuildSidebar()
    {
        var sidebar = new StackPanel { Margin = new Thickness(0, 0, 8, 0) };
        sidebar.Children.Add(SectionHeader("SectionLaunch", first: true));
        sidebar.Children.Add(Label("Version")); sidebar.Children.Add(StyleCombo(_versions));
        _identity.Foreground = Brush("#93A4BD"); _identity.FontSize = 11; _identity.Margin = new Thickness(0, 7, 0, 2);
        sidebar.Children.Add(_identity);
        sidebar.Children.Add(Label("Node")); sidebar.Children.Add(StyleCombo(_nodes));
        sidebar.Children.Add(Label("Snapshot")); sidebar.Children.Add(StyleCombo(_snapshots));
        _buildBefore.Margin = new Thickness(0, 14, 0, 9); sidebar.Children.Add(_buildBefore);
        sidebar.Children.Add(Pair(
            Button("Launch", Launch, _idleButtons, ButtonKind.Primary),
            Button("BuildOnly", async () => await _controller.BuildAsync(SelectedVersion()), _idleButtons)));

        sidebar.Children.Add(SectionHeader("SectionSource"));
        _freshness.Text = T("BuildInputsNotChecked");
        _freshness.Foreground = Brush("#E3BF78");
        _freshness.Margin = new Thickness(0, 2, 0, 6);
        sidebar.Children.Add(_freshness);
        sidebar.Children.Add(Button("CheckBuildInputs", RefreshBuildInputsAsync, _liveButtons));
        sidebar.Children.Add(Button("ChooseLocalSource", ChooseLocalSourceAsync, _idleButtons));
        sidebar.Children.Add(Button("ClearLocalSource", ClearLocalSourceAsync, _idleButtons));
        sidebar.Children.Add(Button("Fetch", async () => await _controller.FetchAsync(), _idleButtons));

        sidebar.Children.Add(SectionHeader("SectionCapture"));
        sidebar.Children.Add(Label("CaptureName"));
        _snapshotName.Padding = new Thickness(9, 8, 9, 8); _snapshotName.Margin = new Thickness(0, 0, 0, 5); sidebar.Children.Add(_snapshotName);
        sidebar.Children.Add(Button("Capture", () =>
        {
            var result = _controller.Capture(_snapshotName.Text.Trim());
            _lines.Enqueue(T("Captured") + " " + result.Name); RefreshSnapshots(); return Task.CompletedTask;
        }, _idleButtons));
        var scroll = new ScrollViewer { Content = sidebar, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        var card = Card(scroll); card.Padding = new Thickness(16, 14, 8, 14);
        return card;
    }

    private UIElement BuildWorkspace()
    {
        var workspace = new Grid();
        workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        workspace.RowDefinitions.Add(new RowDefinition());
        var metrics = new Grid { Margin = new Thickness(0, 0, 0, 12) };
        for (var index = 0; index < 3; index++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
        metrics.Children.Add(Metric("FPS", _fps, 0)); metrics.Children.Add(Metric("Memory", _memory, 1)); metrics.Children.Add(Metric("Scene", _scene, 2, _sceneNamespace));
        workspace.Children.Add(metrics);

        // Everything that acts on the running game sits next to its live readings and stays visible at the minimum window size.
        var actions = new WrapPanel();
        actions.Children.Add(Inline(Button("Restart", Restart, _liveButtons)));
        actions.Children.Add(Inline(Button("Jump", async () => await TrackCommand("navigate", SelectedNode().Id), _liveButtons)));
        actions.Children.Add(Inline(Button("PreviewCloud", async () =>
        {
            var id = await _controller.PreviewCloudAsync();
            _pending[id] = "";
        }, _liveButtons)));
        actions.Children.Add(Inline(Button("Stop", async () => await _controller.StopAsync(), _liveButtons)));
        actions.Children.Add(Inline(Button("ForceStop", async () =>
        {
            if (MessageBox.Show(T("ForceStopConfirm"), T("Error"), MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                await _controller.StopAsync(force: true);
        }, _liveButtons, ButtonKind.Danger)));
        var sessionHeading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
        sessionHeading.Children.Add(new TextBlock { Text = T("SectionSession"), Foreground = Brush("#7DCCCA"), FontSize = 12, FontWeight = FontWeights.SemiBold });
        _sessionHint.Text = T("SessionActionsIdle"); sessionHeading.Children.Add(_sessionHint);
        var sessionBar = new StackPanel();
        sessionBar.Children.Add(sessionHeading); sessionBar.Children.Add(actions);
        var sessionCard = Card(sessionBar); sessionCard.Padding = new Thickness(16, 10, 10, 8); sessionCard.Margin = new Thickness(0, 0, 0, 12);
        Grid.SetRow(sessionCard, 1); workspace.Children.Add(sessionCard);

        var tabs = new TabControl { Padding = new Thickness(12) };
        var runtimePage = new Grid();
        runtimePage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        runtimePage.RowDefinitions.Add(new RowDefinition());
        var summaryPanel = new Grid { Margin = new Thickness(4, 2, 4, 6) };
        summaryPanel.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        summaryPanel.ColumnDefinitions.Add(new ColumnDefinition());
        for (var index = 0; index < _summaryRows.Length; index++)
        {
            summaryPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_summaryLabels[index], index); summaryPanel.Children.Add(_summaryLabels[index]);
            Grid.SetRow(_summaryRows[index], index); Grid.SetColumn(_summaryRows[index], 1); summaryPanel.Children.Add(_summaryRows[index]);
        }
        _summaryLabels[0].Text = T("SummarySessionLabel"); _summaryLabels[1].Text = T("SummaryFreshnessLabel"); _summaryLabels[2].Text = T("SummaryModeLabel");
        var summaryScroll = new ScrollViewer
        {
            Content = summaryPanel, MaxHeight = 200,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        // Keep a readable raw-JSON area even when long identities wrap at the minimum window size.
        runtimePage.SizeChanged += (_, e) => summaryScroll.MaxHeight = Math.Clamp(e.NewSize.Height - 120, 64, 200);
        runtimePage.Children.Add(summaryScroll);
        Grid.SetRow(_data, 1); runtimePage.Children.Add(_data);
        tabs.Items.Add(Tab(T("RuntimeData"), runtimePage));
        tabs.Items.Add(Tab(T("Logs"), _log));
        var errorGrid = new Grid();
        errorGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(150), MinHeight = 56 });
        errorGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        errorGrid.RowDefinitions.Add(new RowDefinition { MinHeight = 80 });
        _errors.Foreground = Brush("#FFD2C2");
        errorGrid.Children.Add(_errors);
        Grid.SetRow(_errorSplitter, 1); errorGrid.Children.Add(_errorSplitter);
        Grid.SetRow(_errorDetail, 2); errorGrid.Children.Add(_errorDetail);
        _errorsEmpty.Text = T("ErrorsEmpty"); Grid.SetRowSpan(_errorsEmpty, 3); errorGrid.Children.Add(_errorsEmpty);
        var errorHeader = new StackPanel { Orientation = Orientation.Horizontal };
        errorHeader.Children.Add(new TextBlock { Text = T("Errors") });
        _errorBadge.Child = _errorCount; errorHeader.Children.Add(_errorBadge);
        var errorTab = Tab(errorHeader, errorGrid);
        // The visual header carries a count badge; assistive tools keep reading the stable page name.
        AutomationProperties.SetName(errorTab, T("Errors"));
        tabs.Items.Add(errorTab);
        ShowErrorCount();
        Grid.SetRow(tabs, 2); workspace.Children.Add(tabs);
        return workspace;
    }

    private async Task Launch()
    {
        var version = SelectedVersion();
        var node = SelectedNode();
        var snapshot = (_snapshots.SelectedItem as SnapshotChoice)?.Name;
        _freshness.Text = T("BuildInputsChecking");
        try { await _controller.LaunchAsync(version, node, _buildBefore.IsChecked == true, snapshot); }
        catch { _freshness.Text = T("BuildInputsNotChecked"); throw; }
        ShowLaunchIdentity(version);
    }

    private async Task Restart()
    {
        var oldSession = _controller.SessionDirectory;
        if (!await _controller.StopAsync()) return;
        if (oldSession is null) return;
        // Capture the completed profile before rebuilding. Its name is unique; no prior state is overwritten.
        var temporaryName = "restart_" + DateTime.UtcNow.ToString("yyyyMMdd_HHmmss_fff");
        _controller.Capture(temporaryName);
        var version = SelectedVersion();
        _freshness.Text = T("BuildInputsChecking");
        try { await _controller.LaunchAsync(version, SelectedNode(), _buildBefore.IsChecked == true, temporaryName); }
        catch { _freshness.Text = T("BuildInputsNotChecked"); throw; }
        ShowLaunchIdentity(version);
        RefreshSnapshots();
    }

    private void ShowLaunchIdentity(StudioVersion version)
    {
        _identity.Text = version.Title + "\n" + _controller.BuildDescription + "\n" + _controller.SourceDirectory;
        ShowBuildInputs(_controller.LastBuildInputStatus);
    }

    private async Task RefreshBuildInputsAsync()
    {
        _freshness.Text = T("BuildInputsChecking");
        ShowBuildInputs(await _controller.CheckLaunchedInputsAsync());
    }

    private void ShowBuildInputs(BuildInputStatus status)
    {
        var key = status switch
        {
            BuildInputStatus.Matching => "BuildInputsMatch",
            BuildInputStatus.Changed => "BuildInputsChanged",
            _ => "BuildInputsUnknown"
        };
        _freshness.Foreground = Brush(status == BuildInputStatus.Matching ? "#8DDED2" : "#E3BF78");
        _freshness.Text = T(key) + "\n" + string.Format(T("BuildInputsCheckedAt"), _controller.LastBuildInputCheckedAt.ToString("MM-dd HH:mm:ss"));
        _freshness.ToolTip = T("BuildInputsScope");
    }

    private async Task TrackCommand(string type, string? node = null)
    {
        var id = await _controller.SendCommandAsync(type, node);
        _pending[id] = "";
    }

    private async Task ChooseLocalSourceAsync()
    {
        var version = SelectedVersion();
        var dialog = new Microsoft.Win32.OpenFolderDialog { Title = T("ChooseLocalSourceDialog"), Multiselect = false };
        if (dialog.ShowDialog(this) != true) return;
        var source = await _controller.InspectLocalSourceAsync(dialog.FolderName);
        var confirmation = string.Format(T("ConfirmLocalSource"), version.Title, source.Directory, source.Branch, source.Commit);
        if (MessageBox.Show(this, confirmation, T("ConfirmLocalSourceTitle"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        await _controller.SetLocalSourceAsync(version, source.Directory);
        await RefreshSourcePreviewAsync(version);
    }

    private async Task ClearLocalSourceAsync()
    {
        var version = SelectedVersion();
        _controller.ClearLocalSource(version);
        await RefreshSourcePreviewAsync(version);
    }

    private async Task SelectVersionAsync()
    {
        if (_versions.SelectedItem is not StudioVersion version) return;
        _freshness.Text = T("BuildInputsNotChecked");
        try
        {
            _nodes.ItemsSource = version.Nodes;
            _nodes.SelectedIndex = 0;
            RefreshSnapshots();
            await RefreshSourcePreviewAsync(version);
        }
        catch (Exception error) { _identity.Text = T("SourcePreviewFailed") + "\n" + error.Message; }
    }

    private async Task RefreshSourcePreviewAsync(StudioVersion version)
    {
        var generation = ++_sourcePreviewGeneration;
        _identity.Text = T("SourceChecking");
        string description;
        try { description = await _controller.DescribeSourceAsync(version); }
        catch (Exception error) { description = T("SourcePreviewFailed") + "\n" + error.Message; }
        // A slower previous selection must not replace the current selection or a running session.
        if (generation == _sourcePreviewGeneration && ReferenceEquals(_versions.SelectedItem, version) && !_controller.IsRunning)
            _identity.Text = description;
    }

    private void RefreshSnapshots()
    {
        if (_versions.SelectedItem is not StudioVersion version) return;
        var choices = new List<SnapshotChoice> { new(null, T("FreshState")) };
        choices.AddRange(new SnapshotStore(_controller.DataRoot).List(version.Id, warning => _lines.Enqueue(T("SnapshotWarning") + " " + warning)).Select(s => new SnapshotChoice(s.Name, s.Name + " · " + s.CapturedAt.ToLocalTime().ToString("MM-dd HH:mm"))));
        _snapshots.ItemsSource = choices; _snapshots.SelectedIndex = 0;
    }

    private void Refresh()
    {
        // A failed or missing read must never retain the previous session's warning as current.
        _gameLogWarning.Visibility = Visibility.Collapsed;
        _gameLogWarning.Text = "";
        _gameLogWarning.ToolTip = null;
        try
        {
            var previousContext = new RuntimeControllerContext(_controller.SessionDirectory, _controller.ProcessId, false,
                _controller.ExitCode, _controller.ActiveVersion?.DevelopmentProtocol, _controller.ActiveVersion?.Id);
            ShowGameLogWarning(_gameLogMemory.BeforeRead(previousContext));
            _controller.UpdateExitCode();
            var running = _controller.IsRunning;
            foreach (var button in _idleButtons) button.IsEnabled = !_busy && !running;
            foreach (var button in _liveButtons) button.IsEnabled = !_busy && running;
            _versions.IsEnabled = !_busy && !running; _snapshots.IsEnabled = !_busy && !running;
            _nodes.IsEnabled = !_busy;
            var logFailures = _controller.SessionLogFailures;
            var details = new[] { logFailures?.StandardOutput, logFailures?.StandardError }
                .Where(failure => failure is not null).Select(failure => failure!.Path + " — " + failure.Message).ToArray();
            var failedStreams = new[] { logFailures?.StandardOutput is null ? null : T("LogStreamStdout"), logFailures?.StandardError is null ? null : T("LogStreamStderr") }
                .Where(stream => stream is not null);
            _sessionLogWarning.Visibility = details.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _sessionLogWarning.Text = details.Length == 0 ? "" : string.Format(T("SessionLogWarningSummary"), string.Join(" / ", failedStreams));
            _sessionLogWarning.ToolTip = details.Length == 0 ? null : string.Join("\n", details);
            var commandIssue = _controller.LastCommandLogIssue;
            _commandLogWarning.Visibility = commandIssue is null ? Visibility.Collapsed : Visibility.Visible;
            _commandLogWarning.Text = commandIssue is null ? "" : T("CommandLogIncomplete");
            _commandLogWarning.ToolTip = commandIssue is null ? null : commandIssue.Path + "\n" + commandIssue.Message;
            _sessionHint.Visibility = running ? Visibility.Collapsed : Visibility.Visible;
            ShowStatus();
            var batch = _lines.Drain(64);
            var display = new List<string>(batch.Lines.Count + 1);
            if (batch.DroppedCount > 0) display.Add(string.Format(T("UiLogDropped"), batch.DroppedCount));
            display.AddRange(batch.Lines);
            if (display.Count > 0) _log.AppendText(string.Join(Environment.NewLine, display) + Environment.NewLine);
            if (_log.Text.Length > 200_000) _log.Text = _log.Text[^150_000..];
            _log.ScrollToEnd();
            var session = _controller.SessionDirectory;
            if (session is null) { _gameLogMemory.Clear(); _data.Text = T("DataHint"); ApplyRuntimeSummary(null); return; }
            _session.Text = session; _session.ToolTip = session;
            if (_observedSession != session)
            {
                _observedSession = session; _logPosition = 0; _partialLine = ""; _lastState = "";
                _pending.Clear(); _seenErrors.Clear(); _errors.Items.Clear(); _errorDetail.Clear(); ShowErrorCount();
                ApplyRuntimeSummary(null);
            }
            JsonElement? state = null, metadata = null;
            try { state = StudioController.ReadSharedJson(Path.Combine(session, "state.json")); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { AddError(new(T("RefreshError"), error.ToString(), null, 0)); }
            try { metadata = StudioController.ReadSharedJson(Path.Combine(session, "session.json")); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException) { AddError(new(T("RefreshError"), error.ToString(), null, 0)); }
            var context = new RuntimeControllerContext(session, _controller.ProcessId, running,
                _controller.ExitCode, _controller.ActiveVersion?.DevelopmentProtocol, _controller.ActiveVersion?.Id);
            var gameLogFailure = _gameLogMemory.Observe(state, metadata, context, DateTimeOffset.UtcNow);
            ShowGameLogWarning(gameLogFailure);
            if (state is JsonElement value)
            {
                var formatted = JsonSerializer.Serialize(value, StudioManifest.JsonOptions);
                if (formatted != _lastState) { _data.Text = formatted; _lastState = formatted; }
            }
            else
            {
                _lastState = "";
                _data.Text = _controller.ActiveVersion?.DevelopmentProtocol == false ? T("NoProtocol") : T("WaitingData");
            }
            ApplyRuntimeSummary(state);
            ReadErrors(session);
            foreach (var id in _pending.Keys.ToArray())
            {
                var response = StudioController.ReadSharedJson(Path.Combine(session, "responses", id + ".json"));
                if (response is not JsonElement item) continue;
                var status = item.GetProperty("status").GetString() ?? "";
                if (_pending[id] == status) continue;
                _pending[id] = status;
                _lines.Enqueue(T("CommandResult") + " " + id + " " + status);
                if (status == "outcome-unknown") _lines.Enqueue(T("CloudPreviewOutcomeUnknown"));
                if (status is "complete" or "error" or "outcome-unknown") _pending.Remove(id);
                if (status == "error") AddError(new(T("CommandRejected"), item.ToString(), null, 0));
            }
        }
        catch (Exception error) { _lastState = ""; ApplyRuntimeSummary(null); AddError(new(T("RefreshError"), error.ToString(), null, 0)); }
    }

    private void ShowGameLogWarning(GameLogFailure? failure)
    {
        _gameLogWarning.Visibility = failure is null ? Visibility.Collapsed : Visibility.Visible;
        _gameLogWarning.Text = failure is null ? "" : T(failure.Freshness switch
        {
            GameLogFailureFreshness.Live => "GameLogFailureCurrent",
            GameLogFailureFreshness.LastSnapshot => "GameLogFailureSnapshot",
            _ => "GameLogFailureUnavailable"
        });
        _gameLogWarning.ToolTip = failure is null ? null : failure.Path + "\n" + failure.Error;
    }

    private void ApplyRuntimeSummary(JsonElement? state)
    {
        var context = new RuntimeControllerContext(_controller.SessionDirectory, _controller.ProcessId,
            _controller.IsRunning, _controller.ExitCode, _controller.ActiveVersion?.DevelopmentProtocol, _controller.ActiveVersion?.Id);
        var summary = RuntimeSummary.Project(state, context, DateTimeOffset.UtcNow);
        string Unknown(string? value) => value is null ? T("SummaryUnknown") : value.Length == 0 ? T("SummaryNone") : value;
        string Flag(bool? value) => T(value is true ? "SummaryYes" : value is false ? "SummaryNo" : "SummaryUnknown");
        string Short(string? value) => value is null ? T("SummaryUnknown")
            : value.Length <= 18 ? value : value[..7] + "…" + value[^8..];
        string RuntimeStatus(string? status) => status is "loading" or "running" or "stopping" or "crashed" or "exited" or "terminated" or "starting"
            ? T("Status_" + status) : T("SummaryUnknown");
        string process = context.IsRunning ? T("SummaryProcessRunning") : context.ExitCode is int exit
            ? string.Format(T("SummaryProcessExited"), exit) : T("SummaryProcessNotRunning");
        _summaryRows[0].Text = string.Format(T("SummarySession"), Unknown(context.VersionId),
            context.SessionDirectory is null ? T("SummaryUnknown") : Short(Path.GetFileName(context.SessionDirectory)),
            Short(summary.SessionId), context.ProcessId?.ToString() ?? T("SummaryUnknown"), process, RuntimeStatus(summary.RuntimeStatus),
            summary.ReportedProcessId?.ToString() ?? T("SummaryUnknown"));
        _summaryRows[0].ToolTip = context.SessionDirectory + "\n" + summary.SessionId;
        string freshness = summary.Availability != RuntimeSummaryAvailability.Available ? T("SummaryData_" + summary.Availability)
            : summary.ClockAhead ? T("SummaryClockAhead") : summary.Age is TimeSpan age
                ? string.Format(T("SummaryAge"), age.TotalSeconds.ToString("F1")) : T("SummaryUnknown");
        _summaryRows[1].Text = string.Format(T("SummaryFreshness"), freshness,
            summary.PublishedAtUtc?.ToString("yyyy-MM-dd HH:mm:ss 'UTC'") ?? T("SummaryUnknown"),
            summary.Availability == RuntimeSummaryAvailability.Available && summary.IsLastSnapshot ? T("SummaryLastSnapshot") : "",
            summary.HasFieldIssues || summary.HasInspectorError ? T("SummaryFieldWarning") : "");
        string mode = T(summary.RunKind is "normal" ? "SummaryNormalRun" : summary.RunKind is "developer" ? "SummaryDeveloperRun" : "SummaryUnknown");
        _summaryRows[2].Text = string.Format(T("SummaryMode"), mode,
            Flag(summary.ObservationEnabled), Flag(summary.ObservationPaused), Unknown(summary.BuildConfiguration),
            Flag(summary.IsFixture), Short(summary.SaveId));
        _summaryRows[2].ToolTip = summary.SaveId;
        _summaryLabels[3].Text = T(summary.IsLastSnapshot ? "SummaryLastOperationLabel" : "SummaryOperationLabel");
        _summaryLabels[4].Text = T(summary.IsLastSnapshot ? "SummaryLastEquipmentLabel" : "SummaryEquipmentLabel");
        _summaryRows[3].Text = string.Format(T("SummaryOperation"),
            Unknown(summary.InputMode), Unknown(summary.Overlay), Flag(summary.HasFocus), Flag(summary.WorldTimeFlow), Flag(summary.AwaitingInputRelease));
        string heldItem = summary.HeldItemKnown ? summary.HeldItemId ?? T("SummaryEmptySlot") : T("SummaryUnknown");
        string heldInstance = summary.HeldInstanceKnown ? summary.HeldInstanceId is null ? T("SummaryNoInstanceId") : Short(summary.HeldInstanceId) : T("SummaryUnknown");
        string gliderInstance = summary.FlightGliderInstanceKnown ? summary.FlightGliderInstanceId is null ? T("SummaryNoInstanceId") : Short(summary.FlightGliderInstanceId) : T("SummaryUnknown");
        string gliderRule = summary.FlightGliderSelection == "first-inventory-instance" ? T("SummaryFirstInventoryGlider") : T("SummaryUnknown");
        _summaryRows[4].Text = string.Format(T(summary.IsLastSnapshot ? "SummaryLastEquipment" : "SummaryEquipment"),
            summary.SelectedSlot is int slot ? (slot + 1).ToString() : T("SummaryUnknown"), heldItem, heldInstance, gliderInstance, gliderRule);
        _summaryRows[4].ToolTip = string.Format(T("SummaryEquipmentDetail"),
            summary.SelectedSlot?.ToString() ?? T("SummaryUnknown"), heldItem,
            summary.HeldInstanceKnown ? summary.HeldInstanceId ?? T("SummaryNoInstanceId") : T("SummaryUnknown"),
            summary.FlightGliderInstanceKnown ? summary.FlightGliderInstanceId ?? T("SummaryNoInstanceId") : T("SummaryUnknown"), gliderRule);
        _summaryRows[1].Foreground = summary.IsLastSnapshot || summary.Availability != RuntimeSummaryAvailability.Available || summary.ClockAhead
            ? Brush("#E3BF78") : Foreground;
        _fps.Text = summary.CanShowLiveMetrics && summary.Fps is double fps ? fps.ToString("F1") : "—";
        _memory.Text = summary.CanShowLiveMetrics && summary.ManagedMemoryBytes is double memory ? (memory / 1048576).ToString("F0") + " MB" : "—";
        var (sceneName, sceneNamespace) = StudioSceneName.Split(summary.CanShowLiveMetrics ? summary.Scene : null);
        _scene.Text = sceneName.Length == 0 ? "—" : sceneName;
        _scene.ToolTip = sceneName.Length == 0 ? null : summary.Scene;
        _sceneNamespace.Text = sceneNamespace ?? "";
        _sceneNamespace.Visibility = sceneNamespace is null ? Visibility.Collapsed : Visibility.Visible;
        ShowStatus(summary.RuntimeStatus, summary.CanShowLiveMetrics);
    }

    private void ReadErrors(string session)
    {
        var path = Path.Combine(session, "logs.jsonl");
        if (!File.Exists(path)) return;
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < _logPosition) { _logPosition = 0; _partialLine = ""; }
        stream.Seek(_logPosition, SeekOrigin.Begin);
        using var reader = new StreamReader(stream);
        var text = _partialLine + reader.ReadToEnd(); _logPosition = stream.Position;
        var lines = text.Split('\n'); _partialLine = lines[^1];
        foreach (var line in lines[..^1])
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            using var document = JsonDocument.Parse(line);
            var entry = document.RootElement;
            var level = entry.GetProperty("level").GetString();
            if (level is not ("error" or "fatal")) continue;
            var source = entry.TryGetProperty("source", out var data) && data.ValueKind == JsonValueKind.Object ? data : default;
            var file = source.ValueKind == JsonValueKind.Object ? source.GetProperty("file").GetString() : null;
            var row = source.ValueKind == JsonValueKind.Object ? source.GetProperty("line").GetInt32() : 0;
            var detail = entry.GetProperty("message").GetString() + Environment.NewLine;
            if (entry.TryGetProperty("exception", out var exception)) detail += exception.GetString();
            if (file is not null) detail += Environment.NewLine + file + ":" + row;
            AddError(new(entry.GetProperty("timestampUtc").GetString() + " · " + entry.GetProperty("category").GetString(), detail, file, row));
        }
    }

    private void AddError(ErrorEntry error)
    {
        if (!_seenErrors.Add(error.Detail)) return;
        _errors.Items.Add(error);
        if (_errors.Items.Count > 200) _errors.Items.RemoveAt(0);
        _errors.SelectedItem = error;
        _errors.ScrollIntoView(error);
        ShowErrorCount();
    }

    private void ShowErrorCount()
    {
        var count = _errors.Items.Count;
        var visible = count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _errorCount.Text = count.ToString();
        _errorBadge.Visibility = visible; _errors.Visibility = visible; _errorSplitter.Visibility = visible; _errorDetail.Visibility = visible;
        _errorsEmpty.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowStatus(string? runtimeStatus = null, bool liveMetrics = false)
    {
        var status = StudioStatusProjection.Resolve(_busy, _operationFailure.ResourceKey, _controller.IsRunning, _controller.ExitCode, runtimeStatus, liveMetrics);
        _status.Text = status.ExitCode is int code ? T(status.ResourceKey) + " " + code : T(status.ResourceKey);
        if (_statusTone == status.Tone) return;
        _statusTone = status.Tone;
        var tone = (Color)ColorConverter.ConvertFromString(status.Tone switch
        {
            StudioStatusTone.Working or StudioStatusTone.Attention => "#E3BF78",
            StudioStatusTone.Running => "#8DDED2",
            StudioStatusTone.Failure => "#FF9C85",
            _ => "#A8B8CE"
        });
        _statusDot.Fill = new SolidColorBrush(tone);
        _status.Foreground = new SolidColorBrush(tone);
        _statusPill.Background = new SolidColorBrush(Color.FromArgb(0x24, tone.R, tone.G, tone.B));
        _statusPill.BorderBrush = new SolidColorBrush(Color.FromArgb(0x70, tone.R, tone.G, tone.B));
    }

    private async Task Guard(Func<Task> action)
    {
        if (_busy) return;
        _operationFailure.Clear();
        _busy = true; Refresh();
        try { await action(); }
        catch (Exception error)
        {
            _operationFailure.Record(error);
            var title = T(error is CloudPreviewPreparationException ? "CloudPreviewNotSentDetail" : "OperationFailed");
            _lines.Enqueue(error.ToString()); AddError(new(title, error.ToString(), null, 0));
            ShowStatus();
        }
        finally { _busy = false; Refresh(); }
    }

    private StudioVersion SelectedVersion() => _versions.SelectedItem as StudioVersion ?? throw new InvalidOperationException(T("ChooseVersion"));
    private StudioNode SelectedNode() => _nodes.SelectedItem as StudioNode ?? throw new InvalidOperationException(T("ChooseNode"));
    private static string T(string key) => StudioText.Get(key);
    private static SolidColorBrush Brush(string color) => new((Color)ColorConverter.ConvertFromString(color));
    private static TextBox Viewer() => new()
    {
        IsReadOnly = true, AcceptsReturn = true, AcceptsTab = true, FontFamily = new FontFamily("Cascadia Mono, Consolas, Microsoft YaHei UI"),
        FontSize = 12, Background = Brush("#101A2B"), Foreground = Brush("#DAE5F5"), BorderThickness = new Thickness(0), Padding = new Thickness(10),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto
    };
    private static TextBlock Label(string key) => new() { Text = T(key), Foreground = Brush("#A8B8CE"), FontSize = 12, Margin = new Thickness(0, 9, 0, 5) };
    private static ComboBox StyleCombo(ComboBox combo) { combo.MinHeight = 36; return combo; }
    private static Border Card(UIElement child) => new() { Child = child, Background = Brush("#162133"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16) };
    private static UIElement SectionHeader(string key, bool first = false) => new Border
    {
        BorderBrush = Brush("#26374F"), BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0),
        Margin = new Thickness(0, first ? 0 : 16, 0, 0), Padding = new Thickness(0, first ? 0 : 13, 0, 0),
        Child = new TextBlock { Text = T(key), Foreground = Brush("#7DCCCA"), FontSize = 12, FontWeight = FontWeights.SemiBold }
    };
    private static UIElement WarningBanner(TextBlock text)
    {
        var banner = new Border
        {
            Child = text, Background = Brush("#3A2424"), BorderBrush = Brush("#FF9C85"), BorderThickness = new Thickness(3, 0, 0, 0),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 10, 0, 0)
        };
        // The refresh loop keeps toggling the text itself; the banner simply follows it.
        banner.SetBinding(VisibilityProperty, new Binding(nameof(Visibility)) { Source = text });
        return banner;
    }
    private static Grid Pair(Button left, Button right)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition());
        left.Margin = new Thickness(0, 3, 4, 3); right.Margin = new Thickness(4, 3, 0, 3);
        Grid.SetColumn(right, 1); row.Children.Add(left); row.Children.Add(right); return row;
    }
    private static Button Inline(Button button) { button.Margin = new Thickness(0, 3, 6, 3); return button; }
    private static TabItem Tab(object header, UIElement content) => new() { Header = header, Content = content, Padding = new Thickness(14, 11, 14, 11) };
    private static Border Metric(string title, TextBlock value, int column, TextBlock? detail = null)
    {
        var stack = new StackPanel();
        var heading = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
        var label = Label(title); label.Margin = new Thickness(0); DockPanel.SetDock(label, Dock.Left); heading.Children.Add(label);
        if (detail is not null) heading.Children.Add(detail);
        stack.Children.Add(heading);
        value.FontSize = 20; value.FontWeight = FontWeights.SemiBold; value.Text = "—"; value.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(value);
        var card = Card(stack); card.Padding = new Thickness(16, 10, 16, 11);
        card.Margin = new Thickness(column == 0 ? 0 : 6, 0, column == 2 ? 0 : 6, 0); Grid.SetColumn(card, column); return card;
    }
    private Button Button(string key, Func<Task> action, List<Button>? collection = null, ButtonKind kind = ButtonKind.Default)
    {
        var button = new Button
        {
            Content = T(key), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 3, 0, 3),
            Background = Brush(kind switch { ButtonKind.Primary => "#8DDED2", ButtonKind.Danger => "#3A2424", _ => "#26374F" }),
            Foreground = Brush(kind switch { ButtonKind.Primary => "#10252B", ButtonKind.Danger => "#FFB59F", _ => "#E5EDF8" }),
            BorderBrush = Brush(kind == ButtonKind.Danger ? "#8A4A3E" : "#00000000"),
            BorderThickness = new Thickness(kind == ButtonKind.Danger ? 1 : 0),
            FontWeight = kind == ButtonKind.Primary ? FontWeights.SemiBold : FontWeights.Normal,
            HorizontalContentAlignment = HorizontalAlignment.Center
        };
        button.Click += async (_, _) => await Guard(action); collection?.Add(button); return button;
    }
}
