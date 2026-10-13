namespace OttoStart.Host;

/// <summary>One variable from a registry environment key: its raw value and whether it is REG_EXPAND_SZ.</summary>
public sealed record EnvironmentVariable(string Name, string Value, bool Expand);
