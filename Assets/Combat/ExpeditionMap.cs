using System;
using System.Collections.Generic;
using System.Linq;

namespace CoinToss
{
    public enum RoomKind { Battle, Elite, Shop, Rest, Boss, Shrine, Event }

    public sealed class MapRoom
    {
        public readonly int Floor;
        public readonly int Column;
        public readonly RoomKind Kind;
        public readonly List<MapRoom> Next = new List<MapRoom>();
        public bool RevealedEarly { get; internal set; }

        public MapRoom(int floor, int column, RoomKind kind)
        {
            Floor = floor;
            Column = column;
            Kind = kind;
        }

        public bool IsSupport => Kind == RoomKind.Shop || Kind == RoomKind.Rest || Kind == RoomKind.Shrine;
        public string Title => Kind switch
        {
            RoomKind.Battle => "전투", RoomKind.Elite => "엘리트",
            RoomKind.Shop => "상점", RoomKind.Rest => "휴식",
            RoomKind.Boss => "보스전", RoomKind.Shrine => "신전",
            RoomKind.Event => "이벤트",
            _ => throw new ArgumentOutOfRangeException()
        };
        public override string ToString() => $"{Floor}층 {Column + 1}열";
    }

    public sealed class ExpeditionMap
    {
        public const int Floors = 10;
        public const int Columns = 5;
        public const int StartColumn = Columns / 2;
        public const int FirstEliteFloor = 4;
        private const int MinSecondFloorRooms = 3;
        public readonly int Seed;
        public readonly List<MapRoom> Rooms = new List<MapRoom>();

        private ExpeditionMap(int seed) { Seed = seed; }

        public bool CanEnter(MapRoom last, MapRoom target) =>
            last == null ? target.Floor == 1 && Rooms.Contains(target) : last.Next.Contains(target);

        public static ExpeditionMap Generate(int seed)
        {
            var map = new ExpeditionMap(seed);
            var random = new Random(seed);
            var rows = new List<MapRoom>[Floors];
            for (int floor = 1; floor <= Floors; floor++)
            {
                var row = MakeRow(random, floor);
                rows[floor - 1] = row;
                map.Rooms.AddRange(row);
            }

            rows[0][0].Next.AddRange(rows[1]);
            for (int i = 1; i < Floors - 1; i++)
                ConnectRows(rows[i], rows[i + 1]);

            map.AddFourthFloorEliteBranch(random, rows);
            foreach (var room in map.Rooms)
                room.RevealedEarly = random.NextDouble() < (room.IsSupport ? 0.75 : 0.15);
            map.Validate();
            return map;
        }

        private static List<MapRoom> MakeRow(Random random, int floor)
        {
            if (floor == 1 || floor == Floors)
            {
                var kind = floor == Floors ? RoomKind.Boss : RoomKind.Battle;
                return new List<MapRoom> { new MapRoom(floor, StartColumn, kind) };
            }

            var columns = ChooseColumns(random, floor);
            int count = columns.Length;
            int shopIndex = random.Next(2);
            int shrineIndex = floor == 6 ? random.Next(count) : -1;
            int eventIndex = floor == 7 ? random.Next(count) : -1;
            var row = new List<MapRoom>();
            for (int i = 0; i < count; i++)
            {
                RoomKind kind = RoomKind.Battle;
                if (floor == 4) kind = i == shopIndex ? RoomKind.Shop : RoomKind.Rest;
                else if (floor == 5) kind = i == 1 ? RoomKind.Elite : RoomKind.Battle;
                else if (i == shrineIndex) kind = RoomKind.Shrine;
                else if (i == eventIndex) kind = RoomKind.Event;
                else if (random.Next(4) == 0)
                    kind = (RoomKind)random.Next(floor < FirstEliteFloor ? (int)RoomKind.Shop : (int)RoomKind.Elite, (int)RoomKind.Rest + 1);
                row.Add(new MapRoom(floor, columns[i], kind));
            }
            return row;
        }

        private static int[] ChooseColumns(Random random, int floor)
        {
            if (floor == 2)
            {
                int count = random.Next(MinSecondFloorRooms, Columns + 1);
                var columns = Enumerable.Range(0, Columns).ToList();
                while (columns.Count > count)
                    columns.RemoveAt(random.Next(columns.Count));
                return columns.ToArray();
            }
            if (floor == 4) return new[] { 1, 3 };
            if (floor == 3) return new[] { 1, 2, 3 };
            if (floor == 5) return new[] { 0, 2, 4 };

            // Keep each side reachable and bring both sides back toward the boss.
            int left = floor == Floors - 1 ? 1 : random.Next(0, 2);
            int right = floor == Floors - 1 ? 3 : random.Next(3, 5);
            bool needsCenter = left == 0 && right == 4;
            if (needsCenter || random.Next(2) == 0) return new[] { left, StartColumn, right };
            return new[] { left, right };
        }

