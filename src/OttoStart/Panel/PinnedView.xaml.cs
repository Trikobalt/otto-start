using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OttoStart.ViewModels;

namespace OttoStart.Panel;

/// <summary>The Pinned section's view. View only; the behaviour is in <see cref="PinnedViewModel"/>.</summary>
public partial class PinnedView : UserControl
{
    private PinnedViewModel? _viewModel;

    public PinnedView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (_viewModel is not null)
                _viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel = e.NewValue as PinnedViewModel;
            if (_viewModel is not null)
                _viewModel.PropertyChanged += OnViewModelChanged;
        };
    }

    /// <summary>A folder opened: once it is laid out, scroll the body so its panel is visible (the panel may be at max height).</summary>
    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(PinnedViewModel.OpenFolder) || _viewModel?.OpenFolder is null)
            return;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (_viewModel?.OpenFolder is not null && FolderPanel.IsVisible)
                FolderPanel.BringIntoView(new Rect(FolderPanel.RenderSize));
        });
    }
}
