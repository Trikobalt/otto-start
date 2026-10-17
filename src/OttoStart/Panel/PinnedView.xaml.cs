using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using OttoStart.ViewModels;
using OttoStart.Interop;

namespace OttoStart.Panel;

/// <summary>
/// The Pinned section's view. The behaviour is in <see cref="PinnedViewModel"/>; this class only turns mouse input into
/// its calls.
/// <list type="bullet">
/// <item>Dragging (step 12): a left press on a tile (a Button named <see cref="TileName"/>: grid tiles and the open-folder
/// panel's apps) becomes a drag once the mouse moves the system drag distance (<see cref="DragGesture"/>);
/// <see cref="DragDrop.DoDragDrop"/> then runs its modal loop until the drop, Esc or a release elsewhere. The drag takes
/// the mouse capture from the pressed Button, so a drag never ends in a click (no launch, no folder toggle).</item>
/// <item>The whole section is the drop target (DECISIONS 2026-10-14 "Drag feel in Pinned"): the grid, the open folder's
/// panel, the header and the gaps all accept the drop, so the "not allowed" cursor never shows there. The tile under the
/// cursor is found by position (its whole grid cell, gaps included), and the view model decides the indicator from the
/// cursor's relative X; a drop on no tile appends. Outside the section nothing accepts our private data format, so a
/// release there cancels.</item>
/// <item>Feedback: a <see cref="DragFollower"/> (the dragged icon) follows the cursor during the whole modal loop, also
/// outside the panel window, dimmed wherever the drop would be cancelled; the cursor stays the normal arrow.</item>
/// </list>
/// </summary>
public partial class PinnedView : UserControl
{
    /// <summary>The x:Name of every draggable tile Button in the templates (not the folder panel's Close button).</summary>
    public const string TileName = "Tile";

    /// <summary>Clipboard format of our drag data; only our own grid accepts it (dragging out of the panel does nothing).</summary>
    private const string DragFormat = "OttoStart.PinnedDrag";

    private readonly DragGesture _gesture = new();
    private DragFollower? _follower;
    private bool _overPinned;
    private readonly DispatcherTimer _hintTimer;
    private PinnedViewModel? _viewModel;

    public PinnedView()
    {
        InitializeComponent();
        _hintTimer = new DispatcherTimer { Interval = PinnedDrag.FolderCreatedHintDuration };
        _hintTimer.Tick += (_, _) =>
        {
            _hintTimer.Stop();
            _viewModel?.DismissFolderHint();
        };
        DataContextChanged += (_, e) =>
        {
            if (_viewModel is not null)
                _viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel = e.NewValue as PinnedViewModel;
            if (_viewModel is not null)
                _viewModel.PropertyChanged += OnViewModelChanged;
        };

        PreviewMouseLeftButtonDown += OnPress;
        PreviewMouseMove += OnMove;
        PreviewMouseLeftButtonUp += (_, _) => _gesture.Reset();
        DragEnter += OnDragOver;
        DragOver += OnDragOver;
        DragLeave += OnDragLeave;
        Drop += OnDrop;
        GiveFeedback += OnGiveFeedback;
        QueryContinueDrag += (_, e) =>
        {
            // The menu was closed mid-drag (e.g. a launcher toggle): end the drag too, or the follower would float on.
            if (_viewModel is not { IsDragging: true })
            {
                e.Action = DragAction.Cancel;
                e.Handled = true;
                return;
            }

            _follower?.Update(_overPinned);
        };
    }

    /// <summary>A drag is about to start (the panel closes any popup and stops acting on deactivation and Esc).</summary>
    public event Action? DragStarting;

    /// <summary>The drag is over (dropped, cancelled, or released outside), after its modal loop returned.</summary>
    public event Action? DragEnded;

