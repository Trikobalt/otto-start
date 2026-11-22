using System.ComponentModel;
using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.ViewModels;

namespace OttoStart.Tests.ViewModels;

public class PopupViewModelTests
{
    private static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly AppEntry Shortcut = new()
    {
        AppId = @"c:\apps\tool.exe", Name = "Tool", InstallDate = LongAgo,
        ShortcutPath = @"C:\Start Menu\Programs\Tool.lnk", TargetPath = @"C:\apps\tool.exe",
    };

    private static readonly AppEntry UrlApp = new()
    {
        AppId = "steam://rungameid/1", Name = "Game", InstallDate = LongAgo,
        ShortcutPath = @"C:\Start Menu\Programs\Steam\Game.url", Url = "steam://rungameid/1",
    };

    private static readonly AppEntry Packaged = new()
    {
        AppId = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", Name = "Calculator", InstallDate = LongAgo,
        IsPackaged = true, AppUserModelId = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
        InstallFolder = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_11.0_x64__8wekyb3d8bbwe",
    };

    private static readonly AppEntry PackagedNoFolder = Packaged with { AppId = "Other_x!App", AppUserModelId = "Other_x!App", InstallFolder = null };

    /// <summary>Records what the popups ask for; state changes run against a real <see cref="StartState"/>.</summary>
    private sealed class FakeActions : IPopupActions
    {
        public StartState State { get; set; } = new();

        public bool CanEditState { get; set; } = true;

        public List<string> Calls { get; } = [];

        public int Changes { get; private set; }

        public bool ChangeState(Func<StartState, bool> change)
        {
            if (!CanEditState)
                return false;
            if (!change(State))
                return false;
            Changes++;
            return true;
        }

        public bool CanRunAsAdministrator(AppEntry app) => SystemActions.CanRunAsAdministrator(app);

        public bool CanOpenFileLocation(AppEntry app) => SystemActions.CanOpenFileLocation(app);

        public Task RunAsAdministratorAsync(AppEntry app)
        {
            Calls.Add($"runas {app.AppId}");
            return Task.CompletedTask;
        }

        public Task OpenFileLocationAsync(AppEntry app)
        {
            Calls.Add($"location {app.AppId}");
            return Task.CompletedTask;
        }

        public void Power(PowerAction action) => Calls.Add($"power {action}");

        public void RevealPinned(string appId) => Calls.Add($"reveal {appId}");
    }

    private readonly FakeActions _actions = new();
    private readonly List<PopupChange> _changes = [];
    private readonly PopupViewModel _vm;

    public PopupViewModelTests()
    {
        _vm = new PopupViewModel(_actions);
        _vm.Changed += _changes.Add;
    }

    private static AppIcon Icon(AppEntry app, double dip, double scale) => new(app.AppId, IconCache.PixelSize(dip, scale));

    private static void Ignore(AppItemViewModel _)
    {
    }

    /// <summary>The same app on every surface that shows apps.</summary>
    public static TheoryData<string> Surfaces => ["pinned", "folder", "new", "all", "child", "search"];

    private static AppItemViewModel On(string surface, AppEntry app, string? name = null)
    {
        name ??= app.Name;
        return surface switch
        {
            "pinned" => new PinnedAppViewModel(Guid.NewGuid(), app, name, 1, Icon, Ignore),
            "folder" => new FolderAppViewModel(Guid.NewGuid(), app, name, 1, Icon, Ignore),
            "new" => new NewAppViewModel(app, name, "Installed today", 1, Icon, Ignore),
            "all" => new ListAppViewModel(app, name, false, 28, 1, Icon, Ignore),
            "child" => new ListAppViewModel(app, name, false, 24, 1, Icon, Ignore),
            _ => new SearchResultViewModel(app, name, "Apps", 1, Icon, Ignore),
        };
    }

    private PinnedFolderViewModel Folder(Guid key, string name, params AppEntry[] apps)
    {
        var folder = new PinnedFolderViewModel(key, Icon, _ => { }, Ignore);
        folder.Update(name, apps.Select(a => (a, a.Name)).ToList(), 1);
        return folder;
    }

    private PopupMenuViewModel Menu => Assert.IsType<PopupMenuViewModel>(_vm.Content);

    private RenameViewModel Rename => Assert.IsType<RenameViewModel>(_vm.Content);

    private static string[] Labels(PopupMenuViewModel menu) =>
        menu.Items.Select(i => i is MenuItemViewModel item ? item.Label : "---").ToArray();

