using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    // One visual layer per battle screen. Never advances a turn or samples combat RNG.
    internal sealed class TravelerAttackEffects : System.IDisposable
    {
        public const float Contact = .14f;
        private const float Release = Contact + .05f;
        private const string Folder = "TravelerFX/";
        private readonly VisualElement player, layer;
        private VisualElement enemy;
        private readonly Image trail, spark, flash;
        private readonly Image[] scraps = new Image[7];
        private readonly Texture2D thrust, down, up;
        private RenderTexture silhouette;
        private Texture2D enemyArt;
        private bool playing;

        public TravelerAttackEffects(VisualElement arena, VisualElement player)
        {
            this.player = player;
            layer = new VisualElement { name = "traveler-effects", pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.right = layer.style.top = layer.style.bottom = 0;
            layer.style.visibility = Visibility.Hidden;
            arena.Add(layer);

            thrust = Load("Thrust");
            down = Load("DownwardSlash");
            up = Load("RisingSlash");
            trail = AddImage(layer, thrust);
            spark = AddImage(layer, Load("Impact"));
            var pieces = new[] { Load("ShardA"), Load("ShardB"), Load("ShardC") };
            for (int i = 0; i < scraps.Length; i++)
                scraps[i] = AddImage(layer, pieces[i % pieces.Length]);

            // The white copy follows the enemy, never its health bar.
            flash = AddImage(layer, null);
            flash.style.opacity = 0;
        }

        private static Texture2D Load(string name) => Resources.Load<Texture2D>(Folder + name);

        private static Image AddImage(VisualElement parent, Texture texture)
        {
            var image = new Image
            {
                image = texture, scaleMode = ScaleMode.StretchToFill, pickingMode = PickingMode.Ignore
            };
            image.style.position = Position.Absolute;
            parent.Add(image);
            return image;
        }

        public void Begin(PaperIdlePortrait portrait, bool drain, VisualElement target)
        {
            enemy = target;
            if (flash.parent != enemy) enemy.Add(flash);
            playing = true;
            Color tint = drain ? new Color(.8f, .48f, 1f) : Color.white;
            trail.tintColor = tint;
            spark.tintColor = drain ? new Color(.95f, .73f, 1f) : Color.white;
            foreach (var piece in scraps) piece.tintColor = tint;
            layer.style.visibility = Visibility.Visible;

            var art = enemy.resolvedStyle.backgroundImage.texture;
            if (!art || (art == enemyArt && silhouette && silhouette.IsCreated())) return;
            if (silhouette) Object.Destroy(silhouette);
            enemyArt = art;
            silhouette = new RenderTexture(art.width, art.height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Enemy flash", filterMode = art.filterMode, wrapMode = TextureWrapMode.Clamp
            };
            if (!silhouette.Create()) return;
            portrait.DrawHitFlash(art, silhouette);
            flash.image = silhouette;
        }

        // Use layout coordinates before translation, so offsets cannot accumulate across frames.
        private Vector2 Foot(VisualElement slot)
        {
            Rect box = slot.layout;
            return slot.parent.ChangeCoordinatesTo(layer, new Vector2(box.center.x, box.yMax));
        }

        public void Draw(PaperIdlePortrait portrait, float time)
        {
            float h = portrait.StandingPixels(player.contentRect);
            Rect box = enemy.contentRect;
            if (!(h > 0 && box.width > 0 && box.height > 0)) return;
            Vector2 feet = Foot(player);
            Vector2 target = Foot(enemy);
            // Same contain / center-bottom fit as the sentinel background.
            float aspect = enemyArt ? (float)enemyArt.width / enemyArt.height : 1f;
            float localHeight = Mathf.Min(box.height, box.width / aspect);
            Vector2 localSize = new Vector2(aspect * localHeight, localHeight);
            // Flash and recoil are local to the scaled unit. The trail and spark use arena units.
            Vector2 enemySize = enemy.ChangeCoordinatesTo(layer, new Rect(Vector2.zero, localSize)).size;
            float enemyHeight = enemySize.y;
            string pose = portrait.ActiveMotion;
            float distance = target.x - feet.x;
            float reach = Mathf.Min(.48f * h, .17f * distance);
            // Keep the cane planted during the throw, including the wind-up before the pose swap.
            float windup = portrait.Character == RunCharacter.Trickster ? 0f : -.05f * h;
            if (pose == "CardThrow") reach = 0f;
            float step = Mathf.Lerp(windup, reach, Ease(.05f, Contact, time));
            if (time < .05f) step = windup * Ease(0, .05f, time);
            step *= 1f - Ease(.31f, .49f, time);
            player.style.translate = new Translate(step, 0, 0);
            feet.x += step;

            // Hold only the strike at contact. The coin flight and UI clocks keep running.
            float follow = Mathf.InverseLerp(Release, .30f, time);
            float recoil = .095f * localHeight * Ease(Release, .235f, time) * (1f - Ease(.235f, .40f, time));
            enemy.style.translate = new Translate(recoil, 0, 0);
            bool hit = time >= Contact;
            float white = hit ? .9f * (1 - Ease(Release, .27f, time)) : 0;
            Place(flash, new Vector2(box.width * .5f, box.height - localHeight * .5f), localSize, 0, white);

            int direction = pose == "DownwardSlash" ? 1 :
                pose == "RisingSlash" || pose == "CaneUppercut" ? -1 : 0;
            target += new Vector2(.035f * enemySize.x, -(direction == 0 ? .44f : .55f) * enemyHeight);
            if (pose == "CardThrow")
            {
                portrait.FitThrownCard(trail, feet, h, out var start, out var cardSize);
                float flight = Mathf.InverseLerp(.05f, Contact, time);
                Place(trail, Vector2.Lerp(start, target, flight), cardSize, 270f * flight, 1f - follow);
            }
            else DrawTrail(feet, target, h, direction, time, follow, pose);

            float angle = direction * 42f;
            float size = enemyHeight * Mathf.Lerp(.58f, .83f, follow);
            // The star's bright center is just left of the middle of its texture.
            Vector2 center = target + Unit(angle) * (.105f * size);
            Place(spark, center, Vector2.one * size, angle, hit ? 1 - follow : 0);
            DrawScraps(target, enemyHeight, angle, Mathf.InverseLerp(Release, .46f, time));
        }

        private void DrawTrail(Vector2 feet, Vector2 target, float h, int direction, float time, float follow, string pose)
        {
            float sweep = Mathf.InverseLerp(.08f, Contact, time);
            float alpha = Mathf.Clamp01(4 * sweep) * (1 - follow);
            if (direction == 0)
            {
                trail.image = thrust;
                // Grip relative to the boot anchor in standing heights.
                Vector2 grip = pose == "CaneThrust" ? new Vector2(.73f, -.53f) : new Vector2(.80f, -.40f);
                Vector2 start = feet + grip * h;
                Vector2 line = target - start;
                float length = Mathf.Max(.12f * h, line.magnitude);
                float width = Mathf.Lerp(.12f * h, length + .12f * h, sweep);
                Vector2 axis = line.normalized;
                Vector2 center = start + axis * (width * .5f + follow * .16f * h);
                Place(trail, center, new Vector2(width, .36f * h),
                    Mathf.Atan2(axis.y, axis.x) * Mathf.Rad2Deg, alpha);
                return;
            }

            // The leading edge of both arcs crosses the middle row near 91% of their width.
            trail.image = direction > 0 ? down : up;
            float span = Mathf.Clamp(target.x - feet.x, .85f * h, 1.55f * h);
            Vector2 origin = feet + new Vector2(pose == "CaneUppercut" ? .36f : .73f, -.55f - direction * .23f) * h;
            Vector2 front = Vector2.Lerp(origin, target, sweep);
            front += new Vector2(.11f, direction * .16f) * (h * follow);
            float w = span * Mathf.Lerp(.5f, 1f, sweep);
            Vector2 arcSize = new Vector2(w, Mathf.Lerp(.68f, 1.03f, sweep) * h);
            Place(trail, front - new Vector2(.41f * w, 0), arcSize, 0, alpha);
        }

        private void DrawScraps(Vector2 origin, float h, float angle, float t)
        {
            for (int i = 0; i < scraps.Length; i++)
            {
                var piece = scraps[i];
                float spin = (i % 2 == 0 ? 1 : -1) * (150 + i * 34);
                float size = h * (.052f + .012f * (i % 3)) * (1 - .55f * t);
                // A fan biased along the cut, with two fragments thrown back on impact.
                float heading = angle + (i < 5 ? (i - 2) * 32f : i == 5 ? 145f : -137f);
                Vector2 velocity = Unit(heading) * (.52f + .095f * ((i * 5) % 4));
                Vector2 offset = velocity * (t * (1.65f - .65f * t));
                offset.y += .36f * t * t - .22f * t;
                float alpha = Mathf.Clamp01(12 * t) * (1 - Ease(.52f, 1f, t));
                Place(piece, origin + offset * h, Vector2.one * size, heading + spin * t, alpha);
            }
        }

        private static float Ease(float start, float end, float t) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(start, end, t));

        private static Vector2 Unit(float degrees) =>
            new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad));

        private static void Place(Image image, Vector2 center, Vector2 size, float degrees, float opacity)
        {
            image.style.opacity = opacity;
            if (opacity <= 0) return;
            image.style.left = center.x - size.x * .5f;
            image.style.top = center.y - size.y * .5f;
            image.style.width = size.x;
            image.style.height = size.y;
            image.style.rotate = new Rotate(new Angle(degrees, AngleUnit.Degree));
        }

        public void Reset()
        {
            if (!playing) return;
            playing = false;
            trail.image = thrust;
            trail.uv = new Rect(0, 0, 1, 1);
            layer.style.visibility = Visibility.Hidden;
            flash.style.opacity = 0;
            player.style.translate = StyleKeyword.Null;
            enemy.style.translate = StyleKeyword.Null;
        }

        public void Dispose()
        {
            Reset();
            layer.RemoveFromHierarchy();
            flash.RemoveFromHierarchy();
            if (silhouette) Object.Destroy(silhouette);
        }
    }
}
