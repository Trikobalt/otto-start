using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using OttoStart.ViewModels;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// The panel window. View only: <see cref="PanelController"/> decides when it shows, hides and where it goes.
/// It is created once and never closed while the app runs (Alt+F4 hides it like Esc).
/// <para>Keyboard (step 13; rules in <see cref="PanelNavigator"/> and <see cref="EscapeOrder"/>):</para>
/// <list type="bullet">
/// <item>Arrows, Home/End and Tab/Shift+Tab are handled here, before any control: the window builds the current
/// <see cref="NavLayout"/>, finds the focused position, and applies the navigator's outcome (focus an element, or
/// expand/collapse an All folder). Arrows in the search field only act on Down (Left/Right/Home/End stay caret keys).</item>
/// <item>Typing goes to the search field: printable text (and Backspace) while focus is elsewhere moves focus to the
/// search field and edits it there.</item>
/// <item>Mouse clicks never move keyboard focus to a button (tile, row, header button, power button): the focus change is
/// cancelled and focus goes (back) to the search field. So a click keeps typing in the search field, and a keyboard focus
/// outline is never left behind by the mouse. Assistive tools (UI Automation SetFocus) can still focus anything.</item>
/// <item>Enter and Space on a focused button press it (WPF Button); the Menu key / Shift+F10 open the focused item's
/// right-click menu.</item>
/// </list>
/// </summary>
public partial class PanelWindow : Window
{
    private readonly RightReleaseSwallow _rightRelease = new();
    private readonly DispatcherTimer _autoScroll;

    public PanelWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => AddExtendedStyle(WsExToolWindow);
        // Every new query starts at the top of its results; typing hides the search field's navigation outline.
        SearchBox.TextChanged += (_, _) =>
        {
            SearchScroller.ScrollToVerticalOffset(0);
            FocusRing.SetIsShown(SearchBox, false);
        };
        // The menu strip (one beside All, one beside the search results). A click never focuses a strip button, so focus on
        // it at click time means Enter or Space.
        foreach (var strip in new[] { BrowseStrip, SearchStrip })
        {
            strip.Power.Click += (_, _) => PowerClicked?.Invoke(strip.Power.IsKeyboardFocused);
            strip.Settings.Click += (_, _) => SettingsRequested?.Invoke();
            strip.StartMenu.Click += (_, _) => WindowsStartRequested?.Invoke();
        }

        // Sticky buttons and the search view's strip height follow the scrollers and every layout pass.
        LayoutUpdated += (_, _) => UpdateStrips();
        SearchScroller.SizeChanged += (_, _) => FitSearchBlock();

        // Automatic row reduction: re-run when its inputs change while the menu is open (PinnedViewModel / NewlyInstalled).
        DataContextChanged += (_, e) => WatchForRowInputs(e.NewValue as PanelViewModel);

