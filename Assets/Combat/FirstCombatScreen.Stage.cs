using UnityEngine;
using UnityEngine.UIElements;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        // Pixel coordinates in the original 2172 x 724 artwork, measured from the top left.
        private const float StageWidth = 2172f;
        private const float StageHeight = 724f;
        private const float WallHeight = 233f;
        private const float VaultDoorCenter = 1249f;
        private static readonly int[] WallTops = { 3, 243, 485 };

        private Image stageBackground, stageFloor;
        [SerializeField] private Camera travelerCamera;
        private Animator travelerActor, tricksterActor;
        private VisualElement playerPortrait;
        private Image travelerImage;
        private RenderTexture travelerTexture;
        private PaperIdlePortrait paperIdle;
        private TravelerAttackEffects attackEffects;
        private VisualElement arena;
        private readonly EnemyView[] enemyViews = new EnemyView[CoinBattle.MaxEnemies];
        private Image targetOutline;
        private Texture2D outlineTexture;
        private const int OutlinePadding = 2;

        private sealed class EnemyView
        {
            public readonly VisualElement Root, Portrait;
            private readonly VisualElement bar, status;
            private readonly Label hp, intent, description;

            public EnemyView(VisualElement root)
            {
                Root = root;
                Portrait = root.Q("enemy-portrait");
                bar = root.Q("enemy-fill");
                hp = root.Q<Label>("enemy-hp");
                status = root.Q("intent-status");
                intent = root.Q<Label>("intent");
                description = root.Q<Label>("intent-description");
            }

            public void Draw(CoinBattle.Enemy enemy, bool finished, bool keepDefeated)
            {
                // Leave a lethal hit's target in place until the strike finishes.
                if (enemy.Health > 0) Root.style.display = DisplayStyle.Flex;
                else if (!keepDefeated) Root.style.display = DisplayStyle.None;
                hp.text = $"{enemy.Health} / {enemy.MaxHealth}";
                bar.style.width = Length.Percent(100f * enemy.Health / enemy.MaxHealth);
                status.style.display = finished || enemy.Health == 0 ? DisplayStyle.None : DisplayStyle.Flex;
                status.EnableInClassList("resting", enemy.Attack == 0);
                intent.text = enemy.Attack.ToString();
                description.text = enemy.Attack == 0 ? "이번 턴에 행동 안 함" : $"이번 턴에 공격 {enemy.Attack}";
            }
        }

        private void DrawEnemies(bool keepDefeated = false)
        {
            var target = battle.Finished ? null : battle.Target;
            foreach (var enemy in battle.Enemies)
            {
                var view = enemyViews[enemy.Slot - 1];
                view.Draw(enemy, battle.Finished, keepDefeated);
                view.Root.EnableInClassList("targeted", enemy == target);
            }
            ShowTargetOutline(target == null ? null : enemyViews[target.Slot - 1].Portrait);
        }

        private void OnEnemyClicked(ClickEvent evt, int slot)
        {
            if (evt.button != 0 || phase != Phase.Choosing || popupOpen || !battleView.enabledInHierarchy) return;
            if (battle.TrySelectTarget(slot)) DrawEnemies();
        }

        private void ShowTargetOutline(VisualElement portrait)
        {
            if (targetOutline.parent == portrait) return;
            targetOutline.parent?.UnregisterCallback<GeometryChangedEvent>(OnTargetResized);
            targetOutline.RemoveFromHierarchy();
            if (portrait == null) return;
            portrait.Insert(0, targetOutline);
            portrait.RegisterCallback<GeometryChangedEvent>(OnTargetResized);
            FitTargetOutline();
        }

        private void OnTargetResized(GeometryChangedEvent evt) => FitTargetOutline();

        private void FitTargetOutline()
        {
            var portrait = targetOutline.parent;
            var source = portrait.resolvedStyle.backgroundImage.texture;
            Rect box = portrait.contentRect;
            if (!source || !source.isReadable || !(box.width > 0 && box.height > 0)) return;

            // All four slots share the same sentinel art. Only the selected slot owns the overlay.
            if (!outlineTexture)
            {
                outlineTexture = CreateTargetOutline(source);
                targetOutline.image = outlineTexture;
            }
            float scale = Mathf.Min(box.width / source.width, box.height / source.height);
            float width = outlineTexture.width * scale;
            targetOutline.style.width = width;
            targetOutline.style.height = outlineTexture.height * scale;
            targetOutline.style.left = (box.width - width) * .5f;
            targetOutline.style.bottom = -OutlinePadding * scale;
        }

        private static Texture2D CreateTargetOutline(Texture2D source)
        {
            int width = source.width + 2 * OutlinePadding;
            int height = source.height + 2 * OutlinePadding;
            var art = source.GetPixels32();
            var pixels = new Color32[width * height];
            // Grow the silhouette into the padding, then remove the interior.
            for (int y = 0; y < source.height; y++)
            for (int x = 0; x < source.width; x++)
            {
                if (art[y * source.width + x].a < 128) continue;
                int center = (y + OutlinePadding) * width + x + OutlinePadding;
                for (int dy = -OutlinePadding; dy <= OutlinePadding; dy++)
                for (int dx = -OutlinePadding; dx <= OutlinePadding; dx++)
                {
                    int d = dx * dx + dy * dy;
                    if (d > OutlinePadding * OutlinePadding) continue;
                    int index = center + dy * width + dx;
                    if (d <= 2) pixels[index] = new Color32(255, 232, 129, 255);
                    else if (pixels[index].a == 0) pixels[index] = new Color32(255, 156, 39, 200);
                }
            }
            for (int y = 0; y < source.height; y++)
            for (int x = 0; x < source.width; x++)
                if (art[y * source.width + x].a >= 128)
                    pixels[(y + OutlinePadding) * width + x + OutlinePadding] = default;

            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Target outline", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        private void OnArenaResized(GeometryChangedEvent evt)
        {
            // Centers are 14% apart. Fit the entire 136px unit, including its HUD, inside 12.5%.
            Rect area = evt.newRect;
            if (area.width <= 0 || area.height <= 0) return;
            float scale = Mathf.Min(area.width * .125f / 136f, area.height / 430f);
            foreach (var view in enemyViews)
                view.Root.style.scale = new Scale(new Vector3(scale, scale, 1f));
        }

        private void BindStage()
        {
            stageBackground = battleView.Q<Image>("stage-background");
            stageFloor = battleView.Q<Image>("stage-floor");
            playerPortrait = battleView.Q("player-portrait");
            arena = battleView.Q("battle-arena");
            targetOutline = new Image { pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.StretchToFill };
            targetOutline.style.position = Position.Absolute;
            for (int i = 0; i < enemyViews.Length; i++)
            {
                var unit = arena.Q($"enemy-{i + 1}");
                unit.pickingMode = PickingMode.Position;
                unit.RegisterCallback<ClickEvent, int>(OnEnemyClicked, i + 1);
                enemyViews[i] = new EnemyView(unit);
            }
            arena.RegisterCallback<GeometryChangedEvent>(OnArenaResized);
            stageBackground.RegisterCallback<GeometryChangedEvent>(OnStageResized);
            stageFloor.RegisterCallback<GeometryChangedEvent>(OnStageResized);
        }

        private void UnbindStage()
        {
            StopEdgeLights();
            ReleaseTable();
            attackEffects?.Dispose();
            attackEffects = null;
            foreach (var view in enemyViews)
                view?.Root.UnregisterCallback<ClickEvent, int>(OnEnemyClicked);
            if (targetOutline != null) ShowTargetOutline(null);
            if (outlineTexture) Destroy(outlineTexture);
            outlineTexture = null;
            targetOutline = null;
            arena?.UnregisterCallback<GeometryChangedEvent>(OnArenaResized);
            stageBackground?.UnregisterCallback<GeometryChangedEvent>(OnStageResized);
            stageFloor?.UnregisterCallback<GeometryChangedEvent>(OnStageResized);
            travelerAnimator = null;
            ReleasePortraitTexture();
            paperIdle?.Dispose();
            paperIdle = null;
        }

        private void ReleasePortraitTexture()
        {
            if (travelerImage == null) return;
            playerPortrait.UnregisterCallback<GeometryChangedEvent>(OnPortraitResized);
            playerPortrait.style.backgroundImage = StyleKeyword.Null;
            travelerImage.RemoveFromHierarchy();
            travelerImage = null;
            if (travelerTexture == null) return;
            if (travelerCamera)
            {
                travelerCamera.gameObject.SetActive(false);
                travelerCamera.enabled = true;
                travelerCamera.targetTexture = null;
                travelerCamera.ResetAspect();
            }
            travelerTexture.Release();
            Destroy(travelerTexture);
            travelerTexture = null;
        }

        private void ShowBattleView()
        {
            attackEffects?.Reset();
            mapView.Hide();
            battleView.style.display = DisplayStyle.Flex;
            foreach (var view in enemyViews) view.Root.style.display = DisplayStyle.None;
            DrawEnemies();
            OpenTable();
            if (paperIdle != null && paperIdle.Character != character)
            {
                ReleasePortraitTexture();
                paperIdle.Dispose();
                paperIdle = null;
            }
            paperIdle ??= PaperIdlePortrait.Load(character);
            if (paperIdle != null)
                attackEffects ??= new TravelerAttackEffects(arena, playerPortrait);
            travelerAnimator = travelerCamera ? SelectBattleActor() : null;
            if (travelerAnimator) ShowTraveler();
            else
            {
                if (travelerCamera) travelerCamera.gameObject.SetActive(false);
                if (travelerImage != null) travelerImage.style.display = DisplayStyle.None;
                playerPortrait.style.backgroundImage = StyleKeyword.Null;
            }
            if (paperIdle != null) ShowPaperIdle();
            DrawStage();
        }

        private Animator SelectBattleActor()
        {
            // Both characters share the portrait camera, timing and combat triggers.
            if (!travelerActor) travelerActor = travelerCamera.GetComponentInChildren<Animator>(true);
            if (character == RunCharacter.Trickster && !tricksterActor && travelerActor)
            {
                var prefab = Resources.Load<GameObject>("Trickster_Original");
                if (prefab && prefab.TryGetComponent<Animator>(out var actor) && actor.runtimeAnimatorController)
                {
                    var anchor = travelerActor.transform;
                    tricksterActor = Instantiate(actor, anchor.parent, false);
                    var pose = tricksterActor.transform;
                    pose.localPosition = anchor.localPosition;
                    pose.localRotation = anchor.localRotation;
                    pose.localScale = anchor.localScale;
                    foreach (var part in tricksterActor.GetComponentsInChildren<Renderer>(true))
                        part.gameObject.layer = travelerActor.gameObject.layer;
                }
            }
            var selected = character == RunCharacter.Traveler ? travelerActor :
                character == RunCharacter.Trickster ? tricksterActor : null;
            if (travelerActor) travelerActor.gameObject.SetActive(selected == travelerActor);
            if (tricksterActor) tricksterActor.gameObject.SetActive(selected == tricksterActor);
            return selected;
        }

        private void HideBattleView()
        {
            StopEdgeLights();
            attackEffects?.Reset();
            battleView.style.display = DisplayStyle.None;
            if (tableRig) tableRig.SetActive(false);
            if (travelerCamera) travelerCamera.gameObject.SetActive(false);
        }

        private void ShowTraveler()
        {
            // The horizontal cane extends beyond the standing portrait. Keep the
            // camera height and foot position fixed when adding horizontal room.
            const int height = 640;
            int width = character == RunCharacter.Trickster ? 1024 : height;
            if (travelerTexture != null && travelerTexture.width != width) ReleasePortraitTexture();
            if (travelerTexture == null)
            {
                // The battle HUD is a screen-space panel. Capture only the prefab on a transparent background.
                travelerTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Traveler Portrait", wrapMode = TextureWrapMode.Clamp
                };
                if (!travelerTexture.Create())
                {
                    Destroy(travelerTexture);
                    travelerTexture = null;
                    return;
                }
                travelerCamera.targetTexture = travelerTexture;
                travelerCamera.aspect = (float)width / height;
            }
            ShowPortrait(travelerTexture);
            travelerCamera.gameObject.SetActive(true);
            StartTravelerIdle();
        }

        private void ShowPortrait(RenderTexture texture)
        {
            if (travelerImage == null)
            {
                travelerImage = new Image { pickingMode = PickingMode.Ignore };
                travelerImage.style.position = Position.Absolute;
                playerPortrait.Add(travelerImage);
                playerPortrait.RegisterCallback<GeometryChangedEvent>(OnPortraitResized);
            }
            if (travelerCamera) travelerCamera.enabled = texture == travelerTexture;
            playerPortrait.style.backgroundImage = StyleKeyword.None;
            travelerImage.image = texture;
            travelerImage.uv = new Rect(0, 0, 1, 1);
            travelerImage.style.display = DisplayStyle.Flex;
            SizeTraveler();
        }

        private void ShowPaperIdle()
        {
            paperIdle.StartIdle();
            ShowPortrait(paperIdle.Output);
            travelerImage.tintColor = Color.white;
        }

        private void LateUpdate()
        {
            PositionTable();
            UpdateEdgeLights();
            // Coin and hit poses end explicitly. Victory and death last until the next battle.
            if (paperIdle == null || paperIdle.HasMotion || popupOpen ||
                battleView.style.display.value != DisplayStyle.Flex) return;

            // Keep the animator alive for combat triggers, but render its camera only during actions.
            bool action = HasTraveler && travelerTexture &&
                (travelerAnimator.IsInTransition(0) ||
                 !travelerAnimator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer.Idle"));
            if (action)
            {
                if (travelerImage.image != travelerTexture) ShowPortrait(travelerTexture);
            }
            else if (travelerImage.image != paperIdle.Output) ShowPaperIdle();
            else if (paperIdle.Tick(Time.unscaledDeltaTime)) SizeTraveler();
        }

        private void OnPortraitResized(GeometryChangedEvent evt) => SizeTraveler();

        private void SizeTraveler()
        {
            // Fit the standing pose above the HP bar, keeping room for the extended arm and raised sword.
            Rect slot = playerPortrait.contentRect;
            if (!(slot.width > 0 && slot.height > 0)) return;
            if (paperIdle != null && travelerImage.image == paperIdle.Output)
            {
                paperIdle.Fit(travelerImage, slot);
                return;
            }
            travelerImage.style.bottom = 0;
            const float standingHeight = 13.5f;
            float side = Mathf.Min(slot.width, slot.height) * (2f * travelerCamera.orthographicSize / standingHeight);
            float width = side * travelerTexture.width / travelerTexture.height;
            travelerImage.style.width = width;
            travelerImage.style.height = side;
            travelerImage.style.left = (slot.width - width) * 0.5f;
        }

        private void OnStageResized(GeometryChangedEvent evt) => DrawStage();

        private void DrawStage()
        {
            var room = CurrentRoom;
            Rect wall = stageBackground.contentRect;
            Rect floor = stageFloor.contentRect;
            if (room == null || !(wall.width > 0 && wall.height > 0 && floor.height > 0)) return;

            // Recreate the same framing on resize and retry without consuming any gameplay rolls.
            int roomId = room.Floor * ExpeditionMap.Columns + room.Column;
            var random = new System.Random(unchecked(map.Seed * 397 ^ roomId));
            bool boss = room.Kind == RoomKind.Boss;
            int row = boss ? 0 : random.Next(WallTops.Length);

            // Both layers share one scale. Keep the base of the wall visible on wide displays.
            float scale = Mathf.Min(WallHeight / wall.height, StageWidth / wall.width);
            float width = wall.width * scale;
            float wallHeight = wall.height * scale;
            // The floor now spans the whole view, including the area concealed by the wall.
            float floorHeight = Mathf.Min(StageHeight, floor.height * scale);
            float maxX = Mathf.Max(0, StageWidth - width);
            float wallX = boss ? Mathf.Clamp(VaultDoorCenter - width / 2, 0, maxX)
                               : (float)random.NextDouble() * maxX;
            float floorX = (float)random.NextDouble() * maxX;
            float floorY = (float)random.NextDouble() * (StageHeight - floorHeight);

            SetStageCrop(stageBackground, wallX, WallTops[row] + WallHeight - wallHeight, width, wallHeight);
            SetStageCrop(stageFloor, floorX, floorY, width, floorHeight);
        }

        private static void SetStageCrop(Image layer, float x, float y, float width, float height)
        {
            // UVs use the bottom left as origin and remain valid if Unity downsizes the texture.
            layer.uv = new Rect(x / StageWidth, 1f - (y + height) / StageHeight,
                width / StageWidth, height / StageHeight);
        }
    }
}
