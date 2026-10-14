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
/// <item>The grid is the only drop target. The tile under the cursor is found by position (its whole cell, gaps
/// included), and the view model decides the indicator from the cursor's relative X.</item>
/// </list>
/// </summary>
public partial class PinnedView : UserControl
{
    /// <summary>The x:Name of every draggable tile Button in the templates (not the folder panel's Close button).</summary>
    public const string TileName = "Tile";

    /// <summary>Clipboard format of our drag data; only our own grid accepts it (dragging out of the panel does nothing).</summary>
    private const string DragFormat = "OttoStart.PinnedDrag";

    private readonly DragGesture _gesture = new();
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
        Grid.DragEnter += OnDragOver;
        Grid.DragOver += OnDragOver;
        Grid.DragLeave += OnDragLeave;
        Grid.Drop += OnDrop;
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
        if (_viewModel is not { IsDragging: true } vm || !Grid.IsVisible || !NativeMethods.GetCursorPos(out var cursor))
            return;
        var (tile, relativeX) = TileAt(Grid.PointFromScreen(new Point(cursor.X, cursor.Y)));
        vm.DragOver(tile, relativeX);
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(PinnedViewModel.OpenFolder) when _viewModel?.OpenFolder is not null:
                // A folder opened: once it is laid out, scroll the body so its panel is visible (the panel may be at max height).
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
            // Modal until the drop, Esc (WPF's default QueryContinueDrag cancels on Esc) or a release elsewhere.
            DragDrop.DoDragDrop(button, new DataObject(DragFormat, DragFormat), DragDropEffects.Move);
        }
        finally
        {
            _gesture.Reset();
            vm.EndDrag();
            DragEnded?.Invoke();
        }
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (!IsOurDrag(e, out var vm))
            return;
        var (tile, relativeX) = TileAt(e.GetPosition(Grid));
        if (vm.DragOver(tile, relativeX) != DropIndicator.None)
            e.Effects = DragDropEffects.Move;
    }

    private void OnDragLeave(object sender, DragEventArgs e)
    {
        e.Handled = true;
        // Also raised when the cursor moves between elements inside the grid: clear only when it really left.
        if (_viewModel is { } vm && !InVisibleGrid(e.GetPosition(Grid)))
            vm.ClearDropTarget();
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        e.Handled = true;
        e.Effects = DragDropEffects.None;
        if (!IsOurDrag(e, out var vm))
            return;
        var (tile, relativeX) = TileAt(e.GetPosition(Grid));
        if (vm.Drop(tile, relativeX).Applied)
            e.Effects = DragDropEffects.Move;
    }

    private bool IsOurDrag(DragEventArgs e, out PinnedViewModel vm)
    {
        vm = _viewModel!;
        return _viewModel is { IsDragging: true } && e.Data.GetDataPresent(DragFormat);
    }

    /// <summary>
    /// The grid tile whose cell contains <paramref name="at"/> (grid coordinates), and the relative X across that cell; none
    /// outside the grid's visible part (<see cref="InVisibleGrid"/>).
    /// </summary>
    private (IPinnedTileViewModel? Tile, double RelativeX) TileAt(Point at)
    {
        if (!InVisibleGrid(at))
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

    /// <summary>Whether a grid point is in the part of the grid visible in the body's viewport (<see cref="DropHitArea"/>).</summary>
    private bool InVisibleGrid(Point at)
    {
        var viewport = new Rect(Grid.RenderSize);
        if (FindScroller() is { IsVisible: true } scroller && scroller.TransformToDescendant(Grid) is { } toGrid)
            viewport = toGrid.TransformBounds(new Rect(0, 0, scroller.ViewportWidth, scroller.ViewportHeight));
        return DropHitArea.Contains(Grid.RenderSize, viewport, at);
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
