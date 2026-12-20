using UnityEngine;
using UnityEngine.Rendering;

namespace CoinToss
{
    public sealed partial class FirstCombatScreen
    {
        private Material contourMaterial;
        private MaterialPropertyBlock maskProperties;
        private RenderTexture coinMask;
        private int maskPass, atlasPass, contourPass;

        private void BindCoinOutline()
        {
            contourMaterial = new Material(coinOutlineShader) { name = "Table coin contours" };
            maskProperties = new MaterialPropertyBlock();
            maskPass = contourMaterial.FindPass("CoinMask");
            atlasPass = contourMaterial.FindPass("NeutralAtlas");
            contourPass = contourMaterial.FindPass("ScreenContour");
            RenderPipelineManager.endCameraRendering += DrawCoinOutline;
        }

        private void UnbindCoinOutline()
        {
            RenderPipelineManager.endCameraRendering -= DrawCoinOutline;
            if (contourMaterial) Destroy(contourMaterial);
            contourMaterial = null;
            maskProperties = null;
        }

        private void ReleaseCoinMask()
        {
            if (!coinMask) return;
            coinMask.Release();
            Destroy(coinMask);
            coinMask = null;
        }

        private void DrawCoinOutline(ScriptableRenderContext context, Camera camera)
        {
            if (camera != tableCamera || !tableTexture || camera.targetTexture != tableTexture) return;
            CommandBuffer cmd = null;
            try
            {
                var vp = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;
                Vector2 min = Vector2.one, max = -Vector2.one;
                foreach (var card in cards)
                {
                    if (!card.Model) continue;
                    var body = card.Model.OutlineBody;
                    if (!body) continue;
                    bool selected = card.Button.ClassListContains("selected");
                    if (!selected && !card.Button.ClassListContains("inspected")) continue;

                    // No mask allocation, clear or compositing on frames with no active outlines.
                    if (cmd == null)
                    {
                        cmd = CommandBufferPool.Get("Table coin outlines");
                        BeginCoinMask(cmd);
                    }
                    var mesh = body.sharedMesh;
                    var mvp = vp * body.transform.localToWorldMatrix;
                    maskProperties.Clear();
                    maskProperties.SetMatrix("_MaskMVP", mvp);
                    maskProperties.SetVector("_MaskValue", selected ? new Vector4(1, 0, 0, 1) : new Vector4(0, 1, 0, 1));
                    for (int i = 0; i < mesh.subMeshCount; i++)
                        cmd.DrawMesh(mesh, Matrix4x4.identity, contourMaterial, i, maskPass, maskProperties);

                    // Orthographic projection keeps w = 1. Restrict sampling to the projected hand.
                    Vector2 center = mvp.MultiplyPoint3x4(mesh.bounds.center);
                    Vector3 e = mesh.bounds.extents;
                    var radius = new Vector2(
                        Mathf.Abs(mvp.m00) * e.x + Mathf.Abs(mvp.m01) * e.y + Mathf.Abs(mvp.m02) * e.z,
                        Mathf.Abs(mvp.m10) * e.x + Mathf.Abs(mvp.m11) * e.y + Mathf.Abs(mvp.m12) * e.z);
                    min = Vector2.Min(min, center - radius);
                    max = Vector2.Max(max, center + radius);
                }
                if (cmd == null) return;

                var texel = new Vector2(1f / coinMask.width, 1f / coinMask.height);
                float pixelScale = coinMask.width / (float)Mathf.Max(1, Screen.width);
                Vector2 padding = texel * (2f * (6f * pixelScale + 1f));
                min -= padding;
                max += padding;
                maskProperties.Clear();
                maskProperties.SetTexture("_CoinMask", coinMask);
                maskProperties.SetVector("_MaskTexel", new Vector4(texel.x, texel.y, pixelScale, 0f));
                maskProperties.SetVector("_ClipBounds", new Vector4(min.x, min.y, max.x, max.y));

                // Blend only the exterior pixels over the completed table. Preserve the UI's alpha.
                cmd.SetRenderTarget(tableTexture, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);
                cmd.DrawProcedural(Matrix4x4.identity, contourMaterial, contourPass, MeshTopology.Triangles, 6, 1, maskProperties);
                context.ExecuteCommandBuffer(cmd);
                context.Submit();
            }
            finally
            {
                if (cmd != null) CommandBufferPool.Release(cmd);
            }
        }

        private void BeginCoinMask(CommandBuffer cmd)
        {
            if (!coinMask)
            {
                coinMask = new RenderTexture(tableTexture.width, tableTexture.height, 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear)
                {
                    name = "Table coin mask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
                };
                coinMask.Create();
            }
            cmd.SetRenderTarget(coinMask, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
            cmd.ClearRenderTarget(false, true, Color.clear);
        }
    }
}