        // Only branch from a support room: every path through this elite has already
        // visited a shop or a rest. Staying outside the two support lanes avoids crossings.
        private void AddFourthFloorEliteBranch(Random random, List<MapRoom>[] rows)
        {
            var entry = rows[FirstEliteFloor - 2];
            var support = rows[FirstEliteFloor - 1];
            var exit = rows[FirstEliteFloor];
            var candidates = Enumerable.Range(0, Columns).Where(column =>
                (column < support[0].Column && entry[0].IsSupport
                    && Math.Abs(entry[0].Column - column) <= 1 && Math.Abs(exit[0].Column - column) <= 1) ||
                (column > support[support.Count - 1].Column && entry[entry.Count - 1].IsSupport
                    && Math.Abs(entry[entry.Count - 1].Column - column) <= 1
                    && Math.Abs(exit[exit.Count - 1].Column - column) <= 1)).ToList();
            if (candidates.Count == 0) return;

            int eliteColumn = candidates[random.Next(candidates.Count)];
            bool left = eliteColumn < support[0].Column;
            var elite = new MapRoom(FirstEliteFloor, eliteColumn, RoomKind.Elite);
            entry[left ? 0 : entry.Count - 1].Next.Add(elite);
            elite.Next.Add(exit[left ? 0 : exit.Count - 1]);
            Rooms.Add(elite);
        }

        private static void ConnectRows(List<MapRoom> lower, List<MapRoom> upper)
        {
            foreach (var from in lower)
            {
                foreach (var to in upper)
                {
                    int delta = to.Column - from.Column;
                    if (Math.Abs(delta) > 1) continue;
                    // When both diagonals fit, keep the rightward one and both straight paths.
                    if (delta == -1 && lower.Exists(r => r.Column == to.Column)
                        && upper.Exists(r => r.Column == from.Column)) continue;
                    from.Next.Add(to);
                }
            }
        }

        public void Validate()
        {
            void Fail(string reason) => throw new InvalidOperationException($"지도 시드 {Seed} · {reason}");
            var cells = new HashSet<(int, int)>();
            var kinds = new HashSet<RoomKind>();
            var incoming = new Dictionary<MapRoom, List<MapRoom>>();
            foreach (var room in Rooms)
            {
                if (room.Floor < 1 || room.Floor > Floors || room.Column < 0 || room.Column >= Columns)
                    Fail($"범위 밖 노드 {room}");
                if (!cells.Add((room.Floor, room.Column))) Fail($"중복 좌표 {room}");
                if (!Enum.IsDefined(typeof(RoomKind), room.Kind)) Fail($"알 수 없는 종류 {room}");
                if (room.Floor < FirstEliteFloor && room.Kind == RoomKind.Elite) Fail($"초반 엘리트 {room}");
                if (room.Kind == RoomKind.Boss && room.Floor != Floors) Fail($"마지막 층 밖의 보스전 {room}");
                kinds.Add(room.Kind);
                incoming.Add(room, new List<MapRoom>());
            }
            var starts = Rooms.Where(r => r.Floor == 1).ToList();
            var ends = Rooms.Where(r => r.Floor == Floors).ToList();
            if (starts.Count != 1 || ends.Count != 1) Fail($"1층과 {Floors}층에 각각 한 노드가 필요합니다.");
            var start = starts[0];
            var end = ends[0];
            if (start.Column != StartColumn) Fail($"시작점은 1층 {StartColumn + 1}열이어야 합니다: {start}");
            if (start.Kind != RoomKind.Battle) Fail("시작점은 일반 전투여야 합니다.");
            if (Rooms.Count(r => r.Floor == 2) < MinSecondFloorRooms)
                Fail($"2층에는 최소 {MinSecondFloorRooms}개의 방이 필요합니다.");
            if (end.Kind != RoomKind.Boss || end.Column != StartColumn)
                Fail($"도착점은 {Floors}층 {StartColumn + 1}열의 보스전이어야 합니다.");
            if (kinds.Count != Enum.GetValues(typeof(RoomKind)).Length) Fail("지도에 누락된 방 종류가 있습니다.");
            foreach (var room in Rooms)
            {
                foreach (var next in room.Next)
                {
                    if (!incoming.ContainsKey(next) || next.Floor != room.Floor + 1)
                        Fail($"잘못된 연결 {room} → {next}");
                    if (room != start && Math.Abs(next.Column - room.Column) > 1)
                        Fail($"한 열을 초과하는 연결 {room} → {next}");
                    incoming[next].Add(room);
                }
            }
            var forward = Walk(start, r => r.Next);
            var backward = Walk(end, r => incoming[r]);
            foreach (var room in Rooms)
            {
                if (!forward.ContainsKey(room)) Fail($"출발점에서 갈 수 없는 노드 {room}");
                if (!backward.ContainsKey(room)) Fail($"도착점으로 갈 수 없는 노드 {room}");
            }

            var bypass = Walk(start, r => r.Next.Where(n => !n.IsSupport));
            if (bypass.ContainsKey(end))
            {
                var path = new Stack<MapRoom>();
                for (var room = end; room != null; room = bypass[room]) path.Push(room);
                Fail("지원 노드 우회 경로: " + string.Join(" → ", path));
            }
            var supportFloor = Rooms.Where(r => r.Floor == 4).ToList();
            if (!supportFloor.Any(r => r.Kind == RoomKind.Shop)
                || !supportFloor.Any(r => r.Kind == RoomKind.Rest)) Fail("4층에는 상점과 휴식이 모두 필요합니다.");
        }

        private static Dictionary<MapRoom, MapRoom> Walk(MapRoom start, Func<MapRoom, IEnumerable<MapRoom>> neighbors)
        {
            var parents = new Dictionary<MapRoom, MapRoom> { [start] = null };
            var pending = new Queue<MapRoom>();
            pending.Enqueue(start);
            while (pending.Count > 0)
            {
                var from = pending.Dequeue();
                foreach (var next in neighbors(from))
                {
                    if (parents.ContainsKey(next)) continue;
                    parents.Add(next, from);
                    pending.Enqueue(next);
                }
            }
            return parents;
        }
    }
}
