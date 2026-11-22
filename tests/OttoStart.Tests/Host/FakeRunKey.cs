using OttoStart.Host;

namespace OttoStart.Tests.Host;

public sealed class FakeRunKey : IRunKey
{
    public Dictionary<string, string> Values { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, byte[]> Approvals { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Exception? FailWith { get; set; }

    public string? GetValue(string name) => Values.GetValueOrDefault(name);

    public void SetValue(string name, string value)
    {
        if (FailWith is not null)
            throw FailWith;
        Values[name] = value;
    }

    public void DeleteValue(string name)
    {
        if (FailWith is not null)
            throw FailWith;
        Values.Remove(name);
    }

    public byte[]? GetApproval(string name) => Approvals.GetValueOrDefault(name);

    public void DeleteApproval(string name)
    {
        if (FailWith is not null)
            throw FailWith;
        Approvals.Remove(name);
    }
}