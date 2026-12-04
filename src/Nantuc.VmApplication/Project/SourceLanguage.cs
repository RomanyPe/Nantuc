namespace Nantuc.VmApplication.Project;

/// <summary>
/// Перечисление языков
/// </summary>
public enum SourceLanguage
{
    /// <summary> Nanasm - ассемблерный язык для виртуальной машины </summary>
    Nanasm,
    /// <summary> Nantuc C - C подобный язык, очень близок к реальному C по сематике, но нет множества функций </summary>
    NantucC,
    /// <summary> язык неопределен </summary>
    None,
}