        // The open folder's Close button removes itself: pressed from the keyboard, focus goes to the folder's tile.
        PinnedSection.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler(OnPinnedClick));

        // Dragging in Pinned (step 12): DoDragDrop's modal loop still runs dispatcher timers, so the body auto-scrolls
        // while the cursor rests near its top or bottom edge.
        _autoScroll = new DispatcherTimer(DispatcherPriority.Input) { Interval = AutoScroll.Interval };
        _autoScroll.Tick += (_, _) => AutoScrollTick();
        PinnedSection.DragStarting += () =>
        {
            IsDragging = true;
            _autoScroll.Start();
            DragStarted?.Invoke();
        };
        PinnedSection.DragEnded += () =>
        {
            _autoScroll.Stop();
            IsDragging = false;
            DragEnded?.Invoke();
            // Row reduction was held back while dragging.
            ScheduleFitPinnedRows();
        };
    }

    /// <summary>A drag in Pinned is running (DoDragDrop's modal loop): Esc only cancels the drag.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>A drag in Pinned started (the controller closes any popup).</summary>
    public event Action? DragStarted;

    /// <summary>The drag in Pinned is over.</summary>
    public event Action? DragEnded;

    /// <summary>Esc in the panel (the controller applies <see cref="EscapeOrder"/>).</summary>
    public event Action? EscapePressed;

    /// <summary>
    /// The right-click menu was asked for on an app surface or a pinned folder tile: the target view model (an
    /// <see cref="AppItemViewModel"/> or a <see cref="PinnedFolderViewModel"/>), its element, and whether it came from the
    /// keyboard (Menu key or Shift+F10) rather than a right-click.
    /// </summary>
    public event Action<object, UIElement, bool>? ItemMenuRequested;

    /// <summary>The strip's Power button was pressed; true when by the keyboard (Enter or Space on the focused button).</summary>
    public event Action<bool>? PowerClicked;

    /// <summary>The strip's Settings button was pressed.</summary>
    public event Action? SettingsRequested;

    /// <summary>The strip's "Windows Start menu" button was pressed.</summary>
    public event Action? WindowsStartRequested;

    /// <summary>The strip beside what the body shows now (the results while searching, else the All list).</summary>
    private MenuStripView ActiveStrip => ViewModel?.IsSearch == true ? SearchStrip : BrowseStrip;

    /// <summary>The visible strip's Power button (the power menu's anchor).</summary>
    public NavButton PowerButton => ActiveStrip.Power;

    /// <summary>The power menu opened or closed: both strips' Power buttons show it.</summary>
    public void SetPowerOpen(bool open)
    {
        BrowseStrip.SetPowerOpen(open);
        SearchStrip.SetPowerOpen(open);
    }

    /// <summary>
    /// Set by the controller: closes an open popup and returns true, or returns false if none was open. A mouse press
    /// anywhere in the panel while a popup is open only closes the popup (the press does nothing else).
    /// </summary>
    public Func<bool>? DismissPopup { get; set; }

    /// <summary>Set by the controller: whether a popup is open (the body doesn't scroll under it).</summary>
    public Func<bool>? IsPopupOpen { get; set; }

    /// <summary>Alt+F4 or another close request: treated as a request to hide.</summary>
    public event Action? CloseRequested;

    /// <summary>Set when the app exits, so the window may really close.</summary>
    public bool AllowClose { get; set; }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    private PanelViewModel? ViewModel => DataContext as PanelViewModel;

    /// <summary>Sets the owner window before the handle exists (the shadow window, so the panel stays above it).</summary>
    public void SetOwner(IntPtr owner) => new WindowInteropHelper(this).Owner = owner;

    /// <summary>Puts keyboard focus into the search field (the field gets focus as soon as the menu opens).</summary>
    public bool FocusSearch()
    {
        FocusRing.SetIsShown(SearchBox, false);
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
        SearchBox.CaretIndex = SearchBox.Text.Length;
        return SearchBox.IsKeyboardFocused;
    }

    /// <summary>The panel hides: forget a pending right-release swallow (that release may never reach the panel).</summary>
    public void ResetPointerState() => _rightRelease.Reset();

    /// <summary>Types <paramref name="text"/> into the search field at the caret (text typed while focus was elsewhere).</summary>
    public void TypeIntoSearch(string text)
    {
        FocusSearchKeepCaret();
        SearchBox.SelectedText = text;
        SearchBox.Select(SearchBox.SelectionStart + text.Length, 0);
    }

    private void FocusSearchKeepCaret()
    {
        FocusRing.SetIsShown(SearchBox, false);
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
    }

    /// <summary>
    /// Sticky buttons (handoff §5, <see cref="StickyStack"/>): each strip's button stack rises to the bottom of the visible
    /// area while any of its section is on screen. Cheap, runs on every layout pass, and writes only when the value changed.
    /// </summary>
    internal void UpdateStrips()
    {
        Stick(BodyScroller, BrowseStrip);
        Stick(SearchScroller, SearchStrip);

        static void Stick(ScrollViewer scroller, MenuStripView strip)
        {
            if (scroller.Visibility != Visibility.Visible || scroller.ViewportHeight <= 0)
                return;
            var top = strip.TransformToAncestor(scroller).Transform(new System.Windows.Point(0, 0)).Y + scroller.VerticalOffset;
            strip.SetStackOffset(StickyStack.Offset(top, strip.ActualHeight, MenuStripView.StackHeight,
                scroller.VerticalOffset + scroller.ViewportHeight));
        }
    }

    /// <summary>The search view's strip is as tall as the viewport, so its buttons sit at the bottom-left.</summary>
    internal void FitSearchBlock()
    {
        var min = Math.Max(0, SearchScroller.ViewportHeight - SearchBlock.Margin.Top - SearchBlock.Margin.Bottom);
        if (Math.Abs(SearchBlock.MinHeight - min) > 0.01)
            SearchBlock.MinHeight = min;
    }

    private PanelViewModel? _watched;
    private PropertyChangedEventHandler? _onPanelChanged;
    private bool _fitScheduled;

    private void WatchForRowInputs(PanelViewModel? panel)
    {
        if (_watched is not null)
        {
            _watched.PropertyChanged -= _onPanelChanged!;
            _watched.Pinned.PropertyChanged -= OnRowInputChanged;
            _watched.NewlyInstalled.PropertyChanged -= OnRowInputChanged;
        }

        _watched = panel;
        if (panel is null)
            return;
        _onPanelChanged = (_, e) =>
        {
            // Back from the search view: the browse view may have changed meanwhile (it could not be measured hidden).
            if (e.PropertyName == nameof(PanelViewModel.IsSearch) && !panel.IsSearch)
                ScheduleFitPinnedRows();
        };
        panel.PropertyChanged += _onPanelChanged;
        panel.Pinned.PropertyChanged += OnRowInputChanged;
        panel.NewlyInstalled.PropertyChanged += OnRowInputChanged;
    }

    private void OnRowInputChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The pins (count), Newly installed appearing or disappearing: the rows that fit may change.
        if (e.PropertyName is nameof(PinnedViewModel.Entries) or nameof(NewlyInstalledViewModel.HasItems))
            ScheduleFitPinnedRows();
    }

    /// <summary>Re-runs <see cref="FitPinnedRows"/> once after the current changes have settled (coalesced).</summary>
    private void ScheduleFitPinnedRows()
    {
        if (_fitScheduled || !IsVisible)
            return;
        _fitScheduled = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            _fitScheduled = false;
            FitPinnedRows();
        });
    }

    /// <summary>
    /// Automatic Pinned row reduction (handoff §6, <see cref="RowReduction"/>): shows the most rows from the setting down to
    /// 1 for which the whole button stack is visible at scroll 0, measured on the real layout (font metrics, DPI): it lays
    /// out at each row count and asks where the All block starts. Called when the menu opens, after a DPI or monitor change,
    /// and when the pins or Newly installed change while open. Not while dragging, expanded ("Show all" is the user's
    /// choice), with a pinned folder open (its panel pushes the buttons down) or while the search view hides the browse view.
    /// </summary>
    public void FitPinnedRows()
    {
        if (IsVisible)
            FitPinnedRows(BodyScroller.UpdateLayout);
    }

    /// <summary><see cref="FitPinnedRows()"/> with the layout pass as a parameter (tests lay out a window that is never shown).</summary>
    internal void FitPinnedRows(Action layout)
    {
        if (ViewModel is not { } panel || BodyScroller.Visibility != Visibility.Visible)
            return;
        var pinned = panel.Pinned;
        if (IsDragging || pinned.IsDragging || pinned.ShowAll || pinned.OpenFolder is not null)
            return;

        // Rows beyond what the pins fill don't change the layout: measure each distinct layout once.
        var needed = Math.Max(1, Math.Min(pinned.RowsMax, (pinned.Entries.Count + pinned.Columns - 1) / pinned.Columns));
        var measured = new Dictionary<int, double>();
        pinned.SetVisibleRows(pinned.RowsMax);
        layout();
        var viewport = BodyScroller.ViewportHeight;
        if (viewport <= 0)
            return;
        var rows = RowReduction.Choose(pinned.RowsMax, viewport, r =>
        {
            var layoutRows = Math.Min(r, needed);
            if (!measured.TryGetValue(layoutRows, out var top))
            {
                pinned.SetVisibleRows(layoutRows);
                layout();
                top = BrowseStrip.TransformToAncestor(BodyScroller).Transform(new System.Windows.Point(0, 0)).Y + BodyScroller.VerticalOffset;
                measured[layoutRows] = top;
            }

            return top;
        });
        pinned.SetVisibleRows(rows);
        layout();
        UpdateStrips();
    }

    /// <summary>The menu closed: the next open starts at the top of the browse view (the All list keeps its folders open).</summary>
    public void ScrollBodyToTop() => BodyScroller.ScrollToVerticalOffset(0);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            // During a drag, Esc cancels the drag (DoDragDrop sees it) and must not also close the menu.
            if (!IsDragging)
                EscapePressed?.Invoke();
        }
        else if (IsContextMenuKey(e))
        {
            // The focused item's menu. In the search field the key is left to the field (its Cut/Copy/Paste menu).
            if (FindMenuTarget(Keyboard.FocusedElement as DependencyObject) is var (target, element))
            {
                e.Handled = true;
                ItemMenuRequested?.Invoke(target, element, true);
            }
        }
        else if (!IsDragging && ToNavKey(e) is { } key)
        {
            e.Handled = Navigate(key);
        }
        else if (e.Key == Key.Back && Keyboard.Modifiers == ModifierKeys.None && !SearchBox.IsKeyboardFocusWithin)
        {
            // Backspace on an item edits the search like any other typing.
            e.Handled = true;
            FocusSearchKeepCaret();
            EditingCommands.Backspace.Execute(null, SearchBox);
        }
    }

    /// <summary>Typing goes into search: printable text while focus is elsewhere moves focus to the search field with it.</summary>
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if (e.Handled || !ShouldRouteToSearch(e.Text, SearchBox.IsKeyboardFocusWithin, Keyboard.FocusedElement is ButtonBase))
            return;
        e.Handled = true;
        TypeIntoSearch(e.Text);
    }

    /// <summary>
    /// Whether typed <paramref name="text"/> goes to the search field: printable text while the field doesn't have focus.
    /// A space typed on a focused button is that button's press (Enter/Space activate), not text.
    /// </summary>
    internal static bool ShouldRouteToSearch(string? text, bool searchFocused, bool buttonFocused) =>
        !searchFocused && !string.IsNullOrEmpty(text) && text.Any(c => !char.IsControl(c)) && !(buttonFocused && text == " ");

    /// <summary>A mouse press never moves keyboard focus to a button (see the class comment).</summary>
    protected override void OnPreviewGotKeyboardFocus(KeyboardFocusChangedEventArgs e)
    {
        base.OnPreviewGotKeyboardFocus(e);
        if (!e.Handled && e.NewFocus is ButtonBase && AnyMouseButtonPressed())
            e.Handled = true;
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        // The "Folder created" hint goes on the next press (step 12).
        ViewModel?.Pinned.DismissFolderHint();
        var closedPopup = DismissPopup?.Invoke() == true;
        _rightRelease.OnPress(closedPopup, e.ChangedButton == MouseButton.Right);
        // Using the mouse ends keyboard navigation: focus goes back to the search field (a press on the field places its
        // caret itself).
        if (!IsWithin(e.OriginalSource as DependencyObject, SearchBox))
            FocusSearchKeepCaret();
        if (closedPopup)
            e.Handled = true;
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (IsPopupOpen?.Invoke() == true)
            e.Handled = true;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (_rightRelease.OnRightRelease())
        {
            // The press closed a popup; its release opens nothing.
            e.Handled = true;
            return;
        }

        if (!e.Handled && FindMenuTarget(e.OriginalSource as DependencyObject) is var (target, element))
        {
            e.Handled = true;
            ItemMenuRequested?.Invoke(target, element, false);
        }
    }

    /// <summary>
    /// Close on the open folder, pressed from the keyboard (a click never focuses it): once the folder panel is gone, focus
    /// the folder's tile (<see cref="PanelNavigator.AfterFolderClosed"/>), with its outline, so Tab continues from there.
    /// Click is raised before the button's command runs, so the folder is still open here.
    /// </summary>
    private void OnPinnedClick(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is not Button { Name: "CloseFolder", IsKeyboardFocused: true, DataContext: PinnedFolderViewModel folder })
            return;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            if (ViewModel is not { } panel || !IsVisible)
                return;
            var layout = NavLayout.From(panel);
            FocusPosition(layout, PanelNavigator.AfterFolderClosed(layout, folder));
        });
    }

    /// <summary>Applies <see cref="PanelNavigator"/> for a key; returns whether the key was used.</summary>
    private bool Navigate(NavKey key)
    {
        if (ViewModel is not { } panel)
            return false;
        var layout = NavLayout.From(panel);
        var from = FocusedPosition(layout);
        // In the search field Left/Right/Home/End move the caret.
        if (from.Zone == NavZone.Search && key is NavKey.Left or NavKey.Right or NavKey.Home or NavKey.End)
            return false;
        var outcome = PanelNavigator.Move(layout, from, key);
        switch (outcome.Kind)
        {
            case NavActionKind.Focus:
                return FocusPosition(layout, outcome.Target) || key is NavKey.Tab or NavKey.ShiftTab;
            case NavActionKind.Expand:
            case NavActionKind.Collapse:
                if (layout.ItemAt(outcome.Target) is AllFolderViewModel folder)
                    panel.All.ToggleFolder(folder);
                return true;
            default:
                // Arrows on an item that lead nowhere are used up, so the body doesn't scroll instead; Tab never leaves.
                return from.Zone != NavZone.Search || key is NavKey.Tab or NavKey.ShiftTab;
        }
    }

    /// <summary>Where keyboard focus is, in the layout's terms (the search field if nothing in the panel has it).</summary>
    private NavPosition FocusedPosition(NavLayout layout)
    {
        var focused = Keyboard.FocusedElement as DependencyObject;
        if (focused is null || IsWithin(focused, SearchBox))
            return NavPosition.Search;
        foreach (var zone in PanelNavigator.StripZones)
        {
            if (ReferenceEquals(focused, StripButton(zone)))
                return new NavPosition(zone, 0);
        }

        if (ReferenceEquals(focused, PinnedSection.ShowAllButton))
            return new NavPosition(NavZone.ShowAll, 0);
        if (ReferenceEquals(focused, AllSection.ToggleAllButton))
            return new NavPosition(NavZone.ExpandAll, 0);
        if (focused is Button { Name: "CloseFolder" })
            return new NavPosition(NavZone.FolderClose, 0);
        if (FindNavButton(focused)?.DataContext is { } item && layout.PositionOf(item) is { } position)
            return position;
        return NavPosition.Search;
    }

    /// <summary>Moves keyboard focus to a position's element and scrolls it (with its outline) into view.</summary>
    private bool FocusPosition(NavLayout layout, NavPosition position)
    {
        if (position.Zone == NavZone.Search)
        {
            FocusSearchKeepCaret();
            FocusRing.SetIsShown(SearchBox, true);
            return true;
        }

        if (ElementAt(layout, position) is not { } element || !element.Focus())
            return false;
        // The outline is 4 px outside the element: keep it inside the viewport too.
        element.BringIntoView(new System.Windows.Rect(-6, -6, element.ActualWidth + 12, element.ActualHeight + 12));
        return true;
    }

    /// <summary>A strip button of the visible strip.</summary>
    private NavButton? StripButton(NavZone zone) => zone switch
    {
        NavZone.StripSettings => ActiveStrip.Settings,
        NavZone.StripStart => ActiveStrip.StartMenu,
        NavZone.Power => ActiveStrip.Power,
        _ => null,
    };

    private FrameworkElement? ElementAt(NavLayout layout, NavPosition position)
    {
        switch (position.Zone)
        {
            case NavZone.StripSettings:
            case NavZone.StripStart:
            case NavZone.Power:
                return StripButton(position.Zone);
            case NavZone.ShowAll:
                return PinnedSection.ShowAllButton;
            case NavZone.FolderClose:
                return PinnedSection.CloseFolderButton;
            case NavZone.ExpandAll:
                return AllSection.ToggleAllButton;
        }

        FrameworkElement? root = position.Zone switch
        {
            NavZone.Pinned => PinnedSection.GridRoot,
            NavZone.Folder => PinnedSection.FolderRoot,
            NavZone.NewlyInstalled => NewSection.ItemsRoot,
            NavZone.All => AllSection.ItemsRoot,
            NavZone.Results => SearchSection.ItemsRoot,
            _ => null,
        };
        if (root is null || layout.ItemAt(position) is not { } item)
            return null;
        // Rows created by this very key (a just-expanded folder) need a layout pass before they can be found.
        root.UpdateLayout();
        return Descendants(root).OfType<NavButton>().FirstOrDefault(b => ReferenceEquals(b.DataContext, item));
    }

    private static NavKey? ToNavKey(KeyEventArgs e)
    {
        var modifiers = Keyboard.Modifiers;
        if (e.Key == Key.Tab)
        {
            return modifiers switch
            {
                ModifierKeys.None => NavKey.Tab,
                ModifierKeys.Shift => NavKey.ShiftTab,
                _ => null,
            };
        }

        if (modifiers != ModifierKeys.None)
            return null;
        return e.Key switch
        {
            Key.Up => NavKey.Up,
            Key.Down => NavKey.Down,
            Key.Left => NavKey.Left,
            Key.Right => NavKey.Right,
            Key.Home => NavKey.Home,
            Key.End => NavKey.End,
            _ => null,
        };
    }

    private static bool AnyMouseButtonPressed() =>
        Mouse.LeftButton == MouseButtonState.Pressed || Mouse.RightButton == MouseButtonState.Pressed ||
        Mouse.MiddleButton == MouseButtonState.Pressed;

    /// <summary>One auto-scroll step for the cursor's position over the body (<see cref="AutoScroll"/>).</summary>
    private void AutoScrollTick()
    {
        if (!IsDragging || !BodyScroller.IsVisible || !GetCursorPos(out var cursor))
            return;
        var at = BodyScroller.PointFromScreen(new System.Windows.Point(cursor.X, cursor.Y));
        var step = AutoScroll.Step(at, BodyScroller.ActualWidth, BodyScroller.ViewportHeight);
        if (step == 0)
            return;
        var before = BodyScroller.VerticalOffset;
        BodyScroller.ScrollToVerticalOffset(before + step);
        BodyScroller.UpdateLayout();
        if (BodyScroller.VerticalOffset != before)
            PinnedSection.RefreshDropTarget();
    }

    /// <summary>The Menu key or Shift+F10 (F10 arrives as a system key).</summary>
    private static bool IsContextMenuKey(KeyEventArgs e) =>
        e.Key == Key.Apps ||
        ((e.Key == Key.F10 || (e.Key == Key.System && e.SystemKey == Key.F10)) && Keyboard.Modifiers == ModifierKeys.Shift);

    /// <summary>The app surface or pinned folder tile (a Button with that DataContext) at or above an element.</summary>
    private static (object Target, UIElement Element)? FindMenuTarget(DependencyObject? element)
    {
        while (element is not null and not Window)
        {
            if (element is Button { DataContext: AppItemViewModel or PinnedFolderViewModel } button)
                return (button.DataContext, button);
            element = ParentOf(element);
        }

        return null;
    }

    private static NavButton? FindNavButton(DependencyObject? element)
    {
        while (element is not null and not Window)
        {
            if (element is NavButton button)
                return button;
            element = ParentOf(element);
        }

        return null;
    }

    private static bool IsWithin(DependencyObject? element, DependencyObject ancestor)
    {
        while (element is not null)
        {
            if (ReferenceEquals(element, ancestor))
                return true;
            element = ParentOf(element);
        }

        return false;
    }

    private static DependencyObject? ParentOf(DependencyObject element) =>
        element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root) => PinnedView.Descendants(root);

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (AllowClose)
            return;
        e.Cancel = true;
        CloseRequested?.Invoke();
    }

    private void AddExtendedStyle(int style)
    {
        var hwnd = Handle;
        var current = (long)GetWindowLongPtr(hwnd, GwlExStyle);
        SetWindowLongPtr(hwnd, GwlExStyle, (IntPtr)(current | (uint)style));
    }
}
