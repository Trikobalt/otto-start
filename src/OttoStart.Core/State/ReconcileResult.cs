namespace OttoStart.Core.State;

/// <summary>
/// The outcome of <see cref="StartState.Reconcile"/>: whether the state changed (save it), and the
/// appIds whose state was purged because they had been missing for the grace period.
/// </summary>
public sealed record ReconcileResult(bool Changed, IReadOnlyList<string> Purged);