    /// <summary>
    /// Re-evaluates the drop target under the cursor (the body scrolled under a still cursor, which raises no DragOver).
    /// </summary>
    public void RefreshDropTarget()
    {
        if (_viewModel is not { IsDragging: true } vm || !NativeMethods.GetCursorPos(out var cursor))
            return;
        var (tile, relativeX) = TileAt(Grid.PointFromScreen(new Point(cursor.X, cursor.Y)));
        vm.DragOver(tile, relativeX);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PinnedViewModel.OpenFolder) when _viewModel?.OpenFolder is not null:
                // A folder opened: once it is laid out, scroll the body so its panel is visible (the panel has a fixed height).
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    if (_viewModel?.OpenFolder is not null && FolderPanel.IsVisible)
                        FolderPanel.BringIntoView(new Rect(FolderPanel.RenderSize));
                });
                break;
            case nameof(PinnedViewModel.HintFolder):
                // The "Folder created" hint goes after a few seconds (or earlier, see PinnedViewModel.DismissFolderHint).
                _hintTimer.Stop();
                if (_viewModel?.HintFolder is not null)
                {
                    _hintTimer.Start();
                    AnnounceFolderHint();
                }

                break;
        }
    }

    /// <summary>The grid's tiles (for keyboard navigation).</summary>
    public FrameworkElement GridRoot => Grid;

    /// <summary>The open folder's panel (for keyboard navigation).</summary>
    public FrameworkElement FolderRoot => FolderPanel;

    /// <summary>The open folder's Close button, or null when no folder is open.</summary>
    public Button? CloseFolderButton =>
        FolderPanel.IsVisible ? Descendants(FolderPanel).OfType<Button>().FirstOrDefault(b => b.Name == "CloseFolder") : null;

    /// <summary>The "Folder created" hint is a polite live region: announce it once the folder panel shows it.</summary>
    private void AnnounceFolderHint() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (Descendants(FolderPanel).OfType<TextBlock>().FirstOrDefault(t => t.Name == "CreatedHint") is { IsVisible: true } hint)
                LiveRegion.Announce(hint);
        });

    internal static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    private void OnPress(object sender, MouseButtonEventArgs e)
    {
        if (DraggableTileAt(e.OriginalSource as DependencyObject) is { } tile)
            _gesture.Press(e.GetPosition(this), tile);
        else
            _gesture.Reset();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_gesture.IsArmed)
            return;
        var source = _gesture.Move(e.GetPosition(this), e.LeftButton == MouseButtonState.Pressed,
            SystemParameters.MinimumHorizontalDragDistance, SystemParameters.MinimumVerticalDragDistance);
        if (source is Button { DataContext: { } tile } button)
            RunDrag(button, tile);
    }

    private void RunDrag(Button button, object tile)
    {
        if (_viewModel is not { } vm || !vm.BeginDrag(tile))
        {
            _gesture.Reset();
            return;
        }

        try
        {
            DragStarting?.Invoke();
            _overPinned = true;
            if (TileIcon(button) is { } icon)
                _follower = DragFollower.Start(icon, Mouse.GetPosition(icon));
            // Modal until the drop, Esc (WPF's default QueryContinueDrag cancels on Esc) or a release elsewhere.
            DragDrop.DoDragDrop(button, new DataObject(DragFormat, DragFormat), DragDropEffects.Move);
        }
        finally
        {
            _follower?.Dispose();
            _follower = null;
            _gesture.Reset();
            vm.EndDrag();
            DragEnded?.Invoke();
        }
    }

    /// <summary>
    /// The drop target under the cursor answered (raised on the drag source, wherever the cursor is): the follower moves
    /// and dims where the drop would be cancelled (no target accepted it). The cursor is always the normal arrow.
    /// </summary>
    private void OnGiveFeedback(object sender, GiveFeedbackEventArgs e)
    {
        if (_viewModel is not { IsDragging: true })
            return;
        _overPinned = e.Effects != DragDropEffects.None;
        _follower?.Update(_overPinned);
        e.UseDefaultCursors = false;
        NativeMethods.SetCursor(NativeMethods.LoadCursor(IntPtr.Zero, NativeMethods.IdcArrow));
        e.Handled = true;
    }

    /// <summary>The tile's icon (the first element of its content): what the follower shows.</summary>
    private static FrameworkElement? TileIcon(Button tile) =>
        tile.Content is System.Windows.Controls.Panel { Children.Count: > 0 } content ? content.Children[0] as FrameworkElement : null;

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (!IsOurDrag(e, out var vm))
            return;
        if (!InVisiblePart(this, e.GetPosition(this)))
        {
            vm.ClearDropTarget();
            return;
        }

        // Over an app of the dragged app's own folder: a sibling reorders, its own tile does nothing (DECISIONS 2026-10-17).
        if (FolderItemUnder(e) is { } folderItem && vm.IsInDraggedAppsFolder(folderItem.App))
        {
            if (vm.FolderDragOver(folderItem.App, folderItem.RelativeX) != DropIndicator.None)
                e.Effects = DragDropEffects.Move;
            return;
        }

        // Anywhere in the section accepts (no "not allowed" cursor): on a tile zone the view model shows its indicator,
        // elsewhere the drop appends.
        var (tile, relativeX) = TileAt(e.GetPosition(Grid));
        vm.DragOver(tile, relativeX);
        e.Effects = DragDropEffects.Move;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        e.Handled = true;
        // Also raised when the cursor moves between elements inside the section: clear only when it really left.
        if (_viewModel is { } vm && !InVisiblePart(this, e.GetPosition(this)))
            vm.ClearDropTarget();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (!IsOurDrag(e, out var vm) || !InVisiblePart(this, e.GetPosition(this)))
            return;
        if (FolderItemUnder(e) is { } folderItem && vm.IsInDraggedAppsFolder(folderItem.App))
        {
            if (vm.FolderDrop(folderItem.App, folderItem.RelativeX).Applied)
                e.Effects = DragDropEffects.Move;
            return;
        }

        var (tile, relativeX) = TileAt(e.GetPosition(Grid));
        if (vm.Drop(tile, relativeX).Applied)
            e.Effects = DragDropEffects.Move;
    }

    /// <summary>
    /// The open-folder panel's app tile under the cursor (the tile itself; the panel's gaps are empty space) and the relative
    /// X across that tile (0 = its left edge, 1 = its right edge), or null.
    /// </summary>
    private static (FolderAppViewModel App, double RelativeX)? FolderItemUnder(DragEventArgs e)
    {
        FrameworkElement? found = null;
        for (var element = e.OriginalSource as DependencyObject; element is not null; element = VisualTreeHelper.GetParent(element))
        {
            if (element is Button { Name: TileName, DataContext: FolderAppViewModel } tile)
            {
                found = tile;
                break;
            }

            if (element is FrameworkElement { DataContext: FolderAppViewModel })
                found ??= (FrameworkElement)element;
            if (element is PinnedView)
                break;
        }

        if (found is not { DataContext: FolderAppViewModel app })
            return null;
        var width = found.ActualWidth;
        return (app, width > 0 ? Math.Clamp(e.GetPosition(found).X / width, 0, 1) : 0.5);
    }

    private bool IsOurDrag(DragEventArgs e, out PinnedViewModel vm)
    {
        vm = _viewModel!;
        return _viewModel is { IsDragging: true } && e.Data.GetDataPresent(DragFormat);
    }

    /// <summary>
    /// The grid tile whose cell contains <paramref name="at"/> (grid coordinates), and the relative X across that cell; none
    /// outside the grid's visible part (<see cref="InVisiblePart"/>).
    /// </summary>
    private (IPinnedTileViewModel? Tile, double RelativeX) TileAt(Point at)
    {
        if (!Grid.IsVisible || !InVisiblePart(Grid, at))
            return (null, 0);
        foreach (var item in Grid.Items)
        {
            if (item is not IPinnedTileViewModel tile ||
                Grid.ItemContainerGenerator.ContainerFromItem(item) is not FrameworkElement { IsVisible: true } cell)
                continue;
            var bounds = cell.TransformToAncestor(Grid).TransformBounds(new Rect(cell.RenderSize));
            if (bounds.Width > 0 && bounds.Contains(at))
                return (tile, (at.X - bounds.Left) / bounds.Width);
        }

        return (null, 0);
    }

    /// <summary>
    /// Whether a point (in <paramref name="element"/>'s coordinates) is in the part of the element visible in the body's
    /// viewport (<see cref="DropHitArea"/>).
    /// </summary>
    private bool InVisiblePart(FrameworkElement element, Point at)
    {
        var viewport = new Rect(element.RenderSize);
        if (FindScroller() is { IsVisible: true } scroller && scroller.TransformToDescendant(element) is { } toElement)
            viewport = toElement.TransformBounds(new Rect(0, 0, scroller.ViewportWidth, scroller.ViewportHeight));
        return DropHitArea.Contains(element.RenderSize, viewport, at);
    }

    private ScrollViewer? FindScroller()
    {
        DependencyObject? element = this;
        while (element is not null and not ScrollViewer)
            element = VisualTreeHelper.GetParent(element);
        return element as ScrollViewer;
    }

    /// <summary>The draggable tile Button at or above <paramref name="element"/>, or null.</summary>
    private static Button? DraggableTileAt(DependencyObject? element)
    {
        while (element is not null and not PinnedView)
        {
            if (element is Button { Name: TileName, DataContext: IPinnedTileViewModel or FolderAppViewModel } button)
                return button;
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return null;
    }
}
