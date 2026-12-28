using System.Collections.Generic;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [Infrastructure Contract] Xuất đồng bộ kết quả mô phỏng ra CSV và JSON.
    /// </summary>
    public interface ISimulationExporter
    {
        string ExportTelemetryCsv(IReadOnlyList<SimulationTelemetryStep> steps, string filePrefix = "telemetry");
        string ExportBenchmarkCsv(IReadOnlyList<BenchmarkResultRow> rows, string filePrefix = "benchmark");
        string ExportPresetJson(SimulationPreset preset, string fileName);
    }
}
