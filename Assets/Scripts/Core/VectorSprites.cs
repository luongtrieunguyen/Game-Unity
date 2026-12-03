using System.Collections.Generic;
using UnityEngine;

namespace NeonSurvivor
{
    /// <summary>
    /// Generates and caches crisp anti-aliased geometric sprites at runtime so no external art assets are needed.
    /// </summary>
    public static class VectorSprites
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly List<Texture2D> GeneratedTextures = new List<Texture2D>();

        public static Sprite SolidSquare()
        {
            if (Cache.TryGetValue("SolidSquare", out Sprite existing) && existing != null)
                return existing;

            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color[16];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            tex.SetPixels(pixels);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
            Register("SolidSquare", tex, sprite);
            return sprite;
        }

        public static Sprite Circle(int size = 64, float innerCutout = 0f)
        {
            string key = $"Circle_{size}_{innerCutout:F2}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            return CreateSdfSprite(key, size, size, (p) =>
            {
                float d = p.magnitude - 0.86f;
                if (innerCutout > 0f)
                {
                    float inner = innerCutout - p.magnitude;
                    d = Mathf.Max(d, inner);
                }
                return d;
            });
        }

        public static Sprite Diamond(int size = 64, float aspectX = 1f, float innerCutout = 0f)
        {
            string key = $"Diamond_{size}_{aspectX:F2}_{innerCutout:F2}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            return CreateSdfSprite(key, size, size, (p) =>
            {
                float d = (Mathf.Abs(p.x) / aspectX + Mathf.Abs(p.y)) - 0.84f;
                if (innerCutout > 0f)
                {
                    float inner = innerCutout - (Mathf.Abs(p.x) / aspectX + Mathf.Abs(p.y));
                    d = Mathf.Max(d, inner);
                }
                return d;
            });
        }

        public static Sprite Triangle(int size = 64)
        {
            string key = $"Triangle_{size}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            // Pointing right (+X) for easy directional rotation
            return CreateSdfSprite(key, size, size, (p) =>
            {
                Vector2 a = new Vector2(0.86f, 0f);
                Vector2 b = new Vector2(-0.68f, 0.72f);
                Vector2 c = new Vector2(-0.68f, -0.72f);
                return SdTriangle(p, a, b, c) - 0.04f;
            });
        }

        public static Sprite Hexagon(int size = 64)
        {
            string key = $"Hexagon_{size}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            return CreateSdfSprite(key, size, size, (p) =>
            {
                const float kX = -0.8660254f;
                const float kY = 0.5f;
                const float kZ = 0.57735027f;
                Vector2 q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y));
                float dot = Mathf.Min(q.x * kX + q.y * kY, 0f);
                q -= 2f * dot * new Vector2(kX, kY);
                q -= new Vector2(Mathf.Clamp(q.x, -kZ * 0.78f, kZ * 0.78f), 0.78f);
                return q.magnitude * Mathf.Sign(q.y);
            });
        }

        public static Sprite Capsule(int width = 48, int height = 24)
        {
            string key = $"Capsule_{width}_{height}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            return CreateSdfSprite(key, width, height, (p) =>
            {
                Vector2 pa = p - new Vector2(-0.45f, 0f);
                Vector2 ba = new Vector2(0.90f, 0f);
                float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                return (pa - ba * h).magnitude - 0.34f;
            });
        }

        public static Sprite SoftGlow(int size = 64)
        {
            string key = $"SoftGlow_{size}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = ((x + 0.5f) / size) * 2f - 1f;
                    float ny = ((y + 0.5f) / size) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = Mathf.Clamp01(1f - r);
                    alpha = alpha * alpha * alpha;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
            Register(key, tex, sprite);
            return sprite;
        }

        public static Sprite ArenaGridTile(int size = 128)
        {
            string key = $"GridTile_{size}";
            if (Cache.TryGetValue(key, out Sprite existing) && existing != null)
                return existing;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat
            };

            var pixels = new Color[size * size];
            Color bg = Palette.Floor;
            Color line = Palette.ArenaGrid;
            Color node = Color.Lerp(Palette.ArenaGrid, Palette.ArenaBorder, 0.55f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool isBorder = x < 2 || y < 2;
                    bool isCorner = x < 5 && y < 5;
                    pixels[y * size + x] = isCorner ? node : (isBorder ? line : bg);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            // 128 px per 2 world units => ppu = 64
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size * 0.5f);
            Register(key, tex, sprite);
            return sprite;
        }

        private static Sprite CreateSdfSprite(string key, int width, int height, System.Func<Vector2, float> sdf)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            var pixels = new Color[width * height];
            float aa = 3.2f / Mathf.Min(width, height);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    Vector2 p = new Vector2(
                        ((x + 0.5f) / width) * 2f - 1f,
                        ((y + 0.5f) / height) * 2f - 1f
                    );
                    float d = sdf(p);
                    float alpha = Mathf.Clamp01(0.5f - d / aa);
                    pixels[y * width + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            tex.SetPixels(pixels);
            tex.Apply();

            float ppu = Mathf.Min(width, height);
            var sprite = Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), ppu);
            Register(key, tex, sprite);
            return sprite;
        }

        private static float SdTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            Vector2 d = Vector2.Min(
                Vector2.Min(
                    new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                    new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(d.x) * Mathf.Sign(d.y);
        }

        private static void Register(string key, Texture2D tex, Sprite sprite)
        {
            Cache[key] = sprite;
            GeneratedTextures.Add(tex);
        }

        public static void ClearCache()
        {
            foreach (var kv in Cache)
            {
                if (kv.Value != null) Object.Destroy(kv.Value);
            }
            Cache.Clear();

            foreach (var tex in GeneratedTextures)
            {
                if (tex != null) Object.Destroy(tex);
            }
            GeneratedTextures.Clear();
        }
    }
}
