using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The panel's popups (handoff "Right-click menu", "Rename popup", "Power menu"): which one is open, its content
/// and its commands. One popup at a time; the view (<c>Panel.PopupController</c>) places and shows it on
/// <see cref="Changed"/>. UI thread.
/// <list type="bullet">
/// <item>App menu: Pin to Start / Unpin from Start (by whether the app is pinned anywhere), Rename, separator, Run as
/// administrator (disabled for packaged and .url apps), Open file location. Folder menu: Rename folder, Ungroup (the apps
/// back to the top level at the folder's place, DECISIONS 2026-10-14), Unpin from Start (the folder and its apps). Pin, Unpin and Rename are disabled until the state is loaded.</item>
/// <item>Rename replaces the menu at the same anchor (<see cref="PopupChange.Replaced"/>).</item>
/// <item>Power menu: Sign out, Sleep, Restart, Shut down, with no confirmation (like the Windows Start menu).</item>
/// <item>Esc order: <see cref="HandleEscape"/> closes the open popup and reports true; with none open it reports
/// false and the panel closes instead.</item>
/// </list>
/// </summary>
public sealed class PopupViewModel : ObservableObject
{
    public const double MenuWidth = 224;
    public const double PowerMenuWidth = 180;
    public const double RenameWidth = 272;

    public const string PinLabel = "Pin to Start";
    public const string UnpinLabel = "Unpin from Start";
    public const string RenameLabel = "Rename";
    public const string RenameFolderLabel = "Rename folder";
    public const string UngroupLabel = "Ungroup";
    public const string RunAsAdministratorLabel = "Run as administrator";
    public const string OpenFileLocationLabel = "Open file location";
    public const string SignOutLabel = "Sign out";
    public const string SleepLabel = "Sleep";
    public const string RestartLabel = "Restart";
    public const string ShutDownLabel = "Shut down";

    private readonly IPopupActions _actions;
    private PopupKind _kind;
    private object? _content;
    private double _width = MenuWidth;

    public PopupViewModel(IPopupActions actions)
    {
        _actions = actions;
    }

    public PopupKind Kind
    {
        get => _kind;
        private set
        {
            var wasPower = IsPowerOpen;
            if (!Set(ref _kind, value))
                return;
            OnPropertyChanged(nameof(IsOpen));
            if (wasPower != IsPowerOpen)
                OnPropertyChanged(nameof(IsPowerOpen));
        }
    }

    public bool IsOpen => _kind != PopupKind.None;

    /// <summary>The power menu is open (the power button keeps its hover look meanwhile).</summary>
    public bool IsPowerOpen => _kind == PopupKind.Power;

    /// <summary>A <see cref="PopupMenuViewModel"/> or a <see cref="RenameViewModel"/>; null when closed.</summary>
    public object? Content
    {
        get => _content;
        private set => Set(ref _content, value);
    }

    /// <summary>The popup's width in DIPs (224 menu, 180 power menu, 272 rename).</summary>
    public double Width
    {
        get => _width;
        private set => Set(ref _width, value);
    }

    /// <summary>What opened the popup (an <see cref="AppItemViewModel"/>, a <see cref="PinnedFolderViewModel"/>, or null for the power menu).</summary>
    public object? Opener { get; private set; }

    /// <summary>Opened, replaced or closed: the view shows, re-places or hides the popup.</summary>
    public event Action<PopupChange>? Changed;

    /// <summary>Opens the right-click menu of an app (any surface).</summary>
    public void OpenForApp(AppItemViewModel item)
    {
        var app = item.App;
        var editable = _actions.CanEditState;
        var pinned = _actions.State.IsPinned(app.AppId);
        var items = new List<object>
        {
            pinned
                ? new MenuItemViewModel("UnpinGlyph", UnpinLabel, () => CloseThenChange(s => s.Unpin(app.AppId)), editable)
                : new MenuItemViewModel("PinGlyph", PinLabel, () => CloseThenPin(app.AppId), editable),
            new MenuItemViewModel("RenameGlyph", RenameLabel, () => StartRename(app), editable),
            MenuSeparatorViewModel.Instance,
            new MenuItemViewModel("RunAsAdminGlyph", RunAsAdministratorLabel, () => CloseThen(() => _actions.RunAsAdministratorAsync(app)),
                _actions.CanRunAsAdministrator(app)),
            new MenuItemViewModel("FileLocationGlyph", OpenFileLocationLabel, () => CloseThen(() => _actions.OpenFileLocationAsync(app)),
                _actions.CanOpenFileLocation(app)),
        };
        Open(PopupKind.AppMenu, new PopupMenuViewModel(items), MenuWidth, item);
    }

