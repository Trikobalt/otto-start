namespace OttoStart.Panel;

/// <summary>What <see cref="StartupOpen"/> tells the app to do with the launcher's start-up open.</summary>
public enum StartupOpenAction
{
    /// <summary>Not ready yet (or already decided): do nothing now.</summary>
    Wait,

    /// <summary>Open the menu now.</summary>
    Open,

    /// <summary>Don't open: a click opened the menu meanwhile.</summary>
    SkipOpenedByClick,

    /// <summary>Don't open: another window took the foreground while Otto Start was starting.</summary>
    SkipForegroundChanged,
}
