using System;
using UnityEditor;
using UnityEngine;

namespace CoinToss.Editor
{
    public static class ExpeditionMapChecks
    {
        [MenuItem("CoinToss/지도/우회로와 시드 1000개 검사")]
        private static void CheckSeeds()
        {
            CheckSupportBypass();
            bool foundFourthFloorElite = false;
            for (int seed = 0; seed < 1000; seed++)
            {
                var map = ExpeditionMap.Generate(seed);
                foundFourthFloorElite |= map.Rooms.Exists(r => r.Floor == 4 && r.Kind == RoomKind.Elite);
            }
            if (!foundFourthFloorElite) throw new InvalidOperationException("시드 0~999에서 4층 엘리트가 한 번도 생성되지 않았습니다.");
            Debug.Log("지도 검사 통과 · 우회로 검출 및 시드 0~999");
        }

        private static void CheckSupportBypass()
        {
            var map = ExpeditionMap.Generate(0);
            map.Rooms.Clear();
            var path = new MapRoom[ExpeditionMap.Floors];
            for (int floor = 1; floor <= path.Length; floor++)
            {
                var kind = floor switch
                {
                    4 => RoomKind.Rest, 5 => RoomKind.Elite, 7 => RoomKind.Event,
                    ExpeditionMap.Floors => RoomKind.Boss, _ => RoomKind.Battle
                };
                bool endpoint = floor == 1 || floor == ExpeditionMap.Floors;
                var room = new MapRoom(floor, endpoint ? ExpeditionMap.StartColumn : 1, kind);
                map.Rooms.Add(room);
                path[floor - 1] = room;
                if (floor > 1) path[floor - 2].Next.Add(room);
            }

            // The main path uses column 1. Both extra starts can join it on floor 3.
            foreach (int column in new[] { 0, 2 })
            {
                var room = new MapRoom(2, column, RoomKind.Battle);
                map.Rooms.Add(room);
                path[0].Next.Add(room);
                room.Next.Add(path[2]);
            }

            void AddFourthFloorBranch(RoomKind kind, int column)
            {
                var room = new MapRoom(4, column, kind);
                map.Rooms.Add(room);
                path[2].Next.Add(room);
                room.Next.Add(path[4]);
            }

            AddFourthFloorBranch(RoomKind.Shop, 0);
            var shrine = new MapRoom(6, 0, RoomKind.Shrine);
            map.Rooms.Add(shrine);
            path[4].Next.Add(shrine);
            shrine.Next.Add(path[6]);
            map.Validate();
            AddFourthFloorBranch(RoomKind.Battle, 2);
            try
            {
                map.Validate();
            }
            catch (InvalidOperationException error) when (error.Message.Contains("지원 노드 우회 경로")
                && error.Message.Contains("4층 3열"))
            {
                return;
            }
            throw new InvalidOperationException("지도 검사 실패 · 두 정상 경로 사이의 4층 3열 우회로를 검출하지 못했습니다.");
        }
    }
}
