using System.Windows;
using System.Windows.Controls;
using OttoStart.ViewModels;

namespace OttoStart.Panel;

/// <summary>
/// Picks the All list's row template by kind: a folder row for <see cref="AllFolderViewModel"/>, a top-level app row for
/// anything else (<see cref="ListAppViewModel"/>). Folders and apps share one A→Z list (DECISIONS 2026-10-17).
/// </summary>
public sealed class AllRowTemplateSelector : DataTemplateSelector
{
    public DataTemplate? FolderTemplate { get; set; }

    public DataTemplate? AppTemplate { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) =>
        item is AllFolderViewModel ? FolderTemplate : AppTemplate;
}
