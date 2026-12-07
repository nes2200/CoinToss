using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    public sealed class RouteMapView
    {
        private readonly VisualElement screen, board;
        private readonly ScrollView scroll;
        private readonly Label seedLabel, status;
        private readonly Button onward;
        private readonly Action<MapRoom> enter;
        private readonly Action advance;
        private ExpeditionMap map;
        private IReadOnlyList<MapRoom> visited;
        private MapRoom last;
        private bool canSelect;

        public RouteMapView(VisualElement root, Action<MapRoom> enter, Action advance)
        {
            this.enter = enter;
            this.advance = advance;
            screen = root.Q("map-screen");
            board = screen.Q("route-board");
            scroll = screen.Q<ScrollView>("route-scroll");
            seedLabel = screen.Q<Label>("route-seed");
            status = screen.Q<Label>("route-status");
            onward = screen.Q<Button>("route-onward");
            onward.clicked += advance;
            board.generateVisualContent += DrawPaths;
        }

        public void Detach()
        {
            onward.clicked -= advance;
            board.generateVisualContent -= DrawPaths;
            board.Clear();
        }

        public void Hide() => screen.style.display = DisplayStyle.None;

        public void Show(ExpeditionMap route, IReadOnlyList<MapRoom> path, string prompt, string nextAction)
        {
            map = route;
            visited = path;
            last = path.Count == 0 ? null : path[path.Count - 1];
            canSelect = nextAction == null;
            screen.style.display = DisplayStyle.Flex;
            seedLabel.text = $"시드 {map.Seed}";
            status.text = prompt;
            onward.style.display = canSelect ? DisplayStyle.None : DisplayStyle.Flex;
            onward.text = nextAction ?? "";
            board.Clear();

            for (int floor = 1; floor <= ExpeditionMap.Floors; floor++)
            {
                var label = new Label($"{floor}층") { pickingMode = PickingMode.Ignore };
                label.AddToClassList("floor-label");
                Place(label, .055f, Y(floor));
                board.Add(label);
            }
            Button firstChoice = null;
            foreach (var room in map.Rooms)
            {
                bool available = canSelect && map.CanEnter(last, room);
                var button = new Button(() => enter(room)) { text = room.Title };
                button.AddToClassList("route-node");
                button.EnableInClassList("reachable", available);
                button.EnableInClassList("traveled", IsVisited(room));
                button.EnableInClassList("current", last == room);
                button.SetEnabled(available);
                Place(button, X(room), Y(room.Floor));
                board.Add(button);
                if (available && firstChoice == null) firstChoice = button;
            }
            board.MarkDirtyRepaint();
            if (firstChoice != null)
            {
                var target = firstChoice;
                target.schedule.Execute(() => { target.Focus(); scroll.ScrollTo(target); });
            }
            else onward.Focus();
        }

        private bool IsVisited(MapRoom room) =>
            room.Floor <= visited.Count && visited[room.Floor - 1] == room;

        private static float X(MapRoom room) =>
            .5f + .68f * (room.Column - ExpeditionMap.StartColumn) / (ExpeditionMap.Columns - 1);
        private static float Y(int floor) => (ExpeditionMap.Floors - floor + .5f) / ExpeditionMap.Floors;

        private static void Place(VisualElement element, float x, float y)
        {
            element.style.left = Length.Percent(100f * x);
            element.style.top = Length.Percent(100f * y);
            element.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50), 0);
        }

        private void DrawPaths(MeshGenerationContext context)
        {
            if (map == null) return;
            var size = board.contentRect.size;
            var pen = context.painter2D;
            foreach (var room in map.Rooms)
            {
                foreach (var next in room.Next)
                {
                    bool traveled = IsVisited(room) && IsVisited(next);
                    bool reachable = canSelect && last == room;
                    pen.strokeColor = traveled ? new Color32(34, 112, 93, 255) :
                        reachable ? new Color32(156, 100, 39, 255) : new Color32(166, 168, 164, 255);
                    pen.lineWidth = traveled || reachable ? 3f : 1.5f;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(size.x * X(room), size.y * Y(room.Floor)));
                    pen.LineTo(new Vector2(size.x * X(next), size.y * Y(next.Floor)));
                    pen.Stroke();
                }
            }
        }
    }
}
