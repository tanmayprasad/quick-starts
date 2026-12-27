using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>
/// Adds or edits one button for the phone's key bar. A button runs one or more steps in a row; each step presses keys (recorded
/// from the keyboard, or chosen by hand), types text, or waits. It cannot be saved unless the PC can run every step.
/// </summary>
public partial class ShortcutDialog : Window
{
    public ShortcutDef? Result { get; private set; }

    /// <summary>True when the person chose Delete instead of Save.</summary>
    public bool Deleted { get; private set; }

    private readonly bool _show;
    private readonly List<ShortcutStep> _steps = [];
    private readonly KeyRecorder _recorder = new();
    private bool _loading, _recording;

    /// <param name="start">What a new button starts as: "record" (keys, recording at once), "text" or "steps" (two steps); empty is one keys step.</param>
    public ShortcutDialog(ShortcutDef? existing, string start = "")
    {
        _show = existing?.Show ?? true;
        InitializeComponent();
        Title = existing == null ? "Add shortcut" : "Edit shortcut";
        DeleteButton.Visibility = existing == null ? Visibility.Collapsed : Visibility.Visible;
        MaxHeight = SystemParameters.WorkArea.Height - 24;   // the body scrolls instead of the window outgrowing the screen
        SourceInitialized += (_, _) => MainWindow.DarkTitleBar(this);
        PreviewKeyDown += OnRecordKeyDown;
        PreviewKeyUp += OnRecordKeyUp;
        Closing += (_, _) => _recording = false;
        foreach (var key in ControlKeys.Names.Where(k => !ShortcutStore.IsModifier(k))) LastKey.Items.Add(key);
        if (existing != null)
        {
            NameBox.Text = existing.Label;
            _steps.AddRange(ShortcutStore.StepsOf(existing));
        }
        else if (start == "text") _steps.Add(new ShortcutStep(null, ""));
        else if (start == "steps") _steps.AddRange([new ShortcutStep([]), new ShortcutStep(null, null, 300)]);
        else _steps.Add(new ShortcutStep([]));
        WireDrag();
        Refill(0);
        if (existing == null && start == "record") Loaded += (_, _) => StartRecording();
    }

    // ---- the step list ----

    private void Refill(int select)
    {
        _loading = true;
        StepList.Items.Clear();
        for (var i = 0; i < _steps.Count; i++) StepList.Items.Add(StepText(i));
        _loading = false;
        StepList.SelectedIndex = Math.Clamp(select, 0, _steps.Count - 1);
        LoadEditor();
        Update();
    }

    private string StepText(int i)
    {
        var step = _steps[i];
        var what = step.Wait is { } ms ? $"Wait {ms / 1000.0:0.##} s"
            : step.Keys is { Count: > 0 } keys ? string.Join("+", keys)
            : step.Text != null && step.Keys == null ? (step.Text.Length > 0 ? $"Type: {step.Text}" : "Type: (text)")
            : "(choose a key)";
        return $"{i + 1}.  {what}";
    }

    private string Mode => ModeText.IsChecked == true ? "text" : ModeWait.IsChecked == true ? "wait" : "keys";

