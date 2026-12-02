using DestroyAMountain.Mountain;
using UnityEngine;

namespace DestroyAMountain.World
{
    /// <summary>
    /// Builds the tiny color atlas used by voxel meshes: one texel per material id along U,
    /// row 0 = side color, row 1 = top color. Point-filtered for crisp low-poly colors.
    /// One texture + one material for the whole mountain = minimal draw state changes.
    /// </summary>
    public static class MaterialAtlas
    {
        public const int Width = 32;

        public static Texture2D Build(MaterialCatalog catalog, MaterialDatabase database = null)
        {
            var tex = new Texture2D(Width, 2, TextureFormat.RGBA32, false, false)
            {
                name = "VoxelColorAtlas",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[Width * 2];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(255, 0, 255, 255);

            foreach (var m in catalog.All)
            {
                if (m.Id >= Width) continue;
                var side = new Color32(m.R, m.G, m.B, 255);
                pixels[m.Id] = side;
                Color32 top;
                if (database != null && database.TryGetTopColor(m.Id, out top)) { }
                else if (m.Id == MaterialIds.Dirt) top = new Color32(98, 178, 74, 255);       // grass
                else if (m.Id == MaterialIds.Sand) top = new Color32(240, 220, 160, 255);
                else top = Color32.Lerp(side, new Color32(255, 255, 255, 255), 0.12f);
                pixels[Width + m.Id] = top;
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public static Color ColorOf(MaterialCatalog catalog, byte id)
        {
            var m = catalog.Get(id);
            return m == null ? Color.gray : (Color)new Color32(m.R, m.G, m.B, 255);
        }
    }
}
