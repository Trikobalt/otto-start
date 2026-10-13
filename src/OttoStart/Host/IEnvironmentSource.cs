namespace OttoStart.Host;

/// <summary>Reads the registry's environment variables. Tests use a fake.</summary>
public interface IEnvironmentSource
{
    /// <summary>The variables, or null if they could not all be read (then nothing should change).</summary>
    EnvironmentSnapshot? Read();
}
