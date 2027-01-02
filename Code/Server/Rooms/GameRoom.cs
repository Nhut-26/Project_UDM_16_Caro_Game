
using System;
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
            if (string.IsNullOrWhiteSpace(roomId))
            {
                throw new ArgumentException(
                    "RoomId không được để trống.",
                    nameof(roomId));
            }

            RoomId = roomId;
            BoardSize = boardSize;

            PlayerXSessionId = string.Empty;
            PlayerOSessionId = string.Empty;

            GameState = GameState.CreateInitialState(boardSize);
        }

        // Gán vai trò X hoặc O cho người chơi.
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

        // Trả về bản sao độc lập của trạng thái bàn cờ.
        public GameState GetInitialSnapshot()
        {
            GameState snapshot = new GameState(GameState.BoardSize);

            Array.Copy(
                GameState.Board,
                snapshot.Board,
                GameState.Board.Length);

            snapshot.CurrentPlayer = GameState.CurrentPlayer;
            snapshot.Winner = GameState.Winner;
            snapshot.IsDraw = GameState.IsDraw;
            snapshot.IsGameOver = GameState.IsGameOver;

            return snapshot;
        }
    }
}

