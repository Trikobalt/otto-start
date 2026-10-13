using System.Text;
using System.Text.Json;
using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

public sealed class StateStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 12, 9, 30, 15, TimeSpan.Zero);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "OttoStartTests", Guid.NewGuid().ToString("N"));
    private readonly FakeClock _clock = new(T0);

    public StateStoreTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string StatePath => Path.Combine(_dir, "OttoStart", "state.json");

    private StateStore Store() => new(StatePath, _clock) { RetryDelay = TimeSpan.FromMilliseconds(10) };

    private string TempPath => StatePath + ".tmp";

    private void WriteState(string json)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, json);
    }

    private string[] OtherFiles() =>
        Directory.GetFiles(Path.GetDirectoryName(StatePath)!).Where(f => f != StatePath).Select(Path.GetFileName).ToArray()!;

    [Fact]
    public void DefaultPath_IsUnderLocalAppData()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OttoStart", "state.json");

        Assert.Equal(expected, StateStore.DefaultPath);
    }

    [Fact]
    public void MissingFile_IsEmptyState()
    {
        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Missing, result.Status);
        Assert.Empty(result.State.Pinned);
        Assert.Null(result.BackupPath);
        Assert.False(Directory.Exists(Path.GetDirectoryName(StatePath)));
    }

    [Fact]
    public void Save_CreatesTheFolder_AndRoundTripsEverything()
    {
        var folder = NamedFolder("Office", @"c:\program files\otto\sheets.exe", "Microsoft.Editor_8wekyb3d8bbwe!App");
        var app = A("Microsoft.MicrosoftEdge.Stable_8wekyb3d8bbwe!App");
        var firstSeen = new DateTimeOffset(2026, 10, 1, 8, 0, 0, TimeSpan.FromHours(2));
        var state = new StartState([app, folder],
            renames: [new(@"c:\program files\otto\mail.exe", "Inbox")],
            launched: [@"c:\program files\otto\podcasts.exe --flag"],
            firstSeen: [new("a", firstSeen)],
            missingSince: [new("b", T0)],
            dismissedNew: [@"c:\program files\otto\unpinned.exe"]);

        Assert.True(Store().Save(state));
        var loaded = Store().Load();

        Assert.Equal(StateLoadStatus.Loaded, loaded.Status);
        var s = loaded.State;
        Assert.Equal(Layout(state), Layout(s));
        Assert.Equal([app.Key, folder.Key], s.Pinned.Select(e => e.Key));
        Assert.Equal("Inbox", s.Renames[@"C:\Program Files\Otto\Mail.exe"]);
        Assert.True(s.IsLaunched(@"c:\program files\otto\podcasts.exe --flag"));
        Assert.Equal(firstSeen, s.FirstSeen["a"]);
        Assert.Equal(T0, s.MissingSince["b"]);
        Assert.Equal(state.DismissedNew.Order(), s.DismissedNew.Order());
        Assert.Contains(@"C:\Program Files\Otto\Unpinned.exe", s.DismissedNew);
        Assert.Empty(OtherFiles());
    }

    [Fact]
    public void SavedJson_FollowsTheSchema_PlusFirstSeenAndMissingSince()
    {
        var folder = F("x", "y");
        var state = new StartState([A("a"), folder], firstSeen: [new("x", T0)]);

        Store().Save(state);

        using var json = JsonDocument.Parse(File.ReadAllBytes(StatePath));
        var root = json.RootElement;
        Assert.Equal(["version", "pinned", "renames", "launched", "dismissedNew", "firstSeen", "missingSince"],
            root.EnumerateObject().Select(p => p.Name));
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        var pinned = root.GetProperty("pinned");
        Assert.Equal("app", pinned[0].GetProperty("type").GetString());
        Assert.Equal("a", pinned[0].GetProperty("appId").GetString());
        Assert.Equal("folder", pinned[1].GetProperty("type").GetString());
        Assert.Equal(folder.Key.ToString(), pinned[1].GetProperty("key").GetString());
        Assert.Equal("Folder", pinned[1].GetProperty("name").GetString());
        Assert.Equal(["x", "y"], pinned[1].GetProperty("items").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("2026-10-12T09:30:15+00:00", root.GetProperty("firstSeen").GetProperty("x").GetString());
    }

    [Fact]
    public void Save_ReplacesAnExistingFile_AndLeavesNoTempFile()
    {
        var store = Store();
        var state = new StartState();
        state.Pin("a");
        store.Save(state);

        state.Pin("b");
        Assert.True(store.Save(state));

        Assert.Equal("a b", Layout(Store().Load().State));
        Assert.Empty(OtherFiles());
    }

    [Fact]
    public void Save_WhenTheFileIsLocked_FailsWithoutThrowing_AndKeepsTheOldFile()
    {
        var store = Store();
        var state = new StartState();
        state.Pin("a");
        store.Save(state);
        var before = File.ReadAllBytes(StatePath);
        state.Pin("b");

        using (new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.False(store.Save(state));

        Assert.Equal(before, File.ReadAllBytes(StatePath));
        Assert.Empty(OtherFiles());
        Assert.True(store.Save(state));
    }

    [Fact]
    public void TheSchemaExample_Loads()
    {
        WriteState("""
            {
              "version": 1,
              "pinned": [
                { "key": "0b5f6a4e-1c1d-4f35-9a5b-0d0a8b3c1e01", "type": "app", "appId": "Microsoft.MicrosoftEdge.Stable_8wekyb3d8bbwe!App" },
                { "key": "7d2c1f30-8f0a-4a8e-b3f1-55f0a7c4e902", "type": "folder", "name": "Office",
                  "items": ["C:\\Program Files\\Otto\\Sheets\\Sheets.exe", "C:\\Program Files\\Otto\\Editor\\Editor.exe"] }
              ],
              "renames": { "C:\\Program Files\\Otto\\Mail\\Mail.exe": "Inbox" },
              "launched": ["C:\\Program Files\\Otto\\Podcasts\\Podcasts.exe"]
            }
            """);

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Loaded, result.Status);
        Assert.Equal(@"Microsoft.MicrosoftEdge.Stable_8wekyb3d8bbwe!App Office[C:\Program Files\Otto\Sheets\Sheets.exe,C:\Program Files\Otto\Editor\Editor.exe]",
            Layout(result.State));
        Assert.Equal(Guid.Parse("7d2c1f30-8f0a-4a8e-b3f1-55f0a7c4e902"), result.State.Pinned[1].Key);
        Assert.Equal("Inbox", result.State.Renames[@"c:\program files\otto\mail\mail.exe"]);
        Assert.Single(result.State.Launched);
        Assert.Empty(result.State.FirstSeen);
    }

    [Fact]
    public void BadEntries_AreDroppedOrRepaired_TheRestLoads()
    {
        WriteState("""
            // hand-edited
            {
              "version": 1,
              "allFoldersOpen": { "Productivity": true },
              "pinned": [
                { "key": "not-a-guid", "type": "app", "appId": "a" },
                { "type": "app" },
                { "key": "7d2c1f30-8f0a-4a8e-b3f1-55f0a7c4e902", "type": "widget", "appId": "w" },
                { "type": "folder", "name": "One", "items": ["b"] },
                { "type": "folder", "name": "Nested", "items": ["c", { "type": "folder", "items": ["x", "y"] }, "d", 5] },
                "junk",
                { "type": "app", "appId": "A" },
              ],
              "renames": { "a": "", "c": 5, "d": "Dee" },
              "launched": ["a", 3, null],
              "dismissedNew": ["z", 4],
              "firstSeen": { "a": "2026-10-01T08:00:00Z", "b": "yesterday", "c": 7 },
              "missingSince": null
            }
            """);

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Loaded, result.Status);
        var s = result.State;
        Assert.Equal("a b Nested[c,d]", Layout(s));
        Assert.DoesNotContain(s.Pinned, e => e.Key == Guid.Empty);
        Assert.Equal(["d"], s.Renames.Keys);
        Assert.Equal(["a"], s.Launched);
        // "z" plus every pinned app.
        Assert.Equal(["a", "b", "c", "d", "z"], s.DismissedNew.Order());
        Assert.Equal(["a"], s.FirstSeen.Keys);
        Assert.Empty(s.MissingSince);
    }

    [Fact]
    public void AByteOrderMark_IsAccepted()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(StatePath, """{ "version": 1, "pinned": [ { "type": "app", "appId": "a" } ] }""",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Loaded, result.Status);
        Assert.Equal("a", Layout(result.State));
    }

    [Theory]
    [InlineData("this is not json")]
    [InlineData("")]
    [InlineData("{ \"version\": 1, \"pinned\": [")]
    [InlineData("[]")]
    [InlineData("{ }")]
    [InlineData("{ \"version\": \"1\" }")]
    [InlineData("{ \"version\": 0 }")]
    [InlineData("{ \"version\": 1.5 }")]
    [InlineData("{ \"version\": 1, \"pinned\": {} }")]
    [InlineData("{ \"version\": 1, \"renames\": [] }")]
    [InlineData("{ \"version\": 1, \"launched\": \"a\" }")]
    [InlineData("{ \"version\": 1, \"firstSeen\": [] }")]
    [InlineData("{ \"version\": 1, \"dismissedNew\": {} }")]
    // Strings the parser can't decode (escaped lone surrogates): GetString throws, not JsonException.
    [InlineData("{ \"version\": 1, \"renames\": { \"a\": \"x\\uD800\" } }")]
    [InlineData("{ \"version\": 1, \"pinned\": [ { \"type\": \"app\", \"appId\": \"c:\\\\x\\uDC00.exe\" } ] }")]
    [InlineData("{ \"version\": 1, \"renames\": { \"\\uD800\": \"x\" } }")]
    [InlineData("{ \"version\": 1, \"launched\": [ \"\\uDC00\" ] }")]
    public void CorruptFile_IsMovedAside_AndTheStateStartsEmpty(string content)
    {
        WriteState(content);

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Corrupt, result.Status);
        Assert.Empty(result.State.Pinned);
        Assert.Equal(StatePath + ".bad-20261012-093015", result.BackupPath);
        Assert.Equal(content, File.ReadAllText(result.BackupPath!));
        Assert.False(File.Exists(StatePath));
    }

    [Fact]
    public void AfterACorruptFile_SavingWritesAFreshFile_AndKeepsTheBackup()
    {
        WriteState("garbage");
        var store = Store();
        var result = store.Load();
        result.State.Pin("a");

        Assert.True(store.CanSave);
        Assert.True(store.Save(result.State));

        Assert.Equal("a", Layout(Store().Load().State));
        Assert.Equal("garbage", File.ReadAllText(result.BackupPath!));
    }

    [Fact]
    public void RepeatedBackupsAtTheSameTime_GetDistinctNames()
    {
        WriteState("garbage 1");
        var first = Store().Load().BackupPath;
        WriteState("garbage 2");
        var second = Store().Load().BackupPath;

        Assert.Equal(StatePath + ".bad-20261012-093015-2", second);
        Assert.Equal("garbage 1", File.ReadAllText(first!));
        Assert.Equal("garbage 2", File.ReadAllText(second!));
    }

    [Fact]
    public void NewerVersion_IsMovedAside_NotOverwritten()
    {
        const string content = """{ "version": 2, "pinned": "a new format" }""";
        WriteState(content);

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.NewerVersion, result.Status);
        Assert.Empty(result.State.Pinned);
        Assert.Equal(content, File.ReadAllText(result.BackupPath!));
        Assert.False(File.Exists(StatePath));
    }

    [Fact]
    public void NonAsciiAppIds_RoundTripExactly()
    {
        var state = new StartState();
        state.Pin(@"c:\spiele\😀 zürich.exe");
        state.RenameApp(@"c:\spiele\😀 zürich.exe", "Z", "Zürich 😀");

        Store().Save(state);
        var loaded = Store().Load().State;

        Assert.True(loaded.IsPinned(@"c:\spiele\😀 zürich.exe"));
        Assert.Equal("Zürich 😀", loaded.Renames[@"c:\spiele\😀 zürich.exe"]);
    }

    [Fact]
    public void InvalidUtf8_IsCorrupt()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllBytes(StatePath, [.. "{ \"version\": 1, \"launched\": [\""u8, 0xC3, 0x28, .. "\"] }"u8]);

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Corrupt, result.Status);
        Assert.False(File.Exists(StatePath));
    }

    [Fact]
    public void InterruptedSave_IsRecoveredFromTheTempFile()
    {
        // state.json is gone and the temp file of a save is the only copy.
        var state = new StartState();
        state.Pin("a");
        Store().Save(state);
        File.Move(StatePath, TempPath);

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.RecoveredFromTemp, result.Status);
        Assert.Equal("a", Layout(result.State));
        Assert.True(File.Exists(StatePath));
        Assert.False(File.Exists(TempPath));
        Assert.Equal("a", Layout(Store().Load().State));
    }

    [Fact]
    public void AGarbageTempFile_WithNoStateFile_IsIgnored()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StatePath)!);
        File.WriteAllText(TempPath, "{ half-writ");

        var result = Store().Load();

        Assert.Equal(StateLoadStatus.Missing, result.Status);
        Assert.Empty(result.State.Pinned);
    }

    [Fact]
    public void AStaleTempFile_IsIgnoredWhenStateJsonExists()
    {
        var state = new StartState();
        state.Pin("a");
        Store().Save(state);
        File.WriteAllText(TempPath, """{ "version": 1, "pinned": [ { "type": "app", "appId": "stale" } ] }""");

        Assert.Equal("a", Layout(Store().Load().State));
    }

    [Fact]
    public void FailedSave_WithNoStateFile_KeepsTheTempFile()
    {
        // The rename into place fails (a folder is in the way) while no state.json exists: the temp
        // file may be the only copy, so it must survive, and the next load recovers it.
        Directory.CreateDirectory(StatePath);
        var state = new StartState();
        state.Pin("a");

        Assert.False(Store().Save(state));
        Assert.True(File.Exists(TempPath));

        Directory.Delete(StatePath);
        var result = Store().Load();
        Assert.Equal(StateLoadStatus.RecoveredFromTemp, result.Status);
        Assert.Equal("a", Layout(result.State));
    }

    [Fact]
    public async Task BrieflyLockedFile_IsRetried_AndLoads()
    {
        WriteState("""{ "version": 1, "pinned": [ { "type": "app", "appId": "a" } ] }""");
        var store = new StateStore(StatePath, _clock) { RetryDelay = TimeSpan.FromMilliseconds(100) };
        var stream = new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.None);
        var release = Task.Delay(150).ContinueWith(_ => stream.Dispose());

        var result = store.Load();
        await release;

        Assert.Equal(StateLoadStatus.Loaded, result.Status);
        Assert.Equal("a", Layout(result.State));
        Assert.True(store.CanSave);
    }

    [Fact]
    public void AfterUnreadable_ALaterLoadThatSucceeds_ReenablesSaving()
    {
        WriteState("""{ "version": 1, "pinned": [ { "type": "app", "appId": "a" } ] }""");
        var store = Store();
        using (new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(StateLoadStatus.Unreadable, store.Load().Status);
            Assert.False(store.Save(new StartState()));
        }

        var result = store.Load();

        Assert.Equal(StateLoadStatus.Loaded, result.Status);
        Assert.True(store.CanSave);
        result.State.Pin("b");
        Assert.True(store.Save(result.State));
        Assert.Equal("a b", Layout(Store().Load().State));
    }

    [Fact]
    public void LockedFile_IsUnreadable_AndSavingIsDisabled()
    {
        WriteState("""{ "version": 1, "pinned": [ { "type": "app", "appId": "a" } ] }""");
        var before = File.ReadAllBytes(StatePath);
        var store = Store();

        StateLoadResult result;
        using (new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.None))
            result = store.Load();

        Assert.Equal(StateLoadStatus.Unreadable, result.Status);
        Assert.Empty(result.State.Pinned);
        Assert.False(store.CanSave);
        result.State.Pin("b");
        Assert.False(store.Save(result.State));
        Assert.Equal(before, File.ReadAllBytes(StatePath));
    }

    [Fact]
    public void CorruptFileThatCannotBeMovedAside_IsUnreadable_AndSavingIsDisabled()
    {
        WriteState("garbage");
        var store = Store();

        StateLoadResult result;
        // Readable, but the open handle doesn't share delete access, so it can't be moved.
        using (new FileStream(StatePath, FileMode.Open, FileAccess.Read, FileShare.Read))
            result = store.Load();

        Assert.Equal(StateLoadStatus.Unreadable, result.Status);
        Assert.Null(result.BackupPath);
        Assert.False(store.CanSave);
        Assert.False(store.Save(result.State));
        Assert.Equal("garbage", File.ReadAllText(StatePath));
        Assert.Empty(OtherFiles());
    }
}
