using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        [SerializeField] private GameObject casinoTable, recoveryMarks, previewMarks;
        [SerializeField] private CopperCoinView copperCoin;
        [SerializeField] private Shader coinOutlineShader;

        private const float TableWidth = 1.6f, TableAngle = 53f;
        // In orthographic half-heights, the top edge is at 1. Place the lamp 25% above it.
        private const float LampScreenHeight = 1.5f;
        private const int TableLayer = 30;
        // UniversalRP renderer 0 remains Renderer2D for all other cameras.
        private const int TableRendererIndex = 1;
        private readonly Dictionary<CoinEffect, Mesh> coinMarks = new();
        private readonly Dictionary<(CoinEffect, int), Mesh> previewRows = new();
        private readonly Mesh[] digits = new Mesh[10];
        private Mesh divider;
        private Material previewMetal;
        private readonly List<CopperCoinView> tableCoins = new();
        private GameObject tableRig;
        private Transform tabletop;
        private Camera tableCamera;
        private RenderTexture tableTexture;
        private Image tableImage;
        private VisualElement coinTray;
        private RenderTexture neutralMetal;
        private Quaternion facing;

        private void OpenTable()
        {
            if (tableRig)
            {
                tableRig.SetActive(true);
                return;
            }
            if (!casinoTable || !copperCoin || !recoveryMarks || !coinOutlineShader) return;
            tableImage = battleView.Q<Image>("table-stage");
            coinTray = battleView.Q("coin-tray");
            tableRig = new GameObject("Battle tabletop");
            // Keep this isolated from the main and portrait cameras.
            tableRig.transform.position = Vector3.down * 100f;
            tabletop = Instantiate(casinoTable, tableRig.transform, false).transform;
            PrepareTableModel(tabletop);
            var rail = tabletop.GetComponentsInChildren<MeshRenderer>();
            foreach (var part in rail)
            {
                if (part.sharedMaterial.name != "MAT_Table_Mahogany") continue;
                // The curved wooden rim belongs on the far (+Z) edge.
                if (part.bounds.center.z < 0f) tabletop.localRotation = Quaternion.Euler(0, 180, 0);
                break;
            }
            facing = tabletop.localRotation;
            foreach (var source in new[] { copperCoin.gameObject, recoveryMarks })
            {
                foreach (var filter in source.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (System.Enum.TryParse(filter.name, out CoinEffect effect))
                        coinMarks[effect] = filter.sharedMesh;
                }
            }

            if (previewMarks)
            {
                foreach (var filter in previewMarks.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.name == "Divider")
                    {
                        divider = filter.sharedMesh;
                        previewMetal = filter.GetComponent<MeshRenderer>().sharedMaterial;
                    }
                    else if (filter.name.StartsWith("Digit") && int.TryParse(filter.name.Substring(5), out int digit)
                        && (uint)digit < digits.Length)
                        digits[digit] = filter.sharedMesh;
                }
            }

            CreateTableLighting();
            tableCamera = new GameObject("Table camera").AddComponent<Camera>();
            tableCamera.enabled = false;
            var data = tableCamera.GetUniversalAdditionalCameraData();
            data.SetRenderer(TableRendererIndex);
            data.renderShadows = true;
            data.renderPostProcessing = false;
            tableCamera.transform.SetParent(tableRig.transform, false);
            tableCamera.transform.localRotation = Quaternion.Euler(TableAngle, 0, 0);
            tableCamera.orthographic = true;
            tableCamera.clearFlags = CameraClearFlags.SolidColor;
            tableCamera.backgroundColor = Color.clear;
            tableCamera.cullingMask = 1 << TableLayer;
            tableCamera.nearClipPlane = .01f;
            tableCamera.allowHDR = false;
            tableCamera.useOcclusionCulling = false;
            BindCoinOutline();
        }

        // TagManager rendering layers 1..3 are dedicated to hand slots. Bit 0 keeps the base lights.
        private static uint CoinLightMask(int slot) => 1u << (slot + 1);

        private static void PrepareTableModel(Transform model, int slot = -1)
        {
            bool isCoin = slot >= 0;
            uint mask = 1u;
            if (isCoin) mask |= CoinLightMask(slot);
            else
                for (int i = 0; i < CoinBattle.HandSize; i++) mask |= CoinLightMask(i);
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.gameObject.layer = TableLayer;
                part.renderingLayerMask = mask;
                part.shadowCastingMode = isCoin ? ShadowCastingMode.On : ShadowCastingMode.Off;
                part.receiveShadows = true;
                part.reflectionProbeUsage = ReflectionProbeUsage.Simple;
                if (isCoin) continue;

                // Tint only this instance. Retain the imported Lit material and its normal/roughness maps.
                bool cloth = part.sharedMaterial.name == "MAT_Table_Felt";
                var properties = new MaterialPropertyBlock();
                properties.SetColor("_BaseColor", cloth
                    ? new Color(.39f, .54f, .63f) : new Color(.83f, .78f, .74f));
                if (cloth) properties.SetFloat("_Smoothness", .45f);
                part.SetPropertyBlock(properties);
            }
        }

        private Texture NeutralMetalAtlas()
        {
            if (neutralMetal) return neutralMetal;
            var source = copperCoin.GetComponentInChildren<MeshRenderer>(true).sharedMaterial.GetTexture("_BaseMap");
            neutralMetal = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Neutral metal wear", useMipMap = true, autoGenerateMips = true,
                filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            var previous = RenderTexture.active;
            Graphics.Blit(source, neutralMetal, contourMaterial, atlasPass);
            RenderTexture.active = previous;
            return neutralMetal;
        }

        // Each effect/power pair shares one row across slots, grades and turns.
        private Mesh PreviewRow(BattleCoin coin, CoinEffect effect, Mesh icon)
        {
            int power = coin.PowerFor(effect);
            if (previewRows.TryGetValue((effect, power), out var row)) return row;
            if ((uint)power >= digits.Length || !digits[power] || !digits[power].isReadable || !icon.isReadable)
                return null;
            row = CopperCoinView.MakePreviewRow(icon, digits[power]);
            previewRows.Add((effect, power), row);
            return row;
        }

        private CopperCoinView DealCoin(int slot, BattleCoin coin, float yaw)
        {
            if (!tableCamera || !divider || !divider.isReadable || !previewMetal ||
                !coinMarks.TryGetValue(coin.Heads, out var front) ||
                !coinMarks.TryGetValue(coin.Tails, out var back)) return null;
            var upper = PreviewRow(coin, coin.Heads, front);
            var lower = PreviewRow(coin, coin.Tails, back);
            if (!upper || !lower) return null;
            while (tableCoins.Count <= slot)
            {
                var instance = Instantiate(copperCoin, tableRig.transform, false);
                PrepareTableModel(instance.transform, tableCoins.Count);
                instance.transform.localRotation = facing;
                tableCoins.Add(instance);
            }
            var view = tableCoins[slot];
            if (!view.enabled) return null;
            view.gameObject.SetActive(true);
            view.SetPreview(upper, lower, divider, previewMetal, coin.IsUpgraded);
            view.SetFaces(front, back, coin.Grade, coin.Grade == CoinGrade.Copper ? null : NeutralMetalAtlas());
            view.Place(yaw);
            return view;
        }

        private void PositionTable()
        {
            if (!tableCamera) return;
            if (battleView.style.display.value != DisplayStyle.Flex)
            {
                tableCamera.enabled = false;
                return;
            }
            Rect frame = tableImage.worldBound;
            if (!(frame.width > 0 && frame.height > 0 && coinTray.layout.height > 0)) return;

            // UI Toolkit measures panel points. Match the projected rim and coin centres to them.
            float unit = TableWidth / frame.width;
            float sin = Mathf.Sin(TableAngle * Mathf.Deg2Rad);
            float cos = Mathf.Cos(TableAngle * Mathf.Deg2Rad);
            float span = (coinTray.layout.height - 18f) * unit / sin;
            float depthScale = (span + .014f) / .223f;
            // The baize stays at Y = 0. Give the raised wooden lip a visible front edge.
            tabletop.localScale = new Vector3(1f, 1.55f, depthScale);
            float nearZ = .078f * depthScale - span;
            float halfHeight = frame.height * unit * .5f;
            Vector3 focus = Vector3.forward * (nearZ + halfHeight / sin);
            // Include the whole cone in depth, even when the table is viewed in a tall window.
            // Moving an orthographic camera along its axis preserves the projected coin positions.
            float lampHeight = (1f + LampScreenHeight) * halfHeight / cos;
            float cameraDistance = Mathf.Max(1.65f, halfHeight * cos / sin + lampHeight * sin + .25f);
            tableCamera.transform.localPosition = focus - tableCamera.transform.forward * cameraDistance;
            tableCamera.farClipPlane = cameraDistance + 1f;
            tableCamera.orthographicSize = halfHeight;
            int width = Mathf.Clamp(Screen.width, 1024, 2560);
            int height = Mathf.Max(1, Mathf.RoundToInt(width * frame.height / frame.width));
            if (!tableTexture || tableTexture.width != width || tableTexture.height != height)
            {
                ReleaseTableTexture();
                tableTexture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
                {
                    name = "Combat table and coins", wrapMode = TextureWrapMode.Clamp
                };
                tableTexture.Create();
                tableCamera.targetTexture = tableTexture;
                tableImage.image = tableTexture;
            }
            tableCamera.aspect = frame.width / frame.height;
            foreach (var card in cards)
            {
                if (!card.Model) continue;
                Rect box = card.Button.worldBound;
                if (!(box.width > 6f)) continue;
                float diameter = (box.width - 6f) * unit;
                float scale = diameter / .0736f;
                float x = (box.center.x - frame.center.x) * unit;
                float y = .00374f * scale;
                float z = nearZ + ((frame.yMax - box.center.y) * unit - y * cos) / sin;
                // Real lift projects upward at the same angle as the table. Shadows stay on the felt.
                float lift = card.Lift * unit / cos;
                // A standing coin rests one radius above the felt instead of half its thickness.
                lift += card.Model.EdgeRise * (diameter * .5f - y);
                var coin = card.Model.transform;
                coin.localScale = Vector3.one * scale;
                coin.localPosition = new Vector3(x, y + lift, z);
            }
            tableCamera.enabled = true;
        }

        private void ReleaseTableTexture()
        {
            ReleaseCoinMask();
            if (!tableTexture) return;
            if (tableCamera) tableCamera.targetTexture = null;
            tableImage.image = null;
            tableTexture.Release();
            Destroy(tableTexture);
            tableTexture = null;
        }

        private void ReleaseTable()
        {
            ReleaseStandingBeams();
            UnbindCoinOutline();
            ReleaseTableTexture();
            if (tableCamera) tableCamera.enabled = false;
            if (tableRig) Destroy(tableRig);
            if (neutralMetal)
            {
                neutralMetal.Release();
                Destroy(neutralMetal);
                neutralMetal = null;
            }
            if (tableReflections) Destroy(tableReflections);
            tableCoins.Clear();
            coinMarks.Clear();
            foreach (var row in previewRows.Values) Destroy(row);
            previewRows.Clear();
            System.Array.Clear(digits, 0, digits.Length);
            divider = null;
            previewMetal = null;
            tableRig = null;
            tableCamera = null;
        }
    }
}
