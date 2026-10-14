using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Panel;
using OttoStart.ViewModels;

namespace OttoStart.Tests.Panel;

/// <summary>DECISIONS 2026-10-13 "Power menu activation rules (safety)".</summary>
public class MenuInputTests
{
    private sealed class FakeActions : IPopupActions
    {
        public List<PowerAction> PowerCalls { get; } = [];

        public StartState State { get; } = new();

        public bool CanEditState => true;

        public bool ChangeState(Func<StartState, bool> change) => change(State);

        public bool CanRunAsAdministrator(AppEntry app) => true;

        public bool CanOpenFileLocation(AppEntry app) => true;

        public Task RunAsAdministratorAsync(AppEntry app) => Task.CompletedTask;

        public Task OpenFileLocationAsync(AppEntry app) => Task.CompletedTask;

        public void Power(PowerAction action) => PowerCalls.Add(action);
    }

    private readonly FakeActions _actions = new();
    private readonly PopupViewModel _popups;
    private readonly MenuInput _input;
    private string _search = "";

    public MenuInputTests()
    {
        _popups = new PopupViewModel(_actions);
        _input = new MenuInput(() => _popups.IsPowerOpen);
    }

    private MenuItemViewModel Item(string label) => ((PopupMenuViewModel)_popups.Content!).Find(label)!;

    private void OpenPower()
    {
        Assert.True(_popups.TogglePower());
        _input.Opened();
    }

    /// <summary>
    /// What PopupWindow and PopupController do with one typed character: the key-down decision (an Activate runs the
    /// focused item), then the text decision (RouteToSearch closes the menu and types into the search field). Once the menu
    /// is closed, keys go to the search field.
    /// </summary>
    private void Type(char c, object? focused)
    {
        if (!_popups.IsOpen)
        {
            _search += c;
            return;
        }

        // As in WPF: a handled key-down produces no text.
        var key = c == ' ' ? MenuKey.Space : MenuKey.Other;
        var action = _input.KeyDown(key, focused);
        if (action == MenuInputAction.Activate)
            ((MenuItemViewModel)focused!).Command.Execute(null);
        if (action == MenuInputAction.RouteToSearch)
        {
            _popups.Close();
            _search += c;
            return;
        }

        if (action != MenuInputAction.NotHandled)
            return;
        if (_input.Text(c.ToString()) == MenuInputAction.RouteToSearch)
        {
            _popups.Close();
            _search += c;
        }
    }

    [Fact]
    public void ReviewerScenario_HoverShutDown_MoveAway_TypeVisualStudio_NoPowerCall_TextGoesToSearch()
    {
        OpenPower();
        _input.Hovered(Item(PopupViewModel.ShutDownLabel)); // hover never moves keyboard focus: nothing is focused
        _input.Hovered(Item(PopupViewModel.RestartLabel));

        foreach (var c in "visual studio")
            Type(c, focused: null);

        Assert.Empty(_actions.PowerCalls);
        Assert.False(_popups.IsOpen);
        Assert.Equal("visual studio", _search);
    }