    private void ShowMode(string mode)
    {
        KeysPanel.Visibility = mode == "keys" ? Visibility.Visible : Visibility.Collapsed;
        TextPanel.Visibility = mode == "text" ? Visibility.Visible : Visibility.Collapsed;
        WaitPanel.Visibility = mode == "wait" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void LoadEditor()
    {
        StopRecording();
        if (StepList.SelectedIndex < 0) return;
        var step = _steps[StepList.SelectedIndex];
        _loading = true;
        var mode = step.Wait != null ? "wait" : step.Keys == null && step.Text != null ? "text" : "keys";
        ModeKeys.IsChecked = mode == "keys";
        ModeText.IsChecked = mode == "text";
        ModeWait.IsChecked = mode == "wait";
        ShowMode(mode);
        var keys = step.Keys ?? [];
        CtrlBox.IsChecked = keys.Contains("Ctrl");
        AltBox.IsChecked = keys.Contains("Alt");
        ShiftBox.IsChecked = keys.Contains("Shift");
        WinBox.IsChecked = keys.Contains("Win");
        // A lone modifier (Ctrl) has no key to press after it.
        LastKey.SelectedItem = keys.Count > 0 && !ShortcutStore.IsModifier(keys[^1]) ? keys[^1] : null;
        TextBox.Text = step.Text ?? "";
        WaitBox.Text = (step.Wait ?? 300).ToString();
        ShowRecorded(keys);
        _loading = false;
    }

    /// <summary>What the editor holds right now, as a step.</summary>
    private ShortcutStep EditorStep()
    {
        switch (Mode)
        {
            case "text": return new ShortcutStep(null, TextBox.Text);
            case "wait": return new ShortcutStep(null, null, int.TryParse(WaitBox.Text, out var ms) ? ms : 0);
        }
        var keys = new List<string>();
        if (CtrlBox.IsChecked == true) keys.Add("Ctrl");
        if (AltBox.IsChecked == true) keys.Add("Alt");
        if (ShiftBox.IsChecked == true) keys.Add("Shift");
        if (WinBox.IsChecked == true) keys.Add("Win");
        if (LastKey.SelectedItem is string last) keys.Add(last);
        return new ShortcutStep(keys);
    }

    private ShortcutDef Current
    {
        get
        {
            var name = NameBox.Text.Trim();
            // One keys step is the plain format, so older phones read it.
            if (_steps.Count == 1 && _steps[0].Keys != null) return new ShortcutDef(name, _steps[0].Keys!, _show);
            return new ShortcutDef(name, _steps.FirstOrDefault(s => s.Keys != null)?.Keys ?? [], _show, [.. _steps]);
        }
    }

    private void StoreEditor()
    {
        var i = StepList.SelectedIndex;
        if (i < 0) return;
        _steps[i] = EditorStep();
        _loading = true;
        StepList.Items[i] = StepText(i);
        StepList.SelectedIndex = i;
        _loading = false;
    }

    private void OnChanged(object sender, RoutedEventArgs e)
    {
        if (_loading || StepList == null) return;
        StoreEditor();
        if (Mode == "keys" && !_recording) ShowRecorded(_steps[StepList.SelectedIndex].Keys ?? []);
        Update();
    }

    private void OnMode(object sender, RoutedEventArgs e)
    {
        if (_loading || StepList == null) return;
        StopRecording();
        ShowMode(Mode);
        StoreEditor();
        Update();
    }

    private void OnStepSelected(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        LoadEditor();
        Update();
    }

    private void OnAddStep(object sender, RoutedEventArgs e)
    {
        if (_steps.Count >= ShortcutStore.MaxSteps) return;
        var menu = new ContextMenu { PlacementTarget = AddStep, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
        void Item(string header, ShortcutStep step)
        {
            var item = new MenuItem { Header = header };
            item.Click += (_, _) => { _steps.Add(step); Refill(_steps.Count - 1); };
            menu.Items.Add(item);
        }
        Item("Press keys", new ShortcutStep([]));
        Item("Type text", new ShortcutStep(null, ""));
        Item("Wait", new ShortcutStep(null, null, 300));
        menu.IsOpen = true;
    }

    private void OnRemoveStep(object sender, RoutedEventArgs e)
    {
        var i = StepList.SelectedIndex;
        if (i < 0 || _steps.Count < 2) return;
        _steps.RemoveAt(i);
        Refill(i);
    }

    private void Move(int by)
    {
        var i = StepList.SelectedIndex;
        var j = i + by;
        if (i < 0 || j < 0 || j >= _steps.Count) return;
        (_steps[i], _steps[j]) = (_steps[j], _steps[i]);
        Refill(j);
    }

    // ---- reordering by dragging: the dragged step swaps places with each one the mouse passes over ----

    private Point _pressed;
    private int _dragFrom = -1;

    private void WireDrag()
    {
        StepList.PreviewMouseLeftButtonDown += (_, e) =>
        {
            _pressed = e.GetPosition(StepList);
            _dragFrom = IndexAt(e.OriginalSource);
        };
        StepList.PreviewMouseMove += (_, e) =>
        {
            if (_dragFrom < 0 || e.LeftButton != MouseButtonState.Pressed) { _dragFrom = -1; return; }
            var now = e.GetPosition(StepList);
            if (Math.Abs(now.Y - _pressed.Y) < 6 && Math.Abs(now.X - _pressed.X) < 6) return;
            var over = IndexAt(e.OriginalSource);
            if (over < 0 || over == _dragFrom) return;
            var step = _steps[_dragFrom];
            _steps.RemoveAt(_dragFrom);
            _steps.Insert(over, step);
            _dragFrom = over;
            Refill(over);
            Mouse.OverrideCursor = Cursors.SizeAll;
        };
        StepList.PreviewMouseLeftButtonUp += (_, _) => { _dragFrom = -1; Mouse.OverrideCursor = null; };
        StepList.LostMouseCapture += (_, _) => { Mouse.OverrideCursor = null; };
        StepList.PreviewKeyDown += (_, e) =>
        {
            if ((Keyboard.Modifiers & ModifierKeys.Alt) == 0) return;
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (key is Key.Up or Key.Down) { Move(key == Key.Up ? -1 : 1); e.Handled = true; }
        };
    }

    /// <summary>The index of the list row under the mouse, or -1.</summary>
    private int IndexAt(object source)
    {
        for (var d = source as DependencyObject; d != null; d = System.Windows.Media.VisualTreeHelper.GetParent(d))
            if (d is ListBoxItem item) return StepList.ItemContainerGenerator.IndexFromContainer(item);
        return -1;
    }

    // ---- recording ----

    private void OnRecord(object sender, RoutedEventArgs e)
    {
        if (_recording) StopRecording(); else StartRecording();
    }

    private void StartRecording()
    {
        if (Mode != "keys") return;
        _recorder.Reset();
        _recording = true;
        RecordButton.Content = "Stop";
        RecordBox.BorderBrush = (System.Windows.Media.Brush)FindResource("Danger");
        RecordStatus.Text = "Press the keys now… let go to finish";
        Keyboard.Focus(RecordBox);
    }

    private void StopRecording()
    {
        if (!_recording) return;
        _recording = false;
        RecordButton.Content = "Record";
        RecordBox.BorderBrush = (System.Windows.Media.Brush)FindResource("Line");
        ShowRecorded(StepList.SelectedIndex >= 0 ? _steps[StepList.SelectedIndex].Keys ?? [] : []);
    }

    private void ShowRecorded(IReadOnlyList<string> keys) =>
        RecordStatus.Text = keys.Count > 0 ? "Recorded: " + string.Join(" + ", keys) : "Nothing recorded yet";

    private static Key Real(KeyEventArgs e) => e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;

    private void OnRecordKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;   // the keys belong to the recording, not to the dialog
        if (KeyNames.From(Real(e)) is { } name) _recorder.Feed(name, true);
    }

    private void OnRecordKeyUp(object sender, KeyEventArgs e)
    {
        if (!_recording) return;
        e.Handled = true;
        if (KeyNames.From(Real(e)) is not { } name || !_recorder.Feed(name, false) || _recorder.Result is not { } keys) return;
        var i = StepList.SelectedIndex;
        _recording = false;
        RecordButton.Content = "Record";
        RecordBox.BorderBrush = (System.Windows.Media.Brush)FindResource("Line");
        if (i >= 0) { _steps[i] = new ShortcutStep(keys); Refill(i); }
    }

    // ---- preview and save ----

    private void Update()
    {
        if (Preview == null) return;
        var current = Current;
        var problem = ShortcutStore.Problem(current);
        Preview.Text = problem ?? "Does this: " + ShortcutStore.Describe(current);
        SaveButton.IsEnabled = problem == null;
        var i = StepList.SelectedIndex;
        AddStep.IsEnabled = _steps.Count < ShortcutStore.MaxSteps;
        RemoveStep.IsEnabled = _steps.Count > 1 && i >= 0;
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        Deleted = true;
        DialogResult = true;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (ShortcutStore.Problem(Current) != null) return;
        Result = Current;
        DialogResult = true;
    }
}
