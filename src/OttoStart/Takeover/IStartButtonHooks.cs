namespace OttoStart.Takeover;

/// <summary>Installed low-level hooks (<see cref="StartButtonHooks"/>); disposing removes them. Tests use a fake.</summary>
public interface IStartButtonHooks : IDisposable
{
}
