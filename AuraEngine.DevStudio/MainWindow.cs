using AuraEngine.DevStudio.Core;
using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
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
    { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#E7EDF7"), Margin = new Thickness(0, 0, 0, 5) }).ToArray();
    private readonly TextBox _errorDetail = Viewer();
    private readonly ListBox _errors = new() { DisplayMemberPath = nameof(ErrorEntry.Title) };
    private readonly TextBlock _status = new();
    private readonly TextBlock _identity = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _freshness = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold };
    private readonly TextBlock _sessionLogWarning = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#FFB59F"), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
    private readonly TextBlock _gameLogWarning = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#FFB59F"), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
    private readonly TextBlock _commandLogWarning = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brush("#FFB59F"), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
    private readonly TextBlock _session = new();
    private readonly TextBlock _fps = new();
    private readonly TextBlock _memory = new();
    private readonly TextBlock _scene = new();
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
        var root = new Grid { Margin = new Thickness(24) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var header = new Grid { Margin = new Thickness(0, 0, 0, 20) };
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel();
        title.Children.Add(new TextBlock { Text = T("Brand"), Foreground = Brush("#7DCCCA"), FontWeight = FontWeights.SemiBold, FontSize = 11 });
        title.Children.Add(new TextBlock { Text = T("Heading"), FontSize = 25, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 3) });
        title.Children.Add(new TextBlock { Text = T("Subtitle"), Foreground = Brush("#93A4BD"), FontSize = 12 });
        header.Children.Add(title);
        _status.FontSize = 14; _status.Foreground = Brush("#E3BF78"); _status.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(_status, 1); header.Children.Add(_status);
        Grid.SetRow(_sessionLogWarning, 1); Grid.SetColumnSpan(_sessionLogWarning, 2);
        header.Children.Add(_sessionLogWarning);
        Grid.SetRow(_gameLogWarning, 2); Grid.SetColumnSpan(_gameLogWarning, 2);
        header.Children.Add(_gameLogWarning);
        Grid.SetRow(_commandLogWarning, 3); Grid.SetColumnSpan(_commandLogWarning, 2);
        header.Children.Add(_commandLogWarning); root.Children.Add(header);

        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(310) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetRow(body, 1); root.Children.Add(body);
        var sidebar = new StackPanel();
        sidebar.Children.Add(Label("Version")); sidebar.Children.Add(StyleCombo(_versions));
        _identity.TextWrapping = TextWrapping.Wrap; _identity.Foreground = Brush("#93A4BD"); _identity.FontSize = 11; _identity.Margin = new Thickness(0, 8, 0, 14);
        sidebar.Children.Add(_identity);
        _freshness.Text = T("BuildInputsNotChecked");
        _freshness.Foreground = Brush("#E3BF78");
        _freshness.Margin = new Thickness(0, 0, 0, 4);
        sidebar.Children.Add(_freshness);
        sidebar.Children.Add(Button("CheckBuildInputs", RefreshBuildInputsAsync, _liveButtons));
        sidebar.Children.Add(Button("ChooseLocalSource", ChooseLocalSourceAsync, _idleButtons));
        sidebar.Children.Add(Button("ClearLocalSource", ClearLocalSourceAsync, _idleButtons));
        sidebar.Children.Add(Label("Node")); sidebar.Children.Add(StyleCombo(_nodes));
        sidebar.Children.Add(Label("Snapshot")); sidebar.Children.Add(StyleCombo(_snapshots));
        _buildBefore.Margin = new Thickness(0, 15, 0, 10); _buildBefore.Foreground = Foreground; sidebar.Children.Add(_buildBefore);
        sidebar.Children.Add(Button("Launch", Launch, _idleButtons, primary: true));
        sidebar.Children.Add(Button("BuildOnly", async () => await _controller.BuildAsync(SelectedVersion()), _idleButtons));
        sidebar.Children.Add(Button("Restart", Restart, _liveButtons));
        sidebar.Children.Add(Button("PreviewCloud", async () =>
        {
            var id = await _controller.PreviewCloudAsync();
            _pending[id] = "";
        }, _liveButtons));
        sidebar.Children.Add(Button("Jump", async () => await TrackCommand("navigate", SelectedNode().Id), _liveButtons));
        sidebar.Children.Add(Button("Stop", async () => await _controller.StopAsync(), _liveButtons));
        sidebar.Children.Add(Button("ForceStop", async () =>
        {
            if (MessageBox.Show(T("ForceStopConfirm"), T("Error"), MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                await _controller.StopAsync(force: true);
        }, _liveButtons));
        sidebar.Children.Add(new Separator { Margin = new Thickness(0, 12, 0, 7), Background = Brush("#2C3C53") });
        sidebar.Children.Add(Label("CaptureName"));
        _snapshotName.Padding = new Thickness(9); _snapshotName.Margin = new Thickness(0, 3, 0, 6); sidebar.Children.Add(_snapshotName);
        sidebar.Children.Add(Button("Capture", () =>
        {
            var result = _controller.Capture(_snapshotName.Text.Trim());
            _lines.Enqueue(T("Captured") + " " + result.Name); RefreshSnapshots(); return Task.CompletedTask;
        }, _idleButtons));
        sidebar.Children.Add(Button("Fetch", async () => await _controller.FetchAsync(), _idleButtons));
        var sidebarScroll = new ScrollViewer { Content = sidebar, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        body.Children.Add(Card(sidebarScroll));

        var workspace = new Grid();
        workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        workspace.RowDefinitions.Add(new RowDefinition());
        var metrics = new Grid { Margin = new Thickness(0, 0, 0, 15) };
        for (var index = 0; index < 3; index++) metrics.ColumnDefinitions.Add(new ColumnDefinition());
        metrics.Children.Add(Metric("FPS", _fps, 0)); metrics.Children.Add(Metric("Memory", _memory, 1)); metrics.Children.Add(Metric("Scene", _scene, 2));
        workspace.Children.Add(metrics);
        var tabs = new TabControl { Background = Brush("#162133"), BorderBrush = Brush("#2B3C55"), Padding = new Thickness(10) };
        var runtimePage = new Grid();
        runtimePage.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        runtimePage.RowDefinitions.Add(new RowDefinition());
        var summaryPanel = new StackPanel { Margin = new Thickness(4, 2, 4, 10) };
        foreach (var row in _summaryRows) summaryPanel.Children.Add(row);
        // Keep a readable raw-JSON area even when long identities wrap at the minimum window size.
        runtimePage.Children.Add(new ScrollViewer
        {
            Content = summaryPanel, MaxHeight = 200,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        });
        Grid.SetRow(_data, 1); runtimePage.Children.Add(_data);
        tabs.Items.Add(new TabItem { Header = T("RuntimeData"), Content = runtimePage, Padding = new Thickness(14, 8, 14, 8) });
        tabs.Items.Add(new TabItem { Header = T("Logs"), Content = _log, Padding = new Thickness(14, 8, 14, 8) });
        var errorGrid = new Grid();
        errorGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(130) });
        errorGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(5) });
        errorGrid.RowDefinitions.Add(new RowDefinition());
        _errors.Background = Brush("#111B2B"); _errors.Foreground = Brush("#FFD2C2"); _errors.BorderThickness = new Thickness(0);
        errorGrid.Children.Add(_errors); Grid.SetRow(_errorDetail, 2); errorGrid.Children.Add(_errorDetail);
        tabs.Items.Add(new TabItem { Header = T("Errors"), Content = errorGrid, Padding = new Thickness(14, 8, 14, 8) });
        Grid.SetRow(tabs, 1); workspace.Children.Add(tabs); Grid.SetColumn(workspace, 2); body.Children.Add(workspace);

        var footer = new DockPanel { Margin = new Thickness(0, 13, 0, 0) };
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
            var failedStreams = new[] { logFailures?.StandardOutput is null ? null : "运行日志（stdout）", logFailures?.StandardError is null ? null : "错误日志（stderr）" }
                .Where(stream => stream is not null);
            _sessionLogWarning.Visibility = details.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            _sessionLogWarning.Text = details.Length == 0 ? "" : string.Format(T("SessionLogWarningSummary"), string.Join(" / ", failedStreams));
            _sessionLogWarning.ToolTip = details.Length == 0 ? null : string.Join("\n", details);
            var commandIssue = _controller.LastCommandLogIssue;
            _commandLogWarning.Visibility = commandIssue is null ? Visibility.Collapsed : Visibility.Visible;
            _commandLogWarning.Text = commandIssue is null ? "" : T("CommandLogIncomplete");
            _commandLogWarning.ToolTip = commandIssue is null ? null : commandIssue.Path + "\n" + commandIssue.Message;
            _status.Text = _busy ? T("Working") : _operationFailure.HasFailure ? T(_operationFailure.ResourceKey!) : running ? T("Running") : _controller.ExitCode is int exit ? T("Exited") + " " + exit : T("Idle");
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
                _pending.Clear(); _seenErrors.Clear(); _errors.Items.Clear(); _errorDetail.Clear();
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
        _summaryRows[3].Text = string.Format(T(summary.IsLastSnapshot ? "SummaryLastOperation" : "SummaryOperation"),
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
        _scene.Text = summary.CanShowLiveMetrics ? summary.Scene ?? "—" : "—";
        if (summary.CanShowLiveMetrics && !_busy && !_operationFailure.HasFailure && (summary.RuntimeStatus is "loading" or "running" or "stopping" or "starting"))
            _status.Text = RuntimeStatus(summary.RuntimeStatus);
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
            var title = error is CloudPreviewPreparationException ? "云海预览未发送 · 检查图片与目录" : T("OperationFailed");
            _lines.Enqueue(error.ToString()); AddError(new(title, error.ToString(), null, 0));
            _status.Text = T(_operationFailure.ResourceKey!);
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
    private static TextBlock Label(string key) => new() { Text = T(key), Foreground = Brush("#A8B8CE"), FontSize = 12, Margin = new Thickness(0, 8, 0, 7) };
    private static ComboBox StyleCombo(ComboBox combo) { combo.Padding = new Thickness(7); combo.MinHeight = 35; return combo; }
    private static Border Card(UIElement child) => new() { Child = child, Background = Brush("#162133"), CornerRadius = new CornerRadius(10), Padding = new Thickness(16) };
    private static Border Metric(string title, TextBlock value, int column)
    {
        var stack = new StackPanel(); stack.Children.Add(Label(title)); value.FontSize = 20; value.Text = "—"; value.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(value); var card = Card(stack); card.Margin = new Thickness(column == 0 ? 0 : 6, 0, column == 2 ? 0 : 6, 0); Grid.SetColumn(card, column); return card;
    }
    private Button Button(string key, Func<Task> action, List<Button>? collection = null, bool primary = false)
    {
        var button = new Button
        {
            Content = T(key), Padding = new Thickness(11, 8, 11, 8), Margin = new Thickness(0, 3, 0, 3),
            Background = Brush(primary ? "#8DDED2" : "#26374F"), Foreground = Brush(primary ? "#10252B" : "#E5EDF8"),
            BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Center
        };
        button.Click += async (_, _) => await Guard(action); collection?.Add(button); return button;
    }
}
