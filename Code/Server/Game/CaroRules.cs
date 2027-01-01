

namespace Server.Game
{
    public class CaroRules
    {
        // Kiem tra vi tri co nam trong ban co khong
        public static bool IsInsideBoard(GameState state, int row, int col)
        {
            return row >= 0 && row < state.BoardSize
                && col >= 0 && col < state.BoardSize;
        }
        // Kiem tra nguoi choi thang hay chua
        public static bool CheckWin(GameState state, int row, int col)
        {
          // Kiem tra toa do truoc khi truy cap
           if (!IsInsideBoard(state, row, col))
            {
                return false;
            }
           Player? player = state.Board[row, col];

            if (player == null)
            {
                return false;
            }

            int[,] directions =
            {
                { 0, 1 },// Ngang
                { 1, 0 }, // Doc
                { 1, 1 }, // Cheo xuong
                { 1, -1 } // Cheo len
            };
            for (int i = 0; i < directions.GetLength(0); i++)
            {
                int rowDirection = directions[i, 0];
                int colDirection = directions[i, 1];

                int count = 1;

                // Dem quan co cung loai theo huong tien
                count += CountDirection(
                    state, row, col,
                    rowDirection, colDirection, player.Value);

                // Dem quan co cung loai theo huong nguoc lai
                count += CountDirection(
                    state, row, col,
                    -rowDirection, -colDirection, player.Value);

                if (count >= 5)
                {
                    return true;
                }
            
            }
            return false;

        }

        // Dem so quan co lien tiep theo mot huong
        private static int CountDirection(
            GameState state,
            int row,
            int col,
            int rowDirection,
            int colDirection,
            Player player)
        {
            int count = 0;

            int currentRow = row + rowDirection;
            int currentCol = col + colDirection;

            while (IsInsideBoard(state, currentRow, currentCol)
                && state.Board[currentRow, currentCol] == player)
            {
                count++;

                currentRow += rowDirection;
                currentCol += colDirection;
            }

            return count;
        }

        // Kiem tra van co co hoa hay khong
        // Kiem tra van co co hoa hay khong
        public static bool IsDraw(GameState state)
        {
            for (int row = 0; row < state.BoardSize; row++)
            {
                for (int col = 0; col < state.BoardSize; col++)
                {
                    // Neu van con o trong thi chua hoa
                    if (state.Board[row, col] == null)
                    {
                        return false;
                    }

                    // Neu co nguoi choi da thang thi khong phai hoa
                    if (CheckWin(state, row, col))
                    {
                        return false;
                    }
                }
            }

            return true;
        }
    }
}