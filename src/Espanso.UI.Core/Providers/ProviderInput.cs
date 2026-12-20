using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Espanso.UI.Core.Cli;

namespace Espanso.UI.Core.Providers;

/// <summary>A request from espanso that can't be handled. The message is meant for its log.</summary>
public sealed class ProviderException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Reads the requests of espanso's UI protocol.</summary>
public static class ProviderInput
{
    /// <summary>The highest version of the protocol this UI understands.</summary>
    public const int SupportedProtocolVersion = 1;

    /// <summary>Reads the whole input of a request, as UTF-8.</summary>
    public static string Read(ProviderRequest request)
    {
        try
        {
            using var stream = request.Input == ProviderRequest.Stdin
                ? Console.OpenStandardInput()
                : OpenFile(request.Input ?? throw new ProviderException("missing input"));
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ProviderException($"unable to read the input: {e.Message}", e);
        }
    }

    // espanso can be writing the file, when it is its log.
    private static FileStream OpenFile(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    public static T Parse<T>(string json, JsonTypeInfo<T> type)
        where T : class, IProtocolRequest
    {
        T? request;
        try
        {
            request = JsonSerializer.Deserialize(json, type);
        }
        catch (JsonException e)
        {
            throw new ProviderException($"invalid request: {e.Message}", e);
        }

        if (request is null)
        {
            throw new ProviderException("invalid request: it is null");
        }

        if (request.ProtocolVersion > SupportedProtocolVersion)
        {
            throw new ProviderException(
                $"unsupported protocol version {request.ProtocolVersion}, the highest supported is {SupportedProtocolVersion}");
        }

        return request;
    }
}

/// <summary>
/// A request. Its optional properties need a setter: with <c>init</c>, the JSON source generator
/// replaces their default values when the request doesn't have them.
/// </summary>
public interface IProtocolRequest
{
    int ProtocolVersion { get; }
}
