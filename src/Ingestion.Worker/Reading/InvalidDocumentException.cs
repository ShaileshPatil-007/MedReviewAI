namespace Ingestion.Worker.Reading;

/// <summary>
/// The document itself is bad, so trying again cannot help. The worker sends the message
/// straight to the dead-letter queue instead of retrying it.
/// </summary>
public sealed class InvalidDocumentException(string message, Exception? innerException = null)
    : Exception(message, innerException);