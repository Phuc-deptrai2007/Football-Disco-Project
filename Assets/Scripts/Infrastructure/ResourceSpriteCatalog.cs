using System.Collections.Generic;
using UnityEngine;

namespace DiscoFootball.Infrastructure
{
    /// <summary>
    /// Tải và lưu đệm Sprite từ thư mục Resources/Sprites/... với cơ chế dự phòng Texture2D -> Sprite.Create
    /// đảm bảo 100% hiển thị đúng tỷ lệ PPU ngay lần mở Clean-room đầu tiên và tự làm sạch bộ đệm khi đổi phiên Play.
    /// </summary>
    public static class ResourceSpriteCatalog
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            Cache.Clear();
        }

        public static Sprite LoadPitchSprite(string arenaId)
        {
            string key = arenaId switch
            {
                "Ice" => "Sprites/Pitches/Pitch_Ice",
                "NeonDisco" => "Sprites/Pitches/Pitch_NeonDisco",
                "Street" => "Sprites/Pitches/Pitch_Street",
                "NarrowTurbo" => "Sprites/Pitches/Pitch_NarrowTurbo",
                _ => "Sprites/Pitches/Pitch_Classic"
            };
            float ppu = arenaId == "Classic" ? 150f : 55.814f;
            return LoadSprite(key, ppu);
        }

        public static Sprite LoadUISprite(string uiName) => LoadSprite($"Sprites/UI/{uiName}", 100f);
        public static Sprite LoadObstacleSprite(string obsType) => LoadSprite($"Sprites/Obstacles/{obsType}", 80f);

        public static Sprite LoadDiscoUiSprite(string name, Vector4? sliceBorder = null)
        {
            string resourcePath = $"Sprites/DiscoUI/{name}";
            string cacheKey = sliceBorder.HasValue
                ? $"{resourcePath}__slice_{sliceBorder.Value.x}_{sliceBorder.Value.y}_{sliceBorder.Value.z}_{sliceBorder.Value.w}"
                : resourcePath;

            if (Cache.TryGetValue(cacheKey, out Sprite cached) && cached != null && cached.texture != null)
                return cached;

            Texture2D tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                Vector4 border = sliceBorder ?? Vector4.zero;
                Sprite created = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    border);
                Cache[cacheKey] = created;
                return created;
            }

            return LoadSprite(resourcePath, 100f);
        }

        public static Sprite LoadNationFlag(string nationId)
        {
            string clean = string.IsNullOrWhiteSpace(nationId) ? "Brazil" : nationId.Replace(" ", string.Empty);
            return LoadDiscoUiSprite($"Flag_{clean}");
        }

        public static Sprite LoadDiscSprite(bool isBlue, string roleTag)
        {
            string teamStr = isBlue ? "Blue" : "Red";
            string role = roleTag switch
            {
                "Goalkeeper" => "Goalkeeper",
                "Interceptor" => "Interceptor",
                "Playmaker" => "Playmaker",
                "Striker" => "Striker",
                "Boss" => "Boss",
                _ => "Normal"
            };
            return LoadSprite($"Sprites/Discs/Disc_{teamStr}_{role}", 120f);
        }

        public static Sprite LoadBallSprite(bool isScreamer = false)
            => LoadSprite(isScreamer ? "Sprites/Discs/Ball_Screamer" : "Sprites/Discs/Ball_Classic", 120f);

        public static Sprite LoadAimRingSprite()
            => LoadSprite("Sprites/Discs/Aim_RingArrow", 120f);

        public static Sprite LoadSprite(string resourcePath, float fallbackPpu = 100f)
        {
            if (Cache.TryGetValue(resourcePath, out Sprite cached) && cached != null && cached.texture != null)
                return cached;

            Sprite sp = Resources.Load<Sprite>(resourcePath);
            if (sp == null)
            {
                Texture2D tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                {
                    sp = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        fallbackPpu);
                }
            }

            if (sp != null) Cache[resourcePath] = sp;
            return sp;
        }
    }
}
