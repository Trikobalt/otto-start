using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using OttoStart.ViewModels;

namespace OttoStart.Panel;

/// <summary>
/// The search results view. View only; the behaviour is in <see cref="SearchViewModel"/>. The count label is a polite
/// live region: when the count text changes while the results show, it is announced (step 13).
/// </summary>
public partial class SearchResultsView : UserControl
{
    private SearchViewModel? _viewModel;

    public SearchResultsView()
    {
        InitializeComponent();
        DataContextChanged += (_, e) =>
        {
            if (_viewModel is not null)
                _viewModel.PropertyChanged -= OnViewModelChanged;
            _viewModel = e.NewValue as SearchViewModel;
            if (_viewModel is not null)
                _viewModel.PropertyChanged += OnViewModelChanged;
        };
        // Entering the search view announces the count too (it may equal the last search's).
        IsVisibleChanged += (_, e) =>
        {
            if (e.NewValue is true)
                AnnounceCount();
        };
    }

    /// <summary>The results list (for keyboard navigation).</summary>
    public FrameworkElement ItemsRoot => Rows;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SearchViewModel.AnnouncedLabel) && IsVisible)
            AnnounceCount();
    }

    /// <summary>After the bindings have caught up (the Name binding updates on the same change notification).</summary>
    private void AnnounceCount() =>
        Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (IsVisible)
                LiveRegion.Announce(CountLabel);
        });
}
