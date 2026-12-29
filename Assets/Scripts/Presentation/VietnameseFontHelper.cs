using System;
using UnityEngine;
using TMPro;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// Tự động tạo TMP_FontAsset động từ Font hệ thống Windows (Segoe UI / Arial / Tahoma)
    /// để hiển thị đầy đủ 100% dấu Tiếng Việt (ă, â, đ, ê, ô, ơ, ư...) sắc nét, kèm cơ chế fallback an toàn
    /// và tự động làm mới khi khởi chạy lại Play Mode (kể cả khi tắt Reload Domain).
    /// </summary>
    public static class VietnameseFontHelper
    {
        private static TMP_FontAsset _cachedFont;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCache()
        {
            _cachedFont = null;
        }

        public static TMP_FontAsset GetFont()
        {
            if (IsFontAssetValid(_cachedFont))
                return _cachedFont;

            _cachedFont = null;

            try
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(
                    new[] { "Segoe UI Semibold", "Segoe UI", "Arial", "Tahoma" },
                    36);

                if (osFont != null)
                {
                    TMP_FontAsset created = TMP_FontAsset.CreateFontAsset(osFont);
                    if (IsFontAssetValid(created))
                    {
                        created.atlasPopulationMode = AtlasPopulationMode.Dynamic;
                        _cachedFont = created;
                        if (TMP_Settings.fallbackFontAssets != null && !TMP_Settings.fallbackFontAssets.Contains(_cachedFont))
                        {
                            TMP_Settings.fallbackFontAssets.Add(_cachedFont);
                        }
                        return _cachedFont;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[VietnameseFontHelper] Dùng TMP default font dự phòng: {ex.Message}");
            }

            TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
            if (fallback == null)
            {
                fallback = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            }
            return fallback;
        }

        private static bool IsFontAssetValid(TMP_FontAsset font)
        {
            return font != null
                && font.material != null
                && font.atlasTextures != null
                && font.atlasTextures.Length > 0
                && font.atlasTextures[0] != null;
        }
    }
}