    private void Run(string label) => Menu.Find(label)!.Command.Execute(null);

    // ---- App menu ---------------------------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Surfaces))]
    public void AppMenu_OnEverySurface_NotPinned_OffersPin(string surface)
    {
        _vm.OpenForApp(On(surface, Shortcut));

        Assert.Equal(PopupKind.AppMenu, _vm.Kind);
        Assert.Equal(PopupViewModel.MenuWidth, _vm.Width);
        Assert.Equal(["Pin to Start", "Rename", "---", "Run as administrator", "Open file location"], Labels(Menu));
        Assert.Equal(["PinGlyph", "RenameGlyph", "RunAsAdminGlyph", "FileLocationGlyph"], Menu.MenuItems.Select(i => i.GlyphKey));
        Assert.All(Menu.MenuItems, i => Assert.True(i.IsEnabled));
        Assert.Equal([PopupChange.Opened], _changes);
    }

    [Theory]
    [MemberData(nameof(Surfaces))]
    public void AppMenu_PinnedAnywhere_OffersUnpin(string surface)
    {
        // Pinned inside a folder counts as pinned (the label depends on "pinned anywhere").
        _actions.State = new StartState([new PinnedFolder(Guid.NewGuid(), "F", [Shortcut.AppId, UrlApp.AppId])], null, null, null, null, null);

        _vm.OpenForApp(On(surface, Shortcut));

        Assert.Equal("Unpin from Start", Menu.MenuItems.First().Label);
        Assert.Equal("UnpinGlyph", Menu.MenuItems.First().GlyphKey);
    }

    [Fact]
    public void AppMenu_RunAsAdministrator_DisabledForPackagedAndUrlApps()
    {
        _vm.OpenForApp(On("all", Packaged));
        Assert.False(Menu.Find("Run as administrator")!.IsEnabled);
        Assert.True(Menu.Find("Open file location")!.IsEnabled); // the install folder is known

        _vm.OpenForApp(On("all", UrlApp));
        Assert.False(Menu.Find("Run as administrator")!.IsEnabled);
        Assert.True(Menu.Find("Open file location")!.IsEnabled);

        _vm.OpenForApp(On("all", PackagedNoFolder));
        Assert.False(Menu.Find("Open file location")!.IsEnabled);
    }

    [Fact]
    public void AppMenu_DisabledItem_DoesNothing()
    {
        _vm.OpenForApp(On("all", Packaged));
        Run("Run as administrator");

        Assert.True(_vm.IsOpen);
        Assert.Empty(_actions.Calls);
    }

    [Fact]
    public void AppMenu_BeforeTheStateIsLoaded_PinAndRenameAreDisabled()
    {
        _actions.CanEditState = false;
        _vm.OpenForApp(On("new", Shortcut));

        Assert.False(Menu.Find("Pin to Start")!.IsEnabled);
        Assert.False(Menu.Find("Rename")!.IsEnabled);
        Assert.True(Menu.Find("Run as administrator")!.IsEnabled);
        Run("Rename");
        Assert.Equal(PopupKind.AppMenu, _vm.Kind);
    }

    [Fact]
    public void Pin_ClosesThenPins()
    {
        _vm.OpenForApp(On("search", Shortcut));
        Run("Pin to Start");

        Assert.False(_vm.IsOpen);
        Assert.Null(_vm.Content);
        Assert.True(_actions.State.IsPinned(Shortcut.AppId));
        Assert.Equal(1, _actions.Changes);
        Assert.Equal([PopupChange.Opened, PopupChange.Closed], _changes);
        Assert.Equal([$"reveal {Shortcut.AppId}"], _actions.Calls); // so a pin behind "Show all" is seen (override 6)
    }

    [Fact]
    public void Pin_ThatChangesNothing_RevealsNothing()
    {
        _actions.CanEditState = false;
        _vm.OpenForApp(On("search", Shortcut));
        Run("Pin to Start");

        Assert.Empty(_actions.Calls);
    }

    [Fact]
    public void Unpin_RemovesTheAppFromItsFolder()
    {
        var key = Guid.NewGuid();
        _actions.State = new StartState([new PinnedFolder(key, "F", [Shortcut.AppId, UrlApp.AppId, Packaged.AppId])], null, null, null, null, null);

        _vm.OpenForApp(On("folder", Shortcut));
        Run("Unpin from Start");

        Assert.False(_actions.State.IsPinned(Shortcut.AppId));
        Assert.True(_actions.State.IsPinned(UrlApp.AppId));
    }

