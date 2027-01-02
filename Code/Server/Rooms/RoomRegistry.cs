
using System;
using System.Collections.Generic;
using Server.Game;

namespace Server.Rooms
{
    public class RoomRegistry
    {
        // Lưu danh sách phòng theo mã phòng.
        private readonly Dictionary<string, GameRoom> rooms = new();

        // Lưu liên kết giữa mã lời mời và phòng để tránh tạo trùng.
        private readonly Dictionary<string, string> invitationRooms = new();

        // Đồng bộ các thao tác quản lý phòng.
        private readonly object lockObject = new();

        // Tạo phòng mới khi lời mời được chấp nhận.
        public GameRoom CreateRoom(
            string invitationId,
            string matchId,
            string playerXSessionId,
            string playerOSessionId,
            int boardSize)
        {
            if (string.IsNullOrWhiteSpace(invitationId))
            {
                throw new ArgumentException(
                    "Mã lời mời không được để trống.",
                    nameof(invitationId));
            }

            if (string.IsNullOrWhiteSpace(matchId))
            {
                throw new ArgumentException(
                    "MatchId không được để trống.",
                    nameof(matchId));
            }

            if (string.IsNullOrWhiteSpace(playerXSessionId) ||
                string.IsNullOrWhiteSpace(playerOSessionId))
            {
                throw new ArgumentException(
                    "SessionId của hai người chơi không được để trống.");
            }

            if (playerXSessionId == playerOSessionId)
            {
                throw new ArgumentException(
                    "Hai người chơi phải có SessionId khác nhau.");
            }

            lock (lockObject)
            {
                // Nếu lời mời đã được xử lý, trả về phòng cũ.
                if (invitationRooms.TryGetValue(
                    invitationId, out string? existingRoomId))
                {
                    GameRoom existingRoom = rooms[existingRoomId];

                    if (existingRoom.RoomId != matchId ||
                        existingRoom.PlayerXSessionId != playerXSessionId ||
                        existingRoom.PlayerOSessionId != playerOSessionId ||
                        existingRoom.BoardSize != boardSize)
                    {
                        throw new InvalidOperationException(
                            "Mã lời mời đã được sử dụng với thông tin khác.");
                    }

                    return existingRoom;
                }

                // Không cho phép hai lời mời tạo trùng mã trận đấu.
                if (rooms.ContainsKey(matchId))
                {
                    throw new InvalidOperationException(
                        "MatchId đã được sử dụng.");
                }

                // Sử dụng matchId có sẵn làm RoomId.
                GameRoom room = new GameRoom(matchId, boardSize);

                // Gán vai trò X và O cho hai người chơi.
                room.AssignPlayerRoles(playerXSessionId);
                room.AssignPlayerRoles(playerOSessionId);

                rooms.Add(matchId, room);
                invitationRooms.Add(invitationId, matchId);

                return room;
            }
        }

        // Tìm phòng theo mã phòng.
        public GameRoom? GetRoom(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                return null;
            }

            lock (lockObject)
            {
                rooms.TryGetValue(roomId, out GameRoom? room);
                return room;
            }
        }

        // Kiểm tra phòng có tồn tại hay không.
        public bool RoomExists(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                return false;
            }

            lock (lockObject)
            {
                return rooms.ContainsKey(roomId);
            }
        }

        // Lấy bản sao trạng thái bàn cờ của phòng.
        public GameState GetInitialSnapshot(string roomId)
        {
            lock (lockObject)
            {
                if (!rooms.TryGetValue(roomId, out GameRoom? room))
                {
                    throw new KeyNotFoundException(
                        "Không tìm thấy phòng.");
                }

                return room.GetInitialSnapshot();
            }
        }

        // Xóa phòng và mã lời mời liên kết.
        public bool RemoveRoom(string roomId)
        {
            if (string.IsNullOrWhiteSpace(roomId))
            {
                return false;
            }

            lock (lockObject)
            {
                if (!rooms.Remove(roomId))
                {
                    return false;
                }

                string? invitationId = null;

                foreach (var item in invitationRooms)
                {
                    if (item.Value == roomId)
                    {
                        invitationId = item.Key;
                        break;
                    }
                }

                if (invitationId != null)
                {
                    invitationRooms.Remove(invitationId);
                }

                return true;
            }
        }
    }
}