    [Fact]
    public void Hover_NeverArmsEnter()
    {
        OpenPower();
        var shutDown = Item(PopupViewModel.ShutDownLabel);
        _input.Hovered(shutDown);
        Assert.Null(_input.KeyboardItem);
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, null));
    }

    [Fact]
    public void Enter_RunsOnlyAnItemReachedByTheArrowKeys()
    {
        OpenPower();
        var sleep = Item(PopupViewModel.SleepLabel);
        var shutDown = Item(PopupViewModel.ShutDownLabel);

        // Focused some other way (a mouse press released elsewhere): Enter does nothing.
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, shutDown));

        Assert.Equal(MenuInputAction.Move, _input.KeyDown(MenuKey.Down, null));
        _input.FocusedByKeyboard(sleep);
        Assert.Equal(MenuInputAction.Activate, _input.KeyDown(MenuKey.Enter, sleep));
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, shutDown)); // not the arrow-reached item
    }

    [Fact]
    public void Space_NeverRunsAMenuItem_EvenOneReachedByArrows()
    {
        OpenPower();
        var shutDown = Item(PopupViewModel.ShutDownLabel);
        _input.FocusedByKeyboard(shutDown);

        Assert.Equal(MenuInputAction.RouteToSearch, _input.KeyDown(MenuKey.Space, shutDown));
        Type(' ', shutDown);

        Assert.Empty(_actions.PowerCalls);
        Assert.False(_popups.IsOpen);
        Assert.Equal(" ", _search);
    }

    [Fact]
    public void AnyTextInThePowerMenu_ClosesItAndGoesToSearch_ControlCharactersDont()
    {
        OpenPower();
        Assert.Equal(MenuInputAction.NotHandled, _input.Text("\r"));
        Assert.Equal(MenuInputAction.NotHandled, _input.Text("\u001b"));
        Assert.Equal(MenuInputAction.RouteToSearch, _input.Text("a"));
        Assert.Equal(MenuInputAction.RouteToSearch, _input.Text("é"));
    }

    [Fact]
    public void TextInOtherPopups_IsNotRouted()
    {
        Assert.Equal(MenuInputAction.NotHandled, _input.Text("a")); // nothing open
        _popups.OpenForApp(new ListAppViewModel(new AppEntry { AppId = "x", Name = "X", InstallDate = default }, "X", false, 28, 1,
            (a, d, s) => new OttoStart.Icons.AppIcon(a.AppId, 28), _ => { }));
        Assert.Equal(MenuInputAction.NotHandled, _input.Text("a"));
    }

    [Fact]
    public void ReopeningForgetsTheKeyboardItem()
    {
        OpenPower();
        var sleep = Item(PopupViewModel.SleepLabel);
        _input.FocusedByKeyboard(sleep);
        _popups.Close();
        OpenPower();
        Assert.Null(_input.KeyboardItem);
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, sleep));
    }

    [Fact]
    public void DisabledItem_ReachedByArrows_IsNotRun()
    {
        var disabled = new MenuItemViewModel("PinGlyph", "X", () => throw new InvalidOperationException(), isEnabled: false);
        _input.FocusedByKeyboard(disabled);
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, disabled));
    }

    [Fact]
    public void RenameForm_KeysAreNotMenuMatters()
    {
        var textBox = new object(); // the rename box or one of its buttons
        Assert.Equal(MenuInputAction.NotHandled, _input.KeyDown(MenuKey.Enter, textBox));
        Assert.Equal(MenuInputAction.NotHandled, _input.KeyDown(MenuKey.Space, textBox));
        Assert.Equal(MenuInputAction.NotHandled, _input.KeyDown(MenuKey.Down, textBox));
    }

    [Fact]
    public void SpaceFirst_InThePowerMenu_ClosesItAndGoesToSearch()
    {
        OpenPower();
        Assert.Equal(MenuInputAction.RouteToSearch, _input.KeyDown(MenuKey.Space, null));
        foreach (var c in " visual")
            Type(c, focused: null);

        Assert.Empty(_actions.PowerCalls);
        Assert.False(_popups.IsOpen);
        Assert.Equal(" visual", _search);
    }

    [Fact]
    public void SpaceOnAnArrowFocusedPowerItem_RoutesToSearch_NeverActivates()
    {
        OpenPower();
        var shutDown = Item(PopupViewModel.ShutDownLabel);
        _input.FocusedByKeyboard(shutDown);
        Assert.Equal(MenuInputAction.RouteToSearch, _input.KeyDown(MenuKey.Space, shutDown));
    }

    [Fact]
    public void SpaceInOtherMenus_IsSwallowed()
    {
        _popups.OpenForApp(new ListAppViewModel(new AppEntry { AppId = "x", Name = "X", InstallDate = default }, "X", false, 28, 1,
            (a, d, s) => new OttoStart.Icons.AppIcon(a.AppId, 28), _ => { }));
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Space, null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void PowerMenu_NeverArmsAnItemOnOpen_WhateverTheKeyboardFlag(bool fromKeyboard)
    {
        OpenPower();
        Assert.False(_input.ShouldArmFirstItem(fromKeyboard));
        Assert.Null(_input.KeyboardItem);
    }

    [Fact]
    public void AppMenu_ArmsTheFirstItem_OnlyWhenOpenedFromTheKeyboard()
    {
        _popups.OpenForApp(new ListAppViewModel(new AppEntry { AppId = "x", Name = "X", InstallDate = default }, "X", false, 28, 1,
            (a, d, s) => new OttoStart.Icons.AppIcon(a.AppId, 28), _ => { }));
        Assert.True(_input.ShouldArmFirstItem(true));
        Assert.False(_input.ShouldArmFirstItem(false));
    }

    // ---- step 13: the power button is focusable (Tab), and Enter or Space on it opens the menu --------------------------

    /// <summary>What PopupController does when the focused ⏻ is pressed by the keyboard: the power menu opens, and
    /// FocusInitial asks whether to arm the first item (it passes "opened from the keyboard" = true).</summary>
    private object? OpenPowerFromFocusedButton()
    {
        OpenPower();
        // PopupWindow.FocusInitial: an item is focused (and armed) only if ShouldArmFirstItem; otherwise the popup itself.
        return _input.ShouldArmFirstItem(openedFromKeyboard: true) ? Item("Sign out") : null;
    }

    [Fact]
    public void FocusedPowerButton_Enter_OpensWithNothingArmed_HeldEnterRunsNothing()
    {
        var focused = OpenPowerFromFocusedButton();
        Assert.Null(focused);
        // Auto-repeat of the Enter that opened it lands in the menu: nothing focused → swallowed, nothing runs.
        for (var i = 0; i < 5; i++)
            Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, focused));
        Assert.Empty(_actions.PowerCalls);
        Assert.True(_popups.IsPowerOpen);
    }

    [Fact]
    public void FocusedPowerButton_SpaceTwice_SecondSpaceGoesToSearch_NothingRuns()
    {
        var focused = OpenPowerFromFocusedButton();
        Type(' ', focused);
        Assert.False(_popups.IsOpen);
        Assert.Equal(" ", _search);
        Assert.Empty(_actions.PowerCalls);
    }

    [Fact]
    public void FocusedPowerButton_OnlyArrowThenEnterRunsAnItem()
    {
        var focused = OpenPowerFromFocusedButton();
        // Enter first: nothing. Then Down reaches "Sign out", and only then Enter runs it (FakePower: never the real one).
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, focused));
        Assert.Equal(MenuInputAction.Move, _input.KeyDown(MenuKey.Down, focused));
        var signOut = Item("Sign out");
        _input.FocusedByKeyboard(signOut);
        Assert.NotEqual(MenuInputAction.Activate, _input.KeyDown(MenuKey.Space, signOut)); // Space never runs it
        Assert.Equal(MenuInputAction.Activate, _input.KeyDown(MenuKey.Enter, signOut));   // decision only; not executed here
    }

    [Fact]
    public void FocusedPowerButton_EscThenReopen_ForgetsTheArrowItem()
    {
        var focused = OpenPowerFromFocusedButton();
        _input.FocusedByKeyboard(Item("Restart"));
        Assert.True(_popups.HandleEscape());
        Assert.False(_popups.IsOpen);

        focused = OpenPowerFromFocusedButton();
        Assert.Null(focused);
        // Focus is on the popup itself after reopening; Enter with the old item as focus target is not armed either.
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, focused));
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, Item("Restart")));
        Assert.Empty(_actions.PowerCalls);
    }

    [Fact]
    public void FocusedPowerButton_TypingClosesTheMenuIntoSearch()
    {
        var focused = OpenPowerFromFocusedButton();
        foreach (var c in "notepad")
            Type(c, focused);
        Assert.False(_popups.IsOpen);
        Assert.Equal("notepad", _search);
        Assert.Empty(_actions.PowerCalls);
    }

    // ---- Tab in popup menus (DECISIONS "Tab inside popup menus") -------------------------------------------------------

    [Fact]
    public void Tab_IsSwallowedInThePowerMenu_AndArmsNothing()
    {
        OpenPower();
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Tab, null));
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Tab, Item("Sign out")));
        Assert.Null(_input.KeyboardItem);
        // Enter afterwards still runs nothing.
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Enter, null));
        Assert.Empty(_actions.PowerCalls);
    }

    [Fact]
    public void Tab_IsSwallowedInTheAppMenu_TheArrowItemStaysArmed()
    {
        _popups.OpenForApp(new ListAppViewModel(new AppEntry { AppId = "a", Name = "A", InstallDate = default }, "A", false, 28, 1,
            (a, d, s) => new OttoStart.Icons.AppIcon(a.AppId, 28), _ => { }));
        _input.Opened();
        var pin = Item("Pin to Start");
        _input.FocusedByKeyboard(pin);
        Assert.Equal(MenuInputAction.Swallow, _input.KeyDown(MenuKey.Tab, pin));
        Assert.Same(pin, _input.KeyboardItem);
    }

    [Fact]
    public void Tab_InTheRenameForm_MovesBetweenItsControls()
    {
        Assert.Equal(MenuInputAction.NotHandled, _input.KeyDown(MenuKey.Tab, new object()));
    }
}