    /// <summary>Opens the right-click menu of a pinned folder.</summary>
    public void OpenForFolder(PinnedFolderViewModel folder)
    {
        var editable = _actions.CanEditState;
        var key = folder.Key;
        var items = new List<object>
        {
            new MenuItemViewModel("RenameGlyph", RenameFolderLabel, () => StartFolderRename(key, folder.Name), editable),
            new MenuItemViewModel("UngroupGlyph", UngroupLabel, () => CloseThenChange(s => s.UngroupFolder(key)), editable),
            new MenuItemViewModel("UnpinGlyph", UnpinLabel, () => CloseThenChange(s => s.UnpinFolder(key)), editable),
        };
        Open(PopupKind.FolderMenu, new PopupMenuViewModel(items), MenuWidth, folder);
    }

    /// <summary>The power button: opens the power menu, or closes it if it is open. Returns whether it is now open.</summary>
    public bool TogglePower()
    {
        if (IsPowerOpen)
        {
            Close();
            return false;
        }

        var items = new List<object>
        {
            PowerItem("SignOutGlyph", SignOutLabel, PowerAction.SignOut),
            PowerItem("SleepGlyph", SleepLabel, PowerAction.Sleep),
            PowerItem("RestartGlyph", RestartLabel, PowerAction.Restart),
            PowerItem("ShutDownGlyph", ShutDownLabel, PowerAction.ShutDown),
        };
        Open(PopupKind.Power, new PopupMenuViewModel(items), PowerMenuWidth, null);
        return true;
    }

    /// <summary>Esc: closes the open popup (true), or reports that none was open (false: the panel closes).</summary>
    public bool HandleEscape()
    {
        if (!IsOpen)
            return false;
        Close();
        return true;
    }

    /// <summary>Closes the open popup (no-op if none).</summary>
    public void Close()
    {
        if (!IsOpen)
            return;
        Kind = PopupKind.None;
        Content = null;
        Changed?.Invoke(PopupChange.Closed);
        Opener = null;
    }

    private void Open(PopupKind kind, object content, double width, object? opener)
    {
        Opener = opener;
        Width = width;
        Content = content;
        Kind = kind;
        Changed?.Invoke(PopupChange.Opened);
    }

    private void Replace(PopupKind kind, object content, double width)
    {
        Width = width;
        Content = content;
        Kind = kind;
        Changed?.Invoke(PopupChange.Replaced);
    }

    private MenuItemViewModel PowerItem(string glyph, string label, PowerAction action) =>
        new(glyph, label, () =>
        {
            Close();
            _actions.Power(action);
        });

    /// <summary>The popup closes first (focus goes back), then the state changes and every view updates.</summary>
    private void CloseThenChange(Func<StartState, bool> change)
    {
        Close();
        _actions.ChangeState(change);
    }

    /// <summary>Pin to Start: if the new pin is hidden behind "Show all", Pinned expands so it is seen (override 6).</summary>
    private void CloseThenPin(string appId)
    {
        Close();
        if (_actions.ChangeState(s => s.Pin(appId)))
            _actions.RevealPinned(appId);
    }

    private void CloseThen(Func<Task> action)
    {
        Close();
        _ = action();
    }

    private void StartRename(AppEntry app)
    {
        if (!_actions.CanEditState)
            return;
        var state = _actions.State;
        var rename = new RenameViewModel("Rename app", state.DisplayName(app), app.Name, state.HasRename(app.AppId),
            text => Change(s => s.RenameApp(app.AppId, app.Name, text)),
            () => CloseThenChange(s => s.ResetRename(app.AppId)),
            Close);
        Replace(PopupKind.Rename, rename, RenameWidth);
    }

    private void StartFolderRename(Guid key, string name)
    {
        if (!_actions.CanEditState)
            return;
        var rename = new RenameViewModel("Rename folder", name, null, false,
            text => Change(s => s.RenameFolder(key, text)),
            () => { },
            Close);
        Replace(PopupKind.Rename, rename, RenameWidth);
    }

    /// <summary>Runs a rename rule through the model (saved if it changed) and returns its result.</summary>
    private RenameResult Change(Func<StartState, RenameResult> rename)
    {
        // NotFound if the state stopped being editable meanwhile (the rule didn't run): the popup just closes.
        var result = RenameResult.NotFound;
        _actions.ChangeState(s => (result = rename(s)) == RenameResult.Changed);
        return result;
    }
}
