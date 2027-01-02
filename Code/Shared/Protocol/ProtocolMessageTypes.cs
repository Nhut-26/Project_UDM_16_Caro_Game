
namespace Shared.Protocol;

public static class ProtocolMessageTypes
{
    // Authentication
    public const string LoginRequest = "LOGIN_REQUEST";
    public const string LoginResponse = "LOGIN_RESPONSE";

    public const string RegisterRequest = "REGISTER_REQUEST";
    public const string RegisterResponse = "REGISTER_RESPONSE";

    // Room management
    public const string CreateRoomRequest = "CREATE_ROOM_REQUEST";
    public const string CreateRoomResponse = "CREATE_ROOM_RESPONSE";

    public const string JoinRoomRequest = "JOIN_ROOM_REQUEST";
    public const string JoinRoomResponse = "JOIN_ROOM_RESPONSE";

    public const string LeaveRoomRequest = "LEAVE_ROOM_REQUEST";
    public const string LeaveRoomResponse = "LEAVE_ROOM_RESPONSE";

    // Game
    public const string ReadyRequest = "READY_REQUEST";
    public const string ReadyResponse = "READY_RESPONSE";

    public const string MoveRequest = "MOVE_REQUEST";
    public const string MoveResponse = "MOVE_RESPONSE";

    // Server events
    public const string GameStarted = "GAME_STARTED";
    public const string OpponentMoved = "OPPONENT_MOVED";
    public const string GameOver = "GAME_OVER";
    public const string PlayerDisconnected = "PLAYER_DISCONNECTED";

    // Error
    public const string Error = "ERROR";
}
