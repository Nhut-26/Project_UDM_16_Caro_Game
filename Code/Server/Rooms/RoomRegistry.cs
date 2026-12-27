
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
                // Nếu lời mời đã được xử lý, trả về phòng đã tạo.
                if (invitationRooms.TryGetValue(
                    invitationId, out string? existingRoomId))
                {
                    GameRoom existingRoom = rooms[existingRoomId];

                    if (existingRoom.PlayerXSessionId != playerXSessionId ||
                        existingRoom.PlayerOSessionId != playerOSessionId ||
                        existingRoom.BoardSize != boardSize)
                    {
                        throw new InvalidOperationException(
                            "Mã lời mời đã được sử dụng với thông tin khác.");
                    }

                    return existingRoom;
                }

                // Khởi tạo phòng và gán vai trò cho hai người chơi.
                string roomId = Guid.NewGuid().ToString("N");

                GameRoom room = new GameRoom(roomId, boardSize);

                room.AssignPlayerRoles(playerXSessionId);
                room.AssignPlayerRoles(playerOSessionId);

                rooms.Add(roomId, room);
                invitationRooms.Add(invitationId, roomId);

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

        // Lấy trạng thái bàn cờ của phòng.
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
                if (!rooms.Remove(roomId, out GameRoom? room))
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
