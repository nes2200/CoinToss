using System.Collections;
using UnityEngine;

namespace CoinToss
{
    [DisallowMultipleComponent]
    public sealed class CopperCoinView : MonoBehaviour
    {
        [SerializeField] private Transform model;
        [SerializeField, Range(-8f, 8f)] private float placementYaw;

        private static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Flash = new Color(1.55f, .66f, .19f);
        private static readonly Color Held = new Color(.28f, .095f, .022f);
        private MeshRenderer heads, tails, body, lit, preview;
        private Mesh previewMesh;
        private Color rowColor;
        private bool? fixedFace;
        private MeshFilter bodyFilter;
        private bool placed;
        private MaterialPropertyBlock glow;
        private Coroutine pulse;
        internal const float EdgeYaw = 67f;
        internal float EdgeRise { get; set; }

        // Both sockets use the same local axes. A pair can share the same mesh.
        internal void SetFaces(Mesh front, Mesh back, CoinGrade grade, Texture neutral)
        {
            heads.GetComponent<MeshFilter>().sharedMesh = front;
            tails.GetComponent<MeshFilter>().sharedMesh = back;
            Color tint = grade switch
            {
                CoinGrade.Iron => new Color(.78f, .87f, .97f),
                CoinGrade.Silver => new Color(1.16f, 1.23f, 1.31f),
                CoinGrade.Gold => new Color(1.36f, 1.1f, .51f),
                CoinGrade.Platinum => new Color(1.25f, 1.38f, 1.34f),
                _ => Color.white
            };
            foreach (var part in new[] { body, heads, tails, preview })
            {
                var materials = part.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!neutral)
                    {
                        part.SetPropertyBlock(null, i);
                        continue;
                    }
                    glow.Clear();
                    glow.SetTexture("_BaseMap", neutral);
                    glow.SetColor("_BaseColor", materials[i].GetColor("_BaseColor") * tint);
                    part.SetPropertyBlock(glow, i);
                }
            }
            rowColor = preview.sharedMaterial.GetColor("_BaseColor") * tint;
            fixedFace = null;
        }

        // Model space is in metres. Old face symbols point towards -Z, digits towards +Z.
        internal static Mesh MakePreviewRow(Mesh icon, Mesh digit)
        {
            var bounds = icon.bounds;
            float scale = .0158f / Mathf.Max(bounds.size.x, bounds.size.z);
            var center = new Vector3(bounds.center.x, 0f, bounds.center.z);
            var symbol = Matrix4x4.TRS(new Vector3(-.0072f, 0f, 0f), Quaternion.Euler(0f, 180f, 0f),
                new Vector3(scale, .00085f / bounds.max.y, scale)) * Matrix4x4.Translate(-center);
            // The face FBXs split the base and raised metal into separate submeshes.
            var parts = new CombineInstance[icon.subMeshCount + 1];
            for (int i = 0; i < icon.subMeshCount; i++)
                parts[i] = new CombineInstance { mesh = icon, subMeshIndex = i, transform = symbol };
            parts[icon.subMeshCount] = new CombineInstance
            {
                mesh = digit, transform = Matrix4x4.Translate(new Vector3(.0086f, 0f, 0f))
            };
            var row = new Mesh { name = $"{icon.name} {digit.name}" };
            row.CombineMeshes(parts, mergeSubMeshes: true);
            return row;
        }

        internal void SetPreview(Mesh upper, Mesh lower, Mesh divider, Material metal, bool upgraded)
        {
            // Correct the table's facing once. The small placement yaw still turns the engraving.
            preview.transform.localRotation = Quaternion.Inverse(transform.localRotation);
            const float offset = .0103f;
            var parts = new CombineInstance[upgraded ? 4 : 3];
            parts[0] = new CombineInstance { mesh = upper, transform = Matrix4x4.Translate(Vector3.forward * offset) };
            parts[1] = new CombineInstance { mesh = lower, transform = Matrix4x4.Translate(Vector3.back * offset) };
            parts[2] = new CombineInstance { mesh = divider, transform = Matrix4x4.identity };
            if (upgraded)
            {
                // Make room for a second, taller diamond on the right.
                parts[2].transform = Matrix4x4.Scale(new Vector3(.84f, 1f, 1f));
                parts[3] = new CombineInstance
                {
                    mesh = divider,
                    transform = Matrix4x4.TRS(Vector3.right * .0215f, Quaternion.identity,
                        new Vector3(.18f, 1f, 1.45f))
                };
            }
            // Keep both rows addressable for fate highlighting without rebuilding the mesh.
            previewMesh.Clear();
            previewMesh.CombineMeshes(parts, mergeSubMeshes: false);
            preview.sharedMaterials = upgraded ? new[] { metal, metal, metal, metal } : new[] { metal, metal, metal };
        }

        internal void SetFate(bool? face)
        {
            if (fixedFace == face) return;
            fixedFace = face;
            for (int i = 0; i < 2; i++)
            {
                bool chosen = face == (i == 0);
                bool muted = face.HasValue && !chosen;
                preview.GetPropertyBlock(glow, i);
                glow.SetColor("_BaseColor", muted ? rowColor * .32f : rowColor);
                glow.SetColor(Emission, chosen ? new Color(.08f, .68f, .43f)
                    : muted ? Color.black : preview.sharedMaterial.GetColor(Emission));
                preview.SetPropertyBlock(glow, i);
            }
        }

        // Only the resting body participates. The face, numbers and order badge stay untouched.
        internal MeshFilter OutlineBody => placed && isActiveAndEnabled ? bodyFilter : null;

        internal void Turn(float yaw, float pitch)
        {
            model.localRotation = Quaternion.Euler(0f, yaw, 0f)
                * Quaternion.AngleAxis(pitch, Vector3.right);
        }

        private void Awake()
        {
            glow = new MaterialPropertyBlock();
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (part.name == "Body") body = part;
                if (part.transform.parent.name == "Heads") heads = part;
                if (part.transform.parent.name == "Tails") tails = part;
            }
            if (!body || !heads || !tails)
            {
                Debug.LogError("CopperCoin requires Body and meshes under Heads and Tails.", this);
                enabled = false;
                return;
            }
            bodyFilter = body.GetComponent<MeshFilter>();
            // Create before PrepareTableModel assigns the table camera layer and shadows.
            var mark = new GameObject("Preview");
            mark.transform.SetParent(model, false);
            mark.transform.localPosition = heads.transform.parent.localPosition;
            previewMesh = new Mesh { name = "Coin preview" };
            mark.AddComponent<MeshFilter>().sharedMesh = previewMesh;
            preview = mark.AddComponent<MeshRenderer>();
            preview.enabled = false;
            model.localRotation = Quaternion.Euler(0f, placementYaw, 0f);
        }

        private void OnDestroy()
        {
            if (previewMesh) Destroy(previewMesh);
        }

        public void Place(float yaw)
        {
            if (!isActiveAndEnabled || heads == null || tails == null) return;
            ClearHighlight();
            placed = true;
            EdgeRise = 0f;
            model.localRotation = Quaternion.Euler(0f, Mathf.Clamp(yaw, -8f, 8f), 0f);
            heads.enabled = tails.enabled = false;
            preview.enabled = true;
        }

        public void BeginToss()
        {
            if (!isActiveAndEnabled || heads == null || tails == null) return;
            placed = false;
            EdgeRise = 0f;
            ClearHighlight();
            preview.enabled = false;
            heads.enabled = tails.enabled = true;
        }

        // The caller supplies the committed result. Yaw never determines the face.
        public void Land(bool isHeads, float yaw)
        {
            if (!isActiveAndEnabled || heads == null || tails == null) return;
            BeginToss();
            Turn(yaw, isHeads ? 0f : 180f);
            lit = isHeads ? heads : tails;
            pulse = StartCoroutine(Highlight());
        }

        internal void LandOnEdge(float yaw)
        {
            if (!isActiveAndEnabled || !body) return;
            BeginToss();
            EdgeRise = 1f;
            Turn(yaw + EdgeYaw, 90f);
        }

        private IEnumerator Highlight()
        {
            const float duration = .38f;
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                SetGlow(Color.Lerp(Flash, Held, Mathf.SmoothStep(0f, 1f, time / duration)));
                yield return null;
            }
            SetGlow(Held);
            pulse = null;
        }

        private void SetGlow(Color color)
        {
            // Preserve the grade tint on both material slots. Only the raised metal uses emission.
            int count = lit.GetComponent<MeshFilter>().sharedMesh.subMeshCount;
            for (int i = 0; i < count; i++)
            {
                lit.GetPropertyBlock(glow, i);
                glow.SetColor(Emission, color);
                lit.SetPropertyBlock(glow, i);
            }
        }

        private void ClearHighlight()
        {
            if (pulse != null) StopCoroutine(pulse);
            pulse = null;
            if (lit != null) SetGlow(Color.black);
            lit = null;
        }

        private void OnDisable()
        {
            placed = false;
            ClearHighlight();
        }

        [ContextMenu("Coin/Place for preview")]
        private void ShowHand() { if (Application.isPlaying) Place(placementYaw); }

        [ContextMenu("Coin/Begin toss")]
        private void ShowFlight() { if (Application.isPlaying) BeginToss(); }

        [ContextMenu("Coin/Land heads")]
        private void ShowHeads() { if (Application.isPlaying) Land(true, placementYaw); }

        [ContextMenu("Coin/Land tails")]
        private void ShowTails() { if (Application.isPlaying) Land(false, placementYaw); }
    }
}
