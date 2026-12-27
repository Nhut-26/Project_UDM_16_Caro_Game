using Server.Game;

namespace Server.Game
{
    public enum Player
    {
        X,
        O
    }
    public class GameState
    {
        public int BoardSize { get; set; } // kich thuoc ban co
        public Player?[,] Board { get; set; } //vi tri quan co x, o
        public Player CurrentPlayer { get; set; } // nguoi choi den luot
        public Player? Winner { get; set; } // nguoi choi win
        public bool IsDraw { get; set; } // nguoi choi hoa 
        public bool IsGameOver { get; set; } // kiem tr a van co end chua

        // tao kich thuoc cho ban
        public GameState(int boardSize)
        {
            if (boardSize != 13 && boardSize != 15 &&
                boardSize != 19 && boardSize != 22)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(boardSize), "Kích thước bàn cờ không hợp lệ.");
            }

            BoardSize = boardSize;
            Board = new Player?[boardSize, boardSize];

            CurrentPlayer = Player.X;
            Winner = null;
            IsDraw = false;
            IsGameOver = false;
        }

        // Tao trang thai ban dau cho van co
        public static GameState CreateInitialState(int boardSize)
        {
            return new GameState(boardSize);
        }
    }

}
   