using Server.Game;

namespace Server.Rooms
{
    public class GameRoom
    {
        public string RoomId { get; }
        public int BoardSize { get; }

        public string PlayerXSessionId { get; private set; }
        public string PlayerOSessionId { get; private set; }

        public GameState GameState { get; }

        public bool IsFull =>
            !string.IsNullOrEmpty(PlayerXSessionId)
            && !string.IsNullOrEmpty(PlayerOSessionId);

        public GameRoom(string roomId, int boardSize)
        {
            RoomId = roomId;
            BoardSize = boardSize;

            PlayerXSessionId = string.Empty;
            PlayerOSessionId = string.Empty;

            GameState = GameState.CreateInitialState(boardSize);
        }
        public Player AssignPlayerRoles(string sessionId)
        {
            if (string.IsNullOrWhiteSpace(sessionId))
            {
                throw new ArgumentException(
                    "SessionId không được để trống.",
                    nameof(sessionId));
            }

            if (PlayerXSessionId == sessionId ||
                PlayerOSessionId == sessionId)
            {
                throw new InvalidOperationException(
                    "Người chơi đã tham gia phòng.");
            }

            if (string.IsNullOrEmpty(PlayerXSessionId))
            {
                PlayerXSessionId = sessionId;
                return Player.X;
            }

            if (string.IsNullOrEmpty(PlayerOSessionId))
            {
                PlayerOSessionId = sessionId;
                return Player.O;
            }

            throw new InvalidOperationException(
                "Phòng đã đủ hai người chơi.");
        }
        public GameState GetInitialSnapshot()
        {
            return GameState;
        }
    }
}

