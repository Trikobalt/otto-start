using OttoStart.Core.Inventory;
using OttoStart.Icons;

namespace OttoStart.ViewModels;

/// <summary>
/// Hands out app icons to view models: in the app <c>IconCache.Get(app, dipSize, dpiScale)</c>, which returns the
/// same <see cref="AppIcon"/> for the same app and pixel size; tests pass a fake.
/// </summary>
public delegate AppIcon IconProvider(AppEntry app, double dipSize, double dpiScale);
