using System.Windows.Input;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The rename popup (handoff "Rename popup"): title, the text being edited, and for apps the original name and
/// Reset (only when the app has a custom name). Save (Enter) applies the Core rename rule:
/// <list type="bullet">
/// <item>Changed / Unchanged (incl. an empty or original name for an app, an empty name for a folder): the popup closes.</item>
/// <item>TooLong / Invalid: nothing is saved and the popup stays open with a short message under the box. The text
/// box is capped at <see cref="MaxLength"/> characters, so TooLong is only a safety net.</item>
/// <item>NotFound (the folder is gone): the popup closes.</item>
/// </list>
/// Cancel (Esc) closes without saving. UI thread.
/// </summary>
public sealed class RenameViewModel : ObservableObject
{
    /// <summary>The rename box's MaxLength (the Core limit; counted in UTF-16 units, so never more code points).</summary>
    public const int MaxLength = StartState.MaxNameLength;

    public const string TooLongMessage = "Use 64 characters or fewer";
    public const string InvalidMessage = "This name can't be used";

    private readonly Func<string, RenameResult> _save;
    private readonly Action _close;
    private string _text;
    private string? _error;

    /// <param name="title">"Rename app" or "Rename folder".</param>
    /// <param name="text">The current (display) name, selected when the popup opens.</param>
    /// <param name="originalName">Apps: the original name; folders: null (no original-name row).</param>
    /// <param name="canReset">The app has a custom name: Reset is shown.</param>
    /// <param name="save">Applies the rename rule to the text (and saves if it changed).</param>
    /// <param name="reset">Removes the custom name (and closes).</param>
    /// <param name="close">Closes the popup.</param>
    public RenameViewModel(string title, string text, string? originalName, bool canReset, Func<string, RenameResult> save,
        Action reset, Action close)
    {
        Title = title;
        _text = text;
        OriginalName = originalName;
        CanReset = originalName is not null && canReset;
        _save = save;
        _close = close;
        SaveCommand = new RelayCommand(() => Save());
        CancelCommand = new RelayCommand(close);
        ResetCommand = new RelayCommand(() =>
        {
            if (CanReset)
                reset();
        });
    }

    public string Title { get; }

    /// <summary>The text box (two-way). Editing clears the error message.</summary>
    public string Text
    {
        get => _text;
        set
        {
            if (Set(ref _text, value ?? ""))
                ErrorText = null;
        }
    }

    /// <summary>The app's original name; null for a folder.</summary>
    public string? OriginalName { get; }

    public bool IsApp => OriginalName is not null;

    /// <summary>"Original name: {name}" (apps only).</summary>
    public string? OriginalNameText => OriginalName is null ? null : $"Original name: {OriginalName}";

    /// <summary>Reset is shown only for an app that has been renamed.</summary>
    public bool CanReset { get; }

    /// <summary>Why the last Save didn't save (too long, invalid), or null.</summary>
    public string? ErrorText
    {
        get => _error;
        private set
        {
            if (Set(ref _error, value))
                OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => _error is not null;

    public ICommand SaveCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand ResetCommand { get; }

    /// <summary>Saves (Enter / Save). Returns the rule's result; the popup closes unless it is TooLong or Invalid.</summary>
    public RenameResult Save()
    {
        var result = _save(_text);
        switch (result)
        {
            case RenameResult.TooLong:
                ErrorText = TooLongMessage;
                break;
            case RenameResult.Invalid:
                ErrorText = InvalidMessage;
                break;
            default:
                _close();
                break;
        }

        return result;
    }
}
