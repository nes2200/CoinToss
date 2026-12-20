using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        [Header("Table lighting")]
        [SerializeField, Min(0f)] private float tableKeyIntensity = 1.45f;
        [SerializeField, Min(0f)] private float tableSpotIntensity = .52f;
        [SerializeField, Min(0f)] private float tableReflectionIntensity = .88f;
        [SerializeField, Min(0f)] private float standingCoinIntensity = 4.8f;
        [SerializeField] private Shader standingBeamShader;
        [SerializeField, Range(0f, 1f)] private float standingBeamOpacity = .24f;
        private Cubemap tableReflections;
        private UniversalAdditionalLightData keyLightData;
        private sealed class StandingLight
        {
            public Light Spot;
            public MeshRenderer Beam;
            public Material Material;
            public CopperCoinView Coin;
            public float Angle;
            public float Age;
        }

        private readonly StandingLight[] edgeLights = new StandingLight[CoinBattle.HandSize];
        private readonly System.Random lightRandom = new System.Random();
        private Mesh beamMesh;
        private float endFade = 1f;
        private bool beamDepthEnabled;

        private void CreateTableLighting()
        {
            var rig = new GameObject("Lighting").transform;
            rig.SetParent(tableRig.transform, false);

            Light MakeLight(string label, LightType type, Vector3 position, Color color, float intensity)
            {
                var light = new GameObject(label).AddComponent<Light>();
                light.transform.SetParent(rig, false);
                light.transform.localPosition = position;
                light.transform.localRotation = Quaternion.LookRotation(-position);
                light.type = type;
                light.cullingMask = 1 << TableLayer;
                light.color = color;
                light.intensity = intensity;
                return light;
            }

            var key = MakeLight("Key (soft shadows)", LightType.Directional,
                new Vector3(-.88f, .79f, .62f), new Color(1f, .91f, .79f), tableKeyIntensity);
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .92f;
            keyLightData = key.GetUniversalAdditionalLightData();
            keyLightData.usePipelineSettings = false;
            keyLightData.customShadowLayers = true;
            RefreshKeyShadowLayers();
            // At this scale the default shadow offset can hide the contact under a 7 mm coin.
            key.shadowBias = .22f;
            key.shadowNormalBias = .16f;

            var spot = MakeLight("Felt centre", LightType.Spot,
                new Vector3(.08f, .82f, .19f), new Color(.88f, .95f, 1f), tableSpotIntensity);
            spot.range = 1.7f;
            spot.spotAngle = 87f;
            spot.innerSpotAngle = 26f;
            spot.shadows = LightShadows.None;

            if (standingBeamShader) beamMesh = CreateBeamMesh();
            for (int slot = 0; slot < edgeLights.Length; slot++)
            {
                var lamp = MakeLight($"Standing coin {slot + 1}", LightType.Spot,
                    new Vector3(-.15f, 1f, 0f), new Color(1f, .83f, .57f), 0f);
                lamp.enabled = false;
                lamp.shadows = LightShadows.Soft;
                lamp.shadowStrength = 1f;
                lamp.shadowNearPlane = .01f;
                lamp.shadowBias = .35f;
                lamp.shadowNormalBias = .2f;
                var data = lamp.GetUniversalAdditionalLightData();
                data.usePipelineSettings = false;
                // The table receives every spot. Only this slot casts shadows for it.
                data.renderingLayers = CoinLightMask(slot);
                data.customShadowLayers = true;
                data.shadowRenderingLayers = CoinLightMask(slot);
                var state = new StandingLight { Spot = lamp };
                edgeLights[slot] = state;
                if (beamMesh) CreateStandingBeam(state);
            }

            // The main scene has no skybox. Supply the metals with a local studio reflection
            // even on quality levels where realtime reflection cameras are disabled.
            tableReflections = MakeTableReflections();
            var probe = new GameObject("Table reflection").AddComponent<ReflectionProbe>();
            probe.transform.SetParent(rig, false);
            probe.transform.localPosition = Vector3.up * .4f;
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = tableReflections;
            probe.intensity = tableReflectionIntensity;
            probe.size = new Vector3(3f, 2f, 2f);
            probe.blendDistance = .06f;
            probe.boxProjection = false;
            probe.cullingMask = 1 << TableLayer;
        }

        private static Mesh CreateBeamMesh()
        {
            // The apex is the light's origin. Local +Z follows the spotlight axis.
            const int sides = 48;
            var vertices = new Vector3[sides + 2];
            var triangles = new int[sides * 6];
            vertices[1] = Vector3.forward;
            for (int i = 0; i < sides; i++)
            {
                float angle = 2f * Mathf.PI * i / sides;
                int current = i + 2;
                int next = (i + 1) % sides + 2;
                vertices[current] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 1f);
                int index = i * 6;
                triangles[index] = 0;
                triangles[index + 1] = next;
                triangles[index + 2] = current;
                triangles[index + 3] = 1;
                triangles[index + 4] = current;
                triangles[index + 5] = next;
            }

            var mesh = new Mesh { name = "Standing coin cone", vertices = vertices, triangles = triangles };
            mesh.UploadMeshData(true);
            return mesh;
        }

        private void CreateStandingBeam(StandingLight state)
        {
            state.Material = new Material(standingBeamShader) { name = state.Spot.name + " shaft" };
            var cone = new GameObject("Light shaft") { layer = TableLayer };
            cone.transform.SetParent(state.Spot.transform, false);
            cone.AddComponent<MeshFilter>().sharedMesh = beamMesh;
            var standingBeam = cone.AddComponent<MeshRenderer>();
            state.Beam = standingBeam;
            standingBeam.enabled = false;
            standingBeam.sharedMaterial = state.Material;
            standingBeam.shadowCastingMode = ShadowCastingMode.Off;
            standingBeam.receiveShadows = false;
            standingBeam.lightProbeUsage = LightProbeUsage.Off;
            standingBeam.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        private void SetBeamDepth(bool enabled)
        {
            if (beamDepthEnabled == enabled) return;
            beamDepthEnabled = enabled;
            if (tableCamera) tableCamera.GetUniversalAdditionalCameraData().requiresDepthTexture = enabled;
        }

        private void ReleaseStandingBeams()
        {
            StopEdgeLights();
            keyLightData = null;
            for (int slot = 0; slot < edgeLights.Length; slot++)
            {
                var state = edgeLights[slot];
                if (state != null && state.Material) Destroy(state.Material);
                edgeLights[slot] = null;
            }
            if (beamMesh) Destroy(beamMesh);
            beamMesh = null;
        }

        private void RefreshKeyShadowLayers()
        {
            if (!keyLightData) return;
            // All coins share the default lighting layer. Only use slot bits for shadow casters.
            uint casters = 0;
            for (int slot = 0; slot < edgeLights.Length; slot++)
            {
                var state = edgeLights[slot];
                if (state == null || !state.Coin) casters |= CoinLightMask(slot);
            }
            keyLightData.shadowRenderingLayers = casters;
        }

        private void StartEdgeLight(int slot, CopperCoinView coin)
        {
            var state = edgeLights[slot];
            if (state == null || state.Coin == coin) return;
            // Sample once per landing, independently of gameplay RNG. Avoid near-parallel pairs.
            const float limit = 20f, separation = 8f;
            float angle = Mathf.Lerp(-limit, limit, (float)lightRandom.NextDouble());
            foreach (var other in edgeLights)
            {
                if (other == null || !other.Coin || Mathf.Abs(other.Angle - angle) >= separation) continue;
                angle = other.Angle >= 0f
                    ? Mathf.Lerp(-limit, other.Angle - separation, (float)lightRandom.NextDouble())
                    : Mathf.Lerp(other.Angle + separation, limit, (float)lightRandom.NextDouble());
            }
            state.Coin = coin;
            RefreshKeyShadowLayers();
            state.Angle = angle;
            state.Age = 0f;
            float slope = Mathf.Tan(angle * Mathf.Deg2Rad) * Mathf.Cos(TableAngle * Mathf.Deg2Rad);
            state.Spot.transform.localRotation = Quaternion.LookRotation(new Vector3(-slope, -1f, 0f), Vector3.forward);
        }

        private void DisableEdgeLight(StandingLight state)
        {
            if (state.Spot) state.Spot.enabled = false;
            if (state.Beam) state.Beam.enabled = false;
            state.Coin = null;
            RefreshKeyShadowLayers();
        }

        private void StopEdgeLights()
        {
            foreach (var state in edgeLights)
                if (state != null) DisableEdgeLight(state);
            SetBeamDepth(false);
            endFade = 1f;
        }

        // Fade inside the existing end-of-turn pause, without delaying the next deal.
        private IEnumerator WaitForTurnEnd(float seconds)
        {
            while (seconds > 0f)
            {
                yield return null;
                if (popupOpen) continue;
                seconds -= Time.unscaledDeltaTime;
                endFade = Mathf.SmoothStep(0f, 1f, seconds / .25f);
            }
        }

        // PositionTable has already placed the upright coin one radius above the felt.
        private void UpdateEdgeLights()
        {
            bool anyBeam = false;
            foreach (var state in edgeLights)
            {
                if (state == null || !state.Spot) continue;
                if (!state.Coin || !state.Coin.isActiveAndEnabled)
                {
                    if (state.Spot.enabled || state.Coin) DisableEdgeLight(state);
                    continue;
                }
                if (!popupOpen) state.Age += Time.unscaledDeltaTime;
                float strength = Mathf.SmoothStep(0f, 1f, state.Age / .15f)
                    * Mathf.SmoothStep(1f, .75f, Mathf.InverseLerp(.15f, .5f, state.Age));
                UpdateEdgeLight(state, strength * endFade);
                if (state.Beam && state.Beam.enabled) anyBeam = true;
            }
            SetBeamDepth(anyBeam);
        }

        private void UpdateEdgeLight(StandingLight state, float strength)
        {
            var edgeSpot = state.Spot;
            Vector3 target = state.Coin.transform.localPosition;
            float coinRadius = target.y;
            if (!(coinRadius > 0f)) return;

            // Project the aim point onto the camera's up axis, then extend the ray past the top.
            target.y *= .5f;
            Vector3 toLamp = edgeSpot.transform.localRotation * Vector3.back;
            Vector3 cameraUp = tableCamera.transform.localRotation * Vector3.up;
            float aimHeight = Vector3.Dot(target - tableCamera.transform.localPosition, cameraUp);
            float rise = LampScreenHeight * tableCamera.orthographicSize - aimHeight;
            float distance = Mathf.Max(6f * coinRadius, rise / Vector3.Dot(toLamp, cameraUp));
            edgeSpot.transform.localPosition = target + toLamp * distance;

            // Preserve the original 32 / 16 degree footprint at six coin radii.
            float poolRadius = 6f * coinRadius * Mathf.Tan(16f * Mathf.Deg2Rad);
            float coreRadius = 6f * coinRadius * Mathf.Tan(8f * Mathf.Deg2Rad);
            edgeSpot.spotAngle = 2f * Mathf.Rad2Deg * Mathf.Atan2(poolRadius, distance);
            edgeSpot.innerSpotAngle = 2f * Mathf.Rad2Deg * Mathf.Atan2(coreRadius, distance);
            edgeSpot.range = distance * 1.8f;
            // Compensate for inverse-square falloff when the UI resizes the table.
            edgeSpot.intensity = standingCoinIntensity * distance * distance * strength;
            edgeSpot.enabled = edgeSpot.intensity > 0f;

            var standingBeam = state.Beam;
            if (!standingBeam) return;
            standingBeam.enabled = edgeSpot.enabled && standingBeamOpacity > 0f;
            if (!standingBeam.enabled) return;
            var beamMaterial = state.Material;
            float length = edgeSpot.range;
            float radius = poolRadius * length / distance;
            standingBeam.transform.localScale = new Vector3(radius, radius, length);
            Color tint = edgeSpot.color;
            tint.a = standingBeamOpacity * strength;
            beamMaterial.SetColor("_BeamTint", tint);
            beamMaterial.SetFloat("_PoolRadius", poolRadius);
            Vector3 centre = state.Coin.transform.position;
            beamMaterial.SetVector("_CoinSphere", new Vector4(centre.x, centre.y, centre.z, coinRadius));
            beamMaterial.SetFloat("_FeltY", tableRig.transform.position.y);
        }

        private static Cubemap MakeTableReflections()
        {
            const int size = 64;
            var cube = new Cubemap(size, TextureFormat.RGBAHalf, true) { name = "Table softboxes" };
            var broad = new Vector3(-.36f, .78f, .54f).normalized;
            var edge = new Vector3(.66f, .35f, -.68f).normalized;
            for (int mip = 0; mip < cube.mipmapCount; mip++)
            {
                int width = size >> mip;
                float roughness = mip / (float)(cube.mipmapCount - 1);
                float focus = Mathf.Lerp(1f, .025f, Mathf.Sqrt(roughness));
                var pixels = new ushort[width * width * 4];
                for (int face = 0; face < 6; face++)
                {
                    for (int y = 0; y < width; y++)
                    for (int x = 0; x < width; x++)
                    {
                        float u = (2f * x + 1f) / width - 1f;
                        float v = (2f * y + 1f) / width - 1f;
                        Vector3 d = face switch
                        {
                            0 => new Vector3(1, -v, -u),
                            1 => new Vector3(-1, -v, u),
                            2 => new Vector3(u, 1, v),
                            3 => new Vector3(u, -1, -v),
                            4 => new Vector3(u, -v, 1),
                            _ => new Vector3(-u, -v, -1)
                        };
                        d.Normalize();
                        float key = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, broad)), 21f * focus);
                        float rim = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(d, edge)), 43f * focus);
                        Color c = Color.Lerp(new Color(.035f, .075f, .052f), new Color(.38f, .36f, .33f), .5f + .5f * d.y);
                        c += new Color(3.1f, 2.7f, 2.2f) * (key * focus);
                        c += new Color(1.35f, 1.65f, 2f) * (rim * focus);
                        int index = (y * width + x) * 4;
                        pixels[index] = Mathf.FloatToHalf(c.r);
                        pixels[index + 1] = Mathf.FloatToHalf(c.g);
                        pixels[index + 2] = Mathf.FloatToHalf(c.b);
                        pixels[index + 3] = Mathf.FloatToHalf(1f);
                    }
                    cube.SetPixelData(pixels, mip, (CubemapFace)face);
                }
            }
            cube.Apply(false, true);
            return cube;
        }
    }
}
