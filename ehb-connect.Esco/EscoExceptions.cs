namespace ehb_connect.Esco
{
    /// <summary>The ESCO API could not deliver a response, even after retrying.</summary>
    public sealed class EscoApiException(string message, Exception? inner = null) : Exception(message, inner);

    /// <summary>An ESCO response is not in the shape we expect.</summary>
    public sealed class EscoFormatException(string message, Exception? inner = null) : Exception(message, inner);

    /// <summary>
    /// The download is not complete or not consistent. Nothing is written in that case:
    /// a partial download must never deactivate skills.
    /// </summary>
    public sealed class EscoIncompleteDownloadException(string message) : Exception(message);
}
