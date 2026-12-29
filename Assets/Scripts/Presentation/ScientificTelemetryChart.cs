using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Presentation
{
    /// <summary>
    /// [Góc nhìn Khoa học 2] Vẽ đồ thị thời gian thực đa đường (Cơ năng E, Vận tốc |v|, Sai số tích phân e(t))
    /// lên Texture2D có đầy đủ Lưới tọa độ (Grid), Thang đo, và xuất trực tiếp ra ảnh PNG sắc nét.
    /// </summary>
    public class ScientificTelemetryChart : MonoBehaviour
    {
        private const int TexWidth = 560;
        private const int TexHeight = 220;
        private const int MarginLeft = 40;
        private const int MarginRight = 14;
        private const int MarginBottom = 24;
        private const int MarginTop = 18;

        private RawImage _targetImage;
        private Texture2D _texture;
        private Color32[] _clearBuffer;

        public Texture2D ChartTexture => _texture;
        public float LastMaxEnergy { get; private set; }
        public float LastMaxSpeed { get; private set; }
        public float LastMaxErrorCm { get; private set; }

        public void Initialize(RawImage targetImage)
        {
            _targetImage = targetImage;
            _texture = new Texture2D(TexWidth, TexHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            _clearBuffer = new Color32[TexWidth * TexHeight];
            var bg = new Color32(14, 22, 34, 245);
            for (int i = 0; i < _clearBuffer.Length; i++) _clearBuffer[i] = bg;

            if (_targetImage != null) _targetImage.texture = _texture;
            Redraw(null);
        }

        public void Redraw(IReadOnlyList<SimulationTelemetryStep> history)
        {
            if (_texture == null) return;
            _texture.SetPixels32(_clearBuffer);

            int plotW = TexWidth - MarginLeft - MarginRight;
            int plotH = TexHeight - MarginBottom - MarginTop;

            // 1. Vẽ lưới tọa độ khoa học (Grid 5x4) + Trục X, Y
            var gridCol = new Color32(42, 62, 86, 255);
            var axisCol = new Color32(150, 185, 220, 255);

            for (int gx = 0; gx <= 5; gx++)
            {
                int x = MarginLeft + (plotW * gx) / 5;
                DrawVerticalLine(x, MarginBottom, MarginBottom + plotH, gx == 0 ? axisCol : gridCol);
            }
            for (int gy = 0; gy <= 4; gy++)
            {
                int y = MarginBottom + (plotH * gy) / 4;
                DrawHorizontalLine(MarginLeft, MarginLeft + plotW, y, gy == 0 ? axisCol : gridCol);
            }

            if (history == null || history.Count < 2)
            {
                _texture.Apply(false);
                return;
            }

            float maxE = 10f;
            float maxV = 10f;
            float maxErrCm = 1f;

            int count = history.Count;
            int startIdx = Mathf.Max(0, count - 240);
            int sampleCount = count - startIdx;

            for (int i = startIdx; i < count; i++)
            {
                var s = history[i];
                if (s.TotalKineticEnergyJ > maxE) maxE = s.TotalKineticEnergyJ;
                if (s.BallSpeedMps > maxV) maxV = s.BallSpeedMps;
                float errCm = s.TrajectoryErrorM * 100f;
                if (errCm > maxErrCm) maxErrCm = errCm;
            }

            LastMaxEnergy = maxE;
            LastMaxSpeed = maxV;
            LastMaxErrorCm = maxErrCm;

            var energyColor = new Color32(55, 235, 130, 255); // Xanh lá: Cơ năng E (J)
            var speedColor = new Color32(65, 195, 255, 255);  // Xanh lam: Vận tốc bóng |v| (m/s)
            var errorColor = new Color32(255, 175, 45, 255);  // Vàng cam: Sai số quỹ đạo e(t) (cm)

            for (int k = 1; k < sampleCount; k++)
            {
                var prev = history[startIdx + k - 1];
                var curr = history[startIdx + k];

                int x0 = MarginLeft + ((k - 1) * plotW) / Mathf.Max(1, sampleCount - 1);
                int x1 = MarginLeft + (k * plotW) / Mathf.Max(1, sampleCount - 1);

                int yE0 = MarginBottom + Mathf.Clamp(Mathf.RoundToInt((prev.TotalKineticEnergyJ / maxE) * plotH), 0, plotH);
                int yE1 = MarginBottom + Mathf.Clamp(Mathf.RoundToInt((curr.TotalKineticEnergyJ / maxE) * plotH), 0, plotH);
                DrawLine(x0, yE0, x1, yE1, energyColor);

                int yV0 = MarginBottom + Mathf.Clamp(Mathf.RoundToInt((prev.BallSpeedMps / maxV) * plotH), 0, plotH);
                int yV1 = MarginBottom + Mathf.Clamp(Mathf.RoundToInt((curr.BallSpeedMps / maxV) * plotH), 0, plotH);
                DrawLine(x0, yV0, x1, yV1, speedColor);

                int yEr0 = MarginBottom + Mathf.Clamp(Mathf.RoundToInt(((prev.TrajectoryErrorM * 100f) / maxErrCm) * plotH), 0, plotH);
                int yEr1 = MarginBottom + Mathf.Clamp(Mathf.RoundToInt(((curr.TrajectoryErrorM * 100f) / maxErrCm) * plotH), 0, plotH);
                DrawLine(x0, yEr0, x1, yEr1, errorColor);
            }

            _texture.Apply(false);
        }

        private void DrawHorizontalLine(int x0, int x1, int y, Color32 c)
        {
            if (y < 0 || y >= TexHeight) return;
            for (int x = Mathf.Max(0, x0); x <= Mathf.Min(TexWidth - 1, x1); x++)
                _texture.SetPixel(x, y, c);
        }

        private void DrawVerticalLine(int x, int y0, int y1, Color32 c)
        {
            if (x < 0 || x >= TexWidth) return;
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(TexHeight - 1, y1); y++)
                _texture.SetPixel(x, y, c);
        }

        private void DrawLine(int x0, int y0, int x1, int y1, Color32 c)
        {
            int dx = Math.Abs(x1 - x0), sx = x0 < x1 ? 1 : -1;
            int dy = -Math.Abs(y1 - y0), sy = y0 < y1 ? 1 : -1;
            int err = dx + dy;

            while (true)
            {
                SetThickPixel(x0, y0, c);
                if (x0 == x1 && y0 == y1) break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        private void SetThickPixel(int x, int y, Color32 c)
        {
            if (x >= 0 && x < TexWidth && y >= 0 && y < TexHeight)
                _texture.SetPixel(x, y, c);
            if (x >= 0 && x < TexWidth && y + 1 >= 0 && y + 1 < TexHeight)
                _texture.SetPixel(x, y + 1, c);
        }

        private void OnDestroy()
        {
            if (_texture != null) Destroy(_texture);
        }
    }
}
