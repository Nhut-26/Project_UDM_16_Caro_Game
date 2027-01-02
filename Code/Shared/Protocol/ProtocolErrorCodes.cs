
namespace Shared.Protocol;

public static class ProtocolErrorCodes
{
    public const string InvalidFrame = "INVALID_FRAME";

    public const string FrameTooLarge = "FRAME_TOO_LARGE";

    public const string InvalidJson = "INVALID_JSON";

    public const string InvalidEnvelope = "INVALID_ENVELOPE";

    public const string UnsupportedVersion = "UNSUPPORTED_VERSION";

    public const string UnknownMessageType = "UNKNOWN_MESSAGE_TYPE";

    public const string InternalServerError = "INTERNAL_SERVER_ERROR";
}
