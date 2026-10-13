using System.ComponentModel;
using OttoStart.Actions;

namespace OttoStart.Tests.Actions;

/// <summary>Records power commands instead of running them. Tests must never use WindowsPowerActions.</summary>
public sealed class FakePower : IPowerActions
{
    public List<string> Calls { get; } = [];

    public bool Fail { get; set; }

    public void SignOut() => Record("signout");

    public void Sleep() => Record("sleep");

    public void Restart() => Record("restart");

    public void ShutDown() => Record("shutdown");

    private void Record(string call)
    {
        Calls.Add(call);
        if (Fail)
            throw new Win32Exception(5);
    }
}
