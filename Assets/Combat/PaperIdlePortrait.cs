using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    // Only the selected character is loaded. All pose timing is independent of combat rolls.
    internal sealed class PaperIdlePortrait : System.IDisposable
    {
        private const int Padding = 12;
        private const int Width = 512 + 2 * Padding, Height = 768 + 2 * Padding;
        private const float FramesPerSecond = 6f;
        private static readonly Vector2[] Durations = {
            new Vector2(3f, 4.5f), new Vector2(.8f, 1.1f),
            new Vector2(1.6f, 2.2f), new Vector2(1.2f, 1.7f)
        };

        // Midpoint of the two soles, measured from the top left at 512 x 768.
        private static readonly Vector2[] TravelerFeet = {
            new Vector2(243.5f, 714), new Vector2(243.5f, 714),
            new Vector2(243, 714), new Vector2(243.5f, 714)
        };
        private static readonly Vector2[] TricksterFeet = {
            new Vector2(287, 718), new Vector2(287.5f, 718),
            new Vector2(288.5f, 719), new Vector2(287.5f, 717)
        };

        private static readonly string[] TravelerAttacks = { "Thrust", "DownwardSlash", "RisingSlash" };
        private static readonly string[] TricksterAttacks = { "CaneThrust", "CaneUppercut", "CardThrow" };
        private readonly string[] attacks;
        private readonly string folder;
        // Original PNG pixels from top left. Match the idle figure's scale, not
        // the full silhouette height (raised sword, bent knees, fallen figure).
        private static readonly Dictionary<string, (float standingHeight, float anchorX, float groundY)> TravelerLayouts = new()
        {
            ["Thrust"]        = (1170f, 378f,  850f),
            ["DownwardSlash"] = (1100f, 405f, 1009f),
            ["RisingSlash"]   = (1180f, 395f, 1218f),
            ["Guard"]         = (1390f, 486f, 1458f),
            ["Block"]         = (1440f, 504f, 1458f),
            ["Heal"]          = (1290f, 495f, 1422f),
            ["Hit"]           = (1390f, 835f, 1188f),
            ["Victory"]       = (1130f, 517f, 1470f),
            ["Death"]         = (1470f, 650f,  962f)
        };
        private static readonly Dictionary<string, (float standingHeight, float anchorX, float groundY)> TricksterLayouts = new()
        {
            ["CaneThrust"]   = (1110f, 345f,  870f),
            ["CaneUppercut"] = ( 990f, 495f, 1405f),
            ["CardThrow"]    = (1200f, 487f, 1222f),
            // Match the distance between sole centers (767 px in Guard, 744 px in Block).
            ["Guard"]        = (1480f, 481.5f, 1480f),
            ["Block"]        = (1436f, 475.5f, 1498f),
            ["Heal"]         = (1448f, 580f, 1471f),
            ["Hit"]          = (1350f, 770f, 1219f),
            ["Victory"]      = (1440f, 640f, 1471f),
            // The fallen cane is in front of the body. Keep it above the HP bar.
            ["Death"]        = (1810f, 882f,  852f)
        };
        private readonly Dictionary<string, (float standingHeight, float anchorX, float groundY)> layouts;
        private readonly Dictionary<string, RenderTexture> motionFrames = new();
        private string activeMotion;
        private int nextAttack;

        private readonly System.Random random = new System.Random();
        private readonly int[] bag = { 1, 2, 3 };
        private readonly Texture2D[] poses;
        private readonly Vector2[] feet;
        private readonly float standingHeight;
        private readonly Material material;
        private readonly RenderTexture distances, mask, idleOutput;
        private int remaining, lastSpecial, pose, frame;
        private float poseTime, frameTime;

        public RunCharacter Character { get; }
        public string ActiveMotion => activeMotion;
        public bool HasMotion => activeMotion != null;
        public RenderTexture Output => HasMotion ? motionFrames[activeMotion] : idleOutput;

        public static PaperIdlePortrait Load(RunCharacter character)
        {
            bool traveler = character == RunCharacter.Traveler;
            if (!traveler && character != RunCharacter.Trickster) return null;
            var shader = Resources.Load<Shader>("PaperIdle/PaperOutline");
            if (!shader || !shader.isSupported)
            {
                Debug.LogWarning("PaperOutline is unavailable. Keeping the original portrait.");
                return null;
            }
            string folder = traveler ? "PaperIdle/Traveler/" : "PaperIdle/Trickster/";
            string[] names = traveler ? new[] { "Base", "Scarf", "Shoulder", "Blade" }
                                      : new[] { "Base", "Brim", "Lean", "Card" };
            var images = new Texture2D[names.Length];
            for (int i = 0; i < images.Length; i++)
            {
                images[i] = Resources.Load<Texture2D>(folder + names[i]);
                if (images[i]) continue;
                Debug.LogWarning($"Missing idle art: {folder}{names[i]}");
                return null;
            }
            var idle = new PaperIdlePortrait(character, shader, images, folder);
            if (idle.Output.Create() && idle.distances.Create() && idle.mask.Create()) return idle;
            idle.Dispose();
            Debug.LogWarning("Could not allocate the paper portrait. Keeping the original portrait.");
            return null;
        }

        private PaperIdlePortrait(RunCharacter character, Shader shader, Texture2D[] images, string folder)
        {
            Character = character;
            this.folder = folder;
            attacks = character == RunCharacter.Traveler ? TravelerAttacks : TricksterAttacks;
            layouts = character == RunCharacter.Traveler ? TravelerLayouts : TricksterLayouts;
            poses = images;
            feet = character == RunCharacter.Traveler ? TravelerFeet : TricksterFeet;
            standingHeight = character == RunCharacter.Traveler ? 641 : 701;
            material = new Material(shader);
            material.SetFloat("_Padding", Padding);
            var format = SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.R8)
                ? RenderTextureFormat.R8 : RenderTextureFormat.ARGB32;
            distances = Target("Paper distance", format, RenderTextureReadWrite.Linear);
            mask = Target("Paper mask", format, RenderTextureReadWrite.Linear);
            idleOutput = Target("Paper portrait", RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        }

        private static RenderTexture Target(string name, RenderTextureFormat format, RenderTextureReadWrite mode)
        {
            return new RenderTexture(Width, Height, 0, format, mode)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
        }

        public float StandingPixels(Rect slot) => Mathf.Min(slot.height, slot.width * standingHeight / Width);

        public void DrawHitFlash(Texture2D source, RenderTexture target)
        {
            var previous = RenderTexture.active;
            try
            {
                Graphics.Blit(source, target, material, material.FindPass("HitFlash"));
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        public void Fit(Image image, Rect slot)
        {
            float scale = StandingPixels(slot) / standingHeight;
            Vector2 anchor = feet[pose];
            if (HasMotion)
            {
                var layout = layouts[activeMotion];
                scale *= standingHeight * 2f / layout.standingHeight;
                anchor = new Vector2(layout.anchorX, layout.groundY) * .5f;
            }
            // Cut in the gap between fingers and card. The effects layer draws the card separately.
            float width = activeMotion == "CardThrow" ? CardRegion.x : Output.width;
            image.uv = new Rect(0, 0, width / Output.width, 1);
            image.style.width = width * scale;
            image.style.height = Output.height * scale;
            image.style.left = slot.width * .5f - (Padding + anchor.x) * scale;
            image.style.bottom = (anchor.y + Padding - Output.height) * scale;
        }

        // CardThrow.png, in half-resolution pixels including the outline padding (top-left origin).
        private static readonly Rect CardRegion = new Rect(Padding + 539, Padding + 50, 80, 86);

        public void FitThrownCard(Image card, Vector2 feetPosition, float height, out Vector2 start, out Vector2 size)
        {
            var layout = TricksterLayouts["CardThrow"];
            float scale = 2f * height / layout.standingHeight;
            Vector2 anchor = new Vector2(layout.anchorX, layout.groundY) * .5f + Vector2.one * Padding;
            start = feetPosition + (CardRegion.center - anchor) * scale;
            size = CardRegion.size * scale;
            card.image = Output;
            card.uv = new Rect(CardRegion.x / Output.width, 1f - CardRegion.yMax / Output.height,
                CardRegion.width / Output.width, CardRegion.height / Output.height);
        }

        public bool TryStartMotion(string motion)
        {
            bool attack = motion == "Attack";
            if (attack) motion = attacks[nextAttack];
            if (!layouts.ContainsKey(motion)) return false;
            if (!motionFrames.TryGetValue(motion, out var cached) || !cached || !cached.IsCreated())
            {
                var art = Resources.Load<Texture2D>(folder + motion);
                if (!art) return false;
                if (cached) Object.Destroy(cached);
                var rendered = RenderMotion(art);
                if (!rendered) return false;
                motionFrames[motion] = rendered;
            }
            activeMotion = motion;
            if (attack) nextAttack = (nextAttack + 1) % attacks.Length;
            return true;
        }

        // Each pose has a different aspect ratio. Cache only the finished cutout.
        private RenderTexture RenderMotion(Texture2D art)
        {
            int w = (art.width + 1) / 2 + 2 * Padding;
            int h = (art.height + 1) / 2 + 2 * Padding;
            var output = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32)
            {
                name = art.name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear
            };
            if (!output.Create())
            {
                Object.Destroy(output);
                return null;
            }
            var ink = RenderTexture.GetTemporary(w, h, 0, mask.format, RenderTextureReadWrite.Linear);
            var distance = RenderTexture.GetTemporary(w, h, 0, distances.format, RenderTextureReadWrite.Linear);
            try
            {
                ink.wrapMode = distance.wrapMode = TextureWrapMode.Clamp;
                Render(art, output, ink, distance, true);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(distance);
                RenderTexture.ReleaseTemporary(ink);
            }
            return output;
        }

        public void StartIdle()
        {
            activeMotion = null;
            SelectPose(0);
            frameTime = 0;
            Render(true);
        }

        // Returns true only when the foot anchor needs to be repositioned.
        public bool Tick(float delta)
        {
            poseTime -= delta;
            frameTime += delta * FramesPerSecond;
            bool changed = poseTime <= 0;
            if (changed) SelectPose(pose == 0 ? NextSpecial() : 0);
            int steps = Mathf.FloorToInt(frameTime);
            frameTime -= steps;
            frame = (frame + steps) % 4;
            bool lost = !distances.IsCreated() || !mask.IsCreated() || !Output.IsCreated();
            if (changed || lost || steps > 0) Render(changed || lost);
            return changed;
        }

        private void SelectPose(int index)
        {
            pose = index;
            Vector2 range = Durations[index];
            poseTime = Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
        }

        private int NextSpecial()
        {
            if (remaining == 0) remaining = bag.Length;
            // The previous bag's last draw is always in slot zero.
            int first = remaining == bag.Length && lastSpecial != 0 ? 1 : 0;
            int index = random.Next(first, remaining);
            lastSpecial = bag[index];
            bag[index] = bag[--remaining];
            bag[remaining] = lastSpecial;
            return lastSpecial;
        }

        private void Render(bool updateDistance) =>
            Render(poses[pose], idleOutput, mask, distances, updateDistance);

        private void Render(Texture2D art, RenderTexture output, RenderTexture ink,
                            RenderTexture distance, bool updateDistance)
        {
            var previous = RenderTexture.active;
            bool previousWrite = GL.sRGBWrite;
            try
            {
                material.SetVector("_Grid", new Vector4(output.width, output.height,
                    1f / output.width, 1f / output.height));
                GL.sRGBWrite = false;
                if (updateDistance)
                {
                    Graphics.Blit(art, ink, material, 0);
                    Graphics.Blit(ink, distance, material, 1);
                }
                material.SetFloat("_Frame", frame);
                Graphics.Blit(distance, ink, material, 2);
                material.SetTexture("_Ink", ink);
                GL.sRGBWrite = output.sRGB;
                Graphics.Blit(art, output, material, 3);
            }
            finally
            {
                material.SetTexture("_Ink", null);
                RenderTexture.active = previous;
                GL.sRGBWrite = previousWrite;
            }
        }

        public void Dispose()
        {
            Object.Destroy(material);
            Object.Destroy(distances);
            Object.Destroy(mask);
            Object.Destroy(idleOutput);
            foreach (var motion in motionFrames.Values)
                if (motion) Object.Destroy(motion);
        }
    }
}
