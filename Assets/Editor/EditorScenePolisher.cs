#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DiscoFootball.EditorTools
{
    /// <summary>
    /// Tự động ẩn các Panel nháp con ("New Text" / "Button") dưới Canvas ở chế độ Edit Mode để thấy rõ sân bóng
    /// (TUYỆT ĐỐI giữ nguyên Canvas gốc luôn Active), và đặt lại độ phóng đại cửa sổ Game về 1x.
    /// </summary>
    [InitializeOnLoad]
    public static class EditorScenePolisher
    {
        static EditorScenePolisher()
        {
            EditorApplication.delayCall += CleanOpenSceneLayout;
        }

        private static void CleanOpenSceneLayout()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            string[] legacyPanels =
            {
                "TitlePanel",
                "SetupPanel",
                "HudPanel",
                "PauseSettingsPanel",
                "ResultPanel",
                "HighScorePanel",
                "ErrorPopupPanel"
            };

            GameObject canvas = GameObject.Find("Canvas");
            if (canvas != null)
            {
                if (!canvas.activeSelf) canvas.SetActive(true);

                for (int i = 0; i < legacyPanels.Length; i++)
                {
                    Transform ch = canvas.transform.Find(legacyPanels[i]);
                    if (ch != null && ch.gameObject.activeSelf)
                    {
                        ch.gameObject.SetActive(false);
                    }
                }
            }

            ResetGameViewScaleToOne();
        }

        private static void ResetGameViewScaleToOne()
        {
            try
            {
                Type gvType = Type.GetType("UnityEditor.GameView, UnityEditor.dll");
                if (gvType == null) return;

                UnityEngine.Object[] views = Resources.FindObjectsOfTypeAll(gvType);
                FieldInfo zoomAreaField = gvType.GetField("m_ZoomArea", BindingFlags.Instance | BindingFlags.NonPublic);
                if (zoomAreaField == null) return;

                foreach (var v in views)
                {
                    object zoomArea = zoomAreaField.GetValue(v);
                    if (zoomArea == null) continue;
                    FieldInfo scaleField = zoomArea.GetType().GetField("m_Scale", BindingFlags.Instance | BindingFlags.NonPublic);
                    if (scaleField != null)
                    {
                        scaleField.SetValue(zoomArea, Vector2.one);
                    }
                    (v as EditorWindow)?.Repaint();
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[EditorScenePolisher] Skip zoom reset: {ex.Message}");
            }
        }
    }
}
#endif
