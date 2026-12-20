namespace Espanso.UI.Core.Backend;

/// <summary>Something that espanso or its files don't let us do. The message is meant for the user.</summary>
public sealed class BackendException(string message, Exception? inner = null) : Exception(message, inner);
