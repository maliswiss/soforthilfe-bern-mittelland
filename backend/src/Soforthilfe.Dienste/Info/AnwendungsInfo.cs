namespace Soforthilfe.Dienste.Info;

/// <summary>
/// Name und Version der Anwendung; Instanz ist der Name der antwortenden Instanz (INSTANZ), sonst null.
/// </summary>
public sealed record AnwendungsInfo(string Name, string Version, string? Instanz);