    [Fact]
    public void RunAsAdministrator_And_OpenFileLocation_CloseThenRun()
    {
        _vm.OpenForApp(On("pinned", Shortcut));
        Run("Run as administrator");
        Assert.False(_vm.IsOpen);

        _vm.OpenForApp(On("pinned", Shortcut));
        Run("Open file location");
        Assert.False(_vm.IsOpen);

        Assert.Equal([$"runas {Shortcut.AppId}", $"location {Shortcut.AppId}"], _actions.Calls);
    }

    // ---- Folder menu --------------------------------------------------------------------------------------------------

    [Fact]
    public void FolderMenu_RenameFolder_And_Unpin()
    {
        var key = Guid.NewGuid();
        _actions.State = new StartState([new PinnedFolder(key, "Office", [Shortcut.AppId, UrlApp.AppId])], null, null, null, null, null);

        _vm.OpenForFolder(Folder(key, "Office", Shortcut, UrlApp));

        Assert.Equal(PopupKind.FolderMenu, _vm.Kind);
        Assert.Equal(["Rename folder", "Ungroup", "Unpin from Start"], Labels(Menu));
        Assert.Equal(["RenameGlyph", "UngroupGlyph", "UnpinGlyph"], Menu.MenuItems.Select(i => i.GlyphKey));

        Run("Unpin from Start");
        Assert.False(_vm.IsOpen);
        Assert.Empty(_actions.State.Pinned); // the folder and everything in it
        Assert.False(_actions.State.IsPinned(Shortcut.AppId));
    }

    [Fact]
    public void FolderMenu_Ungroup_PutsTheAppsBackAtTheFoldersPlace()
    {
        var key = Guid.NewGuid();
        _actions.State = new StartState(
            [new PinnedApp(Guid.NewGuid(), Packaged.AppId), new PinnedFolder(key, "Office", [UrlApp.AppId, Shortcut.AppId])],
            null, null, null, null, null);

        _vm.OpenForFolder(Folder(key, "Office", UrlApp, Shortcut));
        Run("Ungroup");

        Assert.False(_vm.IsOpen);
        Assert.Equal(1, _actions.Changes);
        Assert.Equal([Packaged.AppId, UrlApp.AppId, Shortcut.AppId],
            _actions.State.Pinned.Select(e => Assert.IsType<PinnedApp>(e).AppId));
        Assert.Null(_actions.State.FindEntry(key));
    }

    [Fact]
    public void FolderMenu_BeforeTheStateIsLoaded_UngroupIsDisabled()
    {
        var key = Guid.NewGuid();
        _actions.State = new StartState([new PinnedFolder(key, "Office", [Shortcut.AppId, UrlApp.AppId])], null, null, null, null, null);
        _actions.CanEditState = false;

        _vm.OpenForFolder(Folder(key, "Office", Shortcut, UrlApp));

        var ungroup = Menu.MenuItems.Single(i => i.Label == "Ungroup");
        Assert.False(ungroup.IsEnabled);
        ungroup.Command.Execute(null);
        Assert.Equal(0, _actions.Changes);
        Assert.IsType<PinnedFolder>(_actions.State.FindEntry(key));
    }

    // ---- Rename ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Rename_ReplacesTheMenu_WithTheCurrentNameAndOriginal()
    {
        _actions.State.RenameApp(Shortcut.AppId, Shortcut.Name, "My tool");
        _vm.OpenForApp(On("all", Shortcut, "My tool"));
        Run("Rename");

        Assert.Equal(PopupKind.Rename, _vm.Kind);
        Assert.Equal(PopupViewModel.RenameWidth, _vm.Width);
        Assert.Equal([PopupChange.Opened, PopupChange.Replaced], _changes);
        Assert.Equal("Rename app", Rename.Title);
        Assert.Equal("My tool", Rename.Text);
        Assert.Equal("Original name: Tool", Rename.OriginalNameText);
        Assert.True(Rename.IsApp);
        Assert.True(Rename.CanReset);
    }

    [Fact]
    public void Rename_NotRenamed_HasNoReset()
    {
        _vm.OpenForApp(On("all", Shortcut));
        Run("Rename");
        Assert.False(Rename.CanReset);
        Assert.Equal("Tool", Rename.Text);
    }

