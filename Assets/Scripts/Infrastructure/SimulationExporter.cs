using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Infrastructure
{
    /// <summary>
    /// Bộ xuất dữ liệu thực nghiệm đồng bộ: ghi CSV Telemetry, CSV Benchmark, JSON Cấu hình và ảnh PNG đồ thị/màn hình.
    /// Chặn tuyệt đối NaN/Infinity trước khi ghi ra tệp (Tiêu chí 1.2 & 2.2).
    /// </summary>
    public class SimulationExporter : ISimulationExporter
    {
        private readonly string _exportDir;

        public string ExportDirectory => _exportDir;

        public SimulationExporter(string customDirectory = null)
        {
            _exportDir = string.IsNullOrWhiteSpace(customDirectory)
                ? Path.Combine(Application.persistentDataPath, "Exports")
                : customDirectory;

            if (!Directory.Exists(_exportDir))
                Directory.CreateDirectory(_exportDir);
        }

        public string ExportTelemetryCsv(IReadOnlyList<SimulationTelemetryStep> steps, string filePrefix = "telemetry")
        {
            if (steps == null) throw new ArgumentNullException(nameof(steps));

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(_exportDir, $"{filePrefix}_{stamp}.csv");

            var sb = new StringBuilder();
            sb.AppendLine("StepIndex,Time_s,KineticEnergy_J,Momentum_Ns,BallSpeed_mps,BallSpin_radps,TrajectoryError_m,Solver,Planner");

            var inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < steps.Count; i++)
            {
                var s = steps[i];
                EnsureFinite(s.TimeSeconds, "Time_s");
                EnsureFinite(s.TotalKineticEnergyJ, "KineticEnergy_J");
                EnsureFinite(s.TotalMomentumNs, "Momentum_Ns");
                EnsureFinite(s.BallSpeedMps, "BallSpeed_mps");
                EnsureFinite(s.BallSpinRadPerSec, "BallSpin_radps");
                EnsureFinite(s.TrajectoryErrorM, "TrajectoryError_m");

                sb.AppendFormat(
                    inv,
                    "{0},{1:F4},{2:F4},{3:F4},{4:F4},{5:F4},{6:F6},{7},{8}\n",
                    s.StepIndex,
                    s.TimeSeconds,
                    s.TotalKineticEnergyJ,
                    s.TotalMomentumNs,
                    s.BallSpeedMps,
                    s.BallSpinRadPerSec,
                    s.TrajectoryErrorM,
                    s.ActiveSolver,
                    s.ActivePlanner);
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            return path;
        }

        public string ExportBenchmarkCsv(IReadOnlyList<BenchmarkResultRow> rows, string filePrefix = "benchmark")
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));

            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(_exportDir, $"{filePrefix}_{stamp}.csv");

            var sb = new StringBuilder();
            sb.AppendLine("BodyCount_N,Solver,Planner,Steps,Elapsed_ms,EnergyDrift_pct,TrajectoryRmsError_m,ConvergenceOrder_p");

            var inv = CultureInfo.InvariantCulture;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                EnsureFinite((float)r.ElapsedMs, "Elapsed_ms");
                EnsureFinite(r.EnergyDriftPct, "EnergyDrift_pct");
                EnsureFinite(r.TrajectoryRmsErrorM, "TrajectoryRmsError_m");

                sb.AppendFormat(
                    inv,
                    "{0},{1},{2},{3},{4:F3},{5:F5},{6:F6},{7:F3}\n",
                    r.BodyCountN,
                    r.SolverName,
                    r.PlannerName,
                    r.Steps,
                    r.ElapsedMs,
                    r.EnergyDriftPct,
                    r.TrajectoryRmsErrorM,
                    r.ConvergenceOrderP);
            }

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            return path;
        }

        public string ExportPresetJson(SimulationPreset preset, string fileName = null)
        {
            if (preset == null) throw new ArgumentNullException(nameof(preset));
            string safeName = string.IsNullOrWhiteSpace(fileName)
                ? $"config_snapshot_{DateTime.Now:yyyyMMdd_HHmmss}.json"
                : fileName;
            string path = Path.Combine(_exportDir, safeName);
            File.WriteAllText(path, JsonUtility.ToJson(preset, true), Encoding.UTF8);
            return path;
        }

        public string ExportTexturePng(Texture2D texture, string filePrefix = "chart_plot")
        {
            if (texture == null) throw new ArgumentNullException(nameof(texture));
            string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);
            string path = Path.Combine(_exportDir, $"{filePrefix}_{stamp}.png");
            byte[] pngBytes = texture.EncodeToPNG();
            File.WriteAllBytes(path, pngBytes);
            return path;
        }

        private static void EnsureFinite(float v, string colName)
        {
            if (float.IsNaN(v) || float.IsInfinity(v))
                throw new NumericalInstabilityException($"Chặn xuất CSV: cột '{colName}' có giá trị suy biến ({v}).");
        }
    }
}