    [Fact]
    public void Rename_Save_SavesTrimmedName_AndCloses()
    {
        _vm.OpenForApp(On("pinned", Shortcut));
        Run("Rename");
        Rename.Text = "  Hammer  ";
        Rename.SaveCommand.Execute(null);

        Assert.False(_vm.IsOpen);
        Assert.Equal("Hammer", _actions.State.DisplayName(Shortcut));
        Assert.Equal(1, _actions.Changes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Tool")]
    public void Rename_EmptyOrOriginal_RemovesTheCustomName(string text)
    {
        _actions.State.RenameApp(Shortcut.AppId, Shortcut.Name, "My tool");
        _vm.OpenForApp(On("all", Shortcut, "My tool"));
        Run("Rename");
        Rename.Text = text;

        Assert.Equal(RenameResult.Changed, Rename.Save());
        Assert.False(_vm.IsOpen);
        Assert.False(_actions.State.HasRename(Shortcut.AppId));
    }

    [Fact]
    public void Rename_Cancel_ChangesNothing()
    {
        _vm.OpenForApp(On("all", Shortcut));
        Run("Rename");
        Rename.Text = "Something else";
        Rename.CancelCommand.Execute(null);

        Assert.False(_vm.IsOpen);
        Assert.False(_actions.State.HasRename(Shortcut.AppId));
        Assert.Equal(0, _actions.Changes);
    }

    [Fact]
    public void Rename_Reset_RemovesTheCustomName_AndCloses()
    {
        _actions.State.RenameApp(Shortcut.AppId, Shortcut.Name, "My tool");
        _vm.OpenForApp(On("all", Shortcut, "My tool"));
        Run("Rename");
        Rename.ResetCommand.Execute(null);

        Assert.False(_vm.IsOpen);
        Assert.False(_actions.State.HasRename(Shortcut.AppId));
        Assert.Equal(1, _actions.Changes);
    }

    [Fact]
    public void Rename_TooLong_StaysOpenWithAMessage_UntilEdited()
    {
        _vm.OpenForApp(On("all", Shortcut));
        Run("Rename");
        var rename = Rename;
        rename.Text = new string('x', RenameViewModel.MaxLength + 1);

        Assert.Equal(RenameResult.TooLong, rename.Save());
        Assert.True(_vm.IsOpen);
        Assert.Same(rename, _vm.Content);
        Assert.Equal(RenameViewModel.TooLongMessage, rename.ErrorText);
        Assert.True(rename.HasError);
        Assert.False(_actions.State.HasRename(Shortcut.AppId));

        rename.Text = new string('x', RenameViewModel.MaxLength);
        Assert.Null(rename.ErrorText);
        Assert.Equal(RenameResult.Changed, rename.Save());
        Assert.False(_vm.IsOpen);
        Assert.Equal(64, _actions.State.DisplayName(Shortcut).Length);
    }

    [Fact]
    public void Rename_Invalid_StaysOpenWithAMessage()
    {
        _vm.OpenForApp(On("all", Shortcut));
        Run("Rename");
        Rename.Text = "Bad " + '\uD800';

        Assert.Equal(RenameResult.Invalid, Rename.Save());
        Assert.True(_vm.IsOpen);
        Assert.Equal(RenameViewModel.InvalidMessage, Rename.ErrorText);
    }

    [Fact]
    public void Rename_MaxLength_IsTheCoreLimit() => Assert.Equal(StartState.MaxNameLength, RenameViewModel.MaxLength);

    [Fact]
    public void RenameFolder_SavesTheName_EmptyKeepsTheOldOne()
    {
        var key = Guid.NewGuid();
        _actions.State = new StartState([new PinnedFolder(key, "Folder", [Shortcut.AppId, UrlApp.AppId])], null, null, null, null, null);

        _vm.OpenForFolder(Folder(key, "Folder", Shortcut, UrlApp));
        Run("Rename folder");
        Assert.Equal("Rename folder", Rename.Title);
        Assert.Equal("Folder", Rename.Text);
        Assert.False(Rename.IsApp);
        Assert.Null(Rename.OriginalNameText);
        Assert.False(Rename.CanReset);

        Rename.Text = " Work ";
        Assert.Equal(RenameResult.Changed, Rename.Save());
        Assert.Equal("Work", Assert.IsType<PinnedFolder>(_actions.State.FindEntry(key)).Name);

        _vm.OpenForFolder(Folder(key, "Work", Shortcut, UrlApp));
        Run("Rename folder");
        Rename.Text = "   ";
        Assert.Equal(RenameResult.Unchanged, Rename.Save());
        Assert.False(_vm.IsOpen);
        Assert.Equal("Work", Assert.IsType<PinnedFolder>(_actions.State.FindEntry(key)).Name);
    }

    [Fact]
    public void RenameFolder_FolderGoneMeanwhile_Closes()
    {
        var key = Guid.NewGuid();
        _actions.State = new StartState([new PinnedFolder(key, "Folder", [Shortcut.AppId, UrlApp.AppId])], null, null, null, null, null);
        _vm.OpenForFolder(Folder(key, "Folder", Shortcut, UrlApp));
        Run("Rename folder");
        _actions.State.UnpinFolder(key);

        Rename.Text = "New";
        Assert.Equal(RenameResult.NotFound, Rename.Save());
        Assert.False(_vm.IsOpen);
    }

    // ---- Power menu ---------------------------------------------------------------------------------------------------

    [Fact]
    public void Power_Toggles_WithItsFourItems()
    {
        var changed = new List<string?>();
        ((INotifyPropertyChanged)_vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.True(_vm.TogglePower());
        Assert.Equal(PopupKind.Power, _vm.Kind);
        Assert.True(_vm.IsPowerOpen);
        Assert.Equal(PopupViewModel.PowerMenuWidth, _vm.Width);
        Assert.Equal(["Sign out", "Sleep", "Restart", "Shut down"], Labels(Menu));
        Assert.Equal(["SignOutGlyph", "SleepGlyph", "RestartGlyph", "ShutDownGlyph"], Menu.MenuItems.Select(i => i.GlyphKey));
        Assert.Contains(nameof(PopupViewModel.IsPowerOpen), changed);

        Assert.False(_vm.TogglePower());
        Assert.False(_vm.IsOpen);
        Assert.False(_vm.IsPowerOpen);
        Assert.Empty(_actions.Calls);
    }

    [Theory]
    [InlineData("Sign out", PowerAction.SignOut)]
    [InlineData("Sleep", PowerAction.Sleep)]
    [InlineData("Restart", PowerAction.Restart)]
    [InlineData("Shut down", PowerAction.ShutDown)]
    public void Power_Item_ClosesThenRunsItsAction(string label, PowerAction action)
    {
        _vm.TogglePower();
        Run(label);

        Assert.False(_vm.IsOpen);
        Assert.Equal([$"power {action}"], _actions.Calls);
    }

    [Fact]
    public void Power_FromAnOpenMenu_ReplacesIt()
    {
        _vm.OpenForApp(On("all", Shortcut));
        _vm.TogglePower();
        Assert.Equal(PopupKind.Power, _vm.Kind);
        Assert.Null(_vm.Opener);
    }

    // ---- Esc order ------------------------------------------------------------------------------------------------------

    [Fact]
    public void Escape_ClosesThePopupFirst_ThenReportsNothingOpen()
    {
        Assert.False(_vm.HandleEscape()); // nothing open: the panel closes

        _vm.OpenForApp(On("pinned", Shortcut));
        Assert.True(_vm.HandleEscape());
        Assert.False(_vm.IsOpen);
        Assert.False(_vm.HandleEscape());
    }

    [Fact]
    public void Escape_InRename_CancelsTheRename_NotBackToTheMenu()
    {
        _vm.OpenForApp(On("pinned", Shortcut));
        Run("Rename");
        Rename.Text = "Typed";

        Assert.True(_vm.HandleEscape());
        Assert.False(_vm.IsOpen);
        Assert.False(_actions.State.HasRename(Shortcut.AppId));
        Assert.False(_vm.HandleEscape());
        Assert.Equal([PopupChange.Opened, PopupChange.Replaced, PopupChange.Closed], _changes);
    }

    [Fact]
    public void Escape_ClosesThePowerMenu()
    {
        _vm.TogglePower();
        Assert.True(_vm.HandleEscape());
        Assert.False(_vm.IsPowerOpen);
    }

    [Fact]
    public void Opener_IsTheItem_UntilClosed()
    {
        var item = On("new", Shortcut);
        PopupChange? seen = null;
        object? openerWhenClosed = null;
        _vm.Changed += c =>
        {
            seen = c;
            if (c == PopupChange.Closed)
                openerWhenClosed = _vm.Opener;
        };

        _vm.OpenForApp(item);
        Assert.Same(item, _vm.Opener);
        _vm.Close();

        Assert.Equal(PopupChange.Closed, seen);
        Assert.Same(item, openerWhenClosed); // the view returns focus to it
        Assert.Null(_vm.Opener);
    }
}
