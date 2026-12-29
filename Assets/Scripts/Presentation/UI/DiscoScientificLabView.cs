using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Presentation.UI
{
    /// <summary>
    /// [View 2 & View 3 — Trạm Thực Nghiệm Khoa Học Tính Toán KHTT [F2] (SRP)]
    /// Đồng bộ phong cách Dark Navy + Neon Lime, giữ trọn 100% tính năng Checklist KHTT:
    /// Đồ thị E(t)/|v|(t)/e(t), Step-by-step, Đổi Solver/Planner Runtime, 6 Preset, Benchmark 4 cỡ N, Xuất CSV/PNG/JSON.
    /// </summary>
    public sealed class DiscoScientificLabView
    {
        public GameObject Root { get; }

        private readonly GameBootstrapper _game;
        private readonly Action _playClick;
        private readonly Action<string> _showPopup;

        private readonly ScientificTelemetryChart _chart;
        private readonly TMP_Text _chartLegendTxt;
        private readonly TMP_Text _tableTxt;
        private readonly TMP_Text _solverValTxt;
        private readonly TMP_Text _plannerValTxt;
        private readonly TMP_Text _presetValTxt;
        private readonly TMP_Text _speedTxt;
        private readonly TMP_InputField _stepHInput;
        private readonly TMP_InputField _seedInput;

        private static readonly string[] SolverIds = { "RK4", "Verlet", "Euler" };
        private static readonly string[] SolverTitles = { "RK4 Order 4 - O(h^4)", "Verlet Order 2 - O(h^2)", "Euler Order 1 - O(h^1)" };
        private static readonly string[] PlannerIds = { "PotentialField", "NewtonIntercept" };
        private static readonly string[] PlannerTitles = { "PotentialField (APF)", "NewtonIntercept" };

        private int _solverIdx;
        private int _plannerIdx;
        private int _presetIdx;
        private List<BenchmarkResultRow> _lastBenchmarkRows;

        public DiscoScientificLabView(Transform parent, GameBootstrapper game, Action playClick, Action<string> showPopup, Action onClose)
        {
            _game = game;
            _playClick = playClick;
            _showPopup = showPopup;

            Root = DiscoUiKit.CreateRoundedBox(parent, "ScientificLabDrawer", new Vector2(0f, -12f), new Vector2(1700f, 860f), DiscoUiKit.PanelSurface, DiscoUiKit.AccentCyan, isPill: false);

            DiscoUiKit.CreateLabel(Root.transform, "LabHdr",
                "SCIENTIFIC COMPUTING LAB [F2]  -  TV1 PHYSICS SOLVERS  <->  TV2 AI TACTICS",
                new Vector2(-60f, 388f), new Vector2(1420f, 44f), 25f, DiscoUiKit.NeonLime, TextAlignmentOptions.Center, FontStyles.Bold);

            DiscoUiKit.CreatePillButton(Root.transform, "BtnCloseLab", "CLOSE [F2]", new Vector2(745f, 388f), new Vector2(150f, 44f), DiscoUiKit.AccentRed, Color.clear, DiscoUiKit.TextPrimary, 17f, () =>
            {
                _playClick?.Invoke();
                onClose?.Invoke();
            });

            // Left column: Real-time Chart (View 2)
            DiscoUiKit.CreateLabel(Root.transform, "ChartHdr", "REAL-TIME TELEMETRY & INTEGRATION ERROR PLOT vs TIME t (s)", new Vector2(-405f, 330f), new Vector2(800f, 32f), 17.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);

            var chartFrame = DiscoUiKit.CreateRoundedBox(Root.transform, "ChartBox", new Vector2(-405f, 152f), new Vector2(806f, 310f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            var chartGo = new GameObject("TelemetryChartRaw", typeof(RectTransform), typeof(RawImage));
            chartGo.transform.SetParent(chartFrame.transform, false);
            var crt = chartGo.GetComponent<RectTransform>();
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(790f, 296f);
            _chart = chartGo.AddComponent<ScientificTelemetryChart>();
            _chart.Initialize(chartGo.GetComponent<RawImage>());

            _chartLegendTxt = DiscoUiKit.CreateLabel(Root.transform, "ChartLegend",
                "X-axis: t (s) | [Green] Energy E (J) - [Cyan] Ball Speed |v| (m/s) - [Orange] Trajectory Error e(t) (cm)",
                new Vector2(-405f, -24f), new Vector2(806f, 42f), 15.5f, DiscoUiKit.TextMuted, TextAlignmentOptions.Center);

            // Controls row: Play/Pause, +1 Step, Reset, h(s)
            DiscoUiKit.CreatePillButton(Root.transform, "BtnPlayPause", "PLAY / PAUSE", new Vector2(-710f, -88f), new Vector2(180f, 48f), DiscoUiKit.AccentEmerald, Color.clear, DiscoUiKit.DarkOnLime, 16.5f, () =>
            {
                _playClick?.Invoke();
                _game?.TogglePause();
            }, fullPill: false);

            DiscoUiKit.CreatePillButton(Root.transform, "BtnStep", "+1 STEP", new Vector2(-518f, -88f), new Vector2(170f, 48f), DiscoUiKit.NeonLime, Color.clear, DiscoUiKit.DarkOnLime, 17f, () =>
            {
                _playClick?.Invoke();
                OnClickStepSingle();
            }, fullPill: false);

            DiscoUiKit.CreatePillButton(Root.transform, "BtnReset", "RESET", new Vector2(-346f, -88f), new Vector2(140f, 48f), DiscoUiKit.AccentBlue, Color.clear, DiscoUiKit.TextPrimary, 16.5f, () =>
            {
                _playClick?.Invoke();
                _game?.ReplayMatch();
                Refresh();
            }, fullPill: false);

            DiscoUiKit.CreateLabel(Root.transform, "LblH", "h(s):", new Vector2(-235f, -88f), new Vector2(64f, 36f), 17f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Right, FontStyles.Bold);
            _stepHInput = DiscoUiKit.CreateInputField(Root.transform, "InputH", "0.0167", new Vector2(-140f, -88f), new Vector2(110f, 44f));
            DiscoUiKit.CreatePillButton(Root.transform, "BtnApplyH", "APPLY h", new Vector2(-28f, -88f), new Vector2(96f, 44f), DiscoUiKit.CardFill, DiscoUiKit.NeonLime, DiscoUiKit.NeonLime, 15f, OnClickApplyStepH, fullPill: false);

            // Solver, Planner, Preset Cycle Rows
            _solverValTxt = CreateCycleRow(Root.transform, "TV1 Solver:", new Vector2(-405f, -162f),
                () => { _solverIdx = (_solverIdx + SolverIds.Length - 1) % SolverIds.Length; ApplySolver(); },
                () => { _solverIdx = (_solverIdx + 1) % SolverIds.Length; ApplySolver(); }, 340f);

            _plannerValTxt = CreateCycleRow(Root.transform, "TV2 Planner:", new Vector2(-405f, -224f),
                () => { _plannerIdx = (_plannerIdx + PlannerIds.Length - 1) % PlannerIds.Length; ApplyPlanner(); },
                () => { _plannerIdx = (_plannerIdx + 1) % PlannerIds.Length; ApplyPlanner(); }, 340f);

            _presetValTxt = CreateCycleRow(Root.transform, "Preset (6):", new Vector2(-485f, -286f),
                () => { if (_game != null && _game.Presets.Count > 0) _presetIdx = (_presetIdx + _game.Presets.Count - 1) % _game.Presets.Count; RefreshPresetLabel(); },
                () => { if (_game != null && _game.Presets.Count > 0) _presetIdx = (_presetIdx + 1) % _game.Presets.Count; RefreshPresetLabel(); }, 360f);

            DiscoUiKit.CreatePillButton(Root.transform, "BtnLoadPreset", "LOAD PRESET", new Vector2(-38f, -286f), new Vector2(148f, 44f), DiscoUiKit.AccentGold, Color.clear, DiscoUiKit.DarkOnLime, 15.5f, OnClickLoadPreset, fullPill: false);

            // Speed & Seed row
            _speedTxt = DiscoUiKit.CreateLabel(Root.transform, "LblSpd", "Speed: 1.00x", new Vector2(-735f, -356f), new Vector2(140f, 32f), 16.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Left, FontStyles.Bold);
            DiscoUiKit.CreateCleanSlider(Root.transform, "SliderSpd", new Vector2(-550f, -356f), new Vector2(210f, 24f), 0.25f, 2.5f, 1.0f, v =>
            {
                _game?.SetSimulationSpeed(v);
                if (_speedTxt != null) _speedTxt.text = $"Speed: {v:F2}x";
            });

            DiscoUiKit.CreateLabel(Root.transform, "LblSeed", "Seed:", new Vector2(-395f, -356f), new Vector2(64f, 32f), 16.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Right, FontStyles.Bold);
            string defSeed = _game != null && _game.AppConfig != null ? _game.AppConfig.defaultSeed.ToString() : "202604090";
            _seedInput = DiscoUiKit.CreateInputField(Root.transform, "InputSeed", defSeed, new Vector2(-276f, -356f), new Vector2(155f, 42f));
            DiscoUiKit.CreatePillButton(Root.transform, "BtnReplaySeed", "REPLAY SEED", new Vector2(-108f, -356f), new Vector2(160f, 42f), DiscoUiKit.AccentCyan, Color.clear, DiscoUiKit.DarkOnLime, 15f, OnClickApplySeedReplay, fullPill: false);

            // Right column: Step Table & Benchmark (View 3)
            DiscoUiKit.CreateLabel(Root.transform, "TblHdr", "STEP TELEMETRY TABLE & CROSS-BENCHMARK (N = 4, 16, 64, 256)", new Vector2(435f, 330f), new Vector2(780f, 32f), 17.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            GameObject tblBox = DiscoUiKit.CreateRoundedBox(Root.transform, "TelemetryTableFrame", new Vector2(435f, 42f), new Vector2(786f, 514f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            _tableTxt = DiscoUiKit.CreateLabel(tblBox.transform, "TableRows", "Ready to record telemetry...", Vector2.zero, new Vector2(756f, 486f), 15.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.TopLeft);

            DiscoUiKit.CreatePillButton(Root.transform, "BtnBench", "RUN BENCHMARK (4 N)", new Vector2(236f, -274f), new Vector2(376f, 58f), DiscoUiKit.AccentMagenta, Color.clear, DiscoUiKit.TextPrimary, 18f, OnClickRunBenchmarkAsync, fullPill: false);
            DiscoUiKit.CreatePillButton(Root.transform, "BtnExport", "EXPORT CSV + PNG + JSON", new Vector2(634f, -274f), new Vector2(376f, 58f), DiscoUiKit.NeonLime, Color.clear, DiscoUiKit.DarkOnLime, 18f, OnClickExportResults, fullPill: false);

            DiscoUiKit.CreateLabel(Root.transform, "LabTip",
                "Exception test tip: Enter h = -0.01 and click 'APPLY h' to verify InvalidStepSizeException (0 NaN / 0 Crash).",
                new Vector2(435f, -356f), new Vector2(786f, 42f), 15.5f, DiscoUiKit.AccentGold, TextAlignmentOptions.Center);

            ApplySolver(silent: true);
            ApplyPlanner(silent: true);
            RefreshPresetLabel();
            Root.SetActive(false);
        }

        private TMP_Text CreateCycleRow(Transform parent, string label, Vector2 pos, Action onPrev, Action onNext, float valW)
        {
            var row = new GameObject($"LabRow_{label}", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(780f, 48f);

            DiscoUiKit.CreateLabel(row.transform, "Lbl", label, new Vector2(-300f, 0f), new Vector2(170f, 38f), 16.5f, DiscoUiKit.AccentCyan, TextAlignmentOptions.Left, FontStyles.Bold);
            float leftBtnX = -182f;
            DiscoUiKit.CreatePillButton(row.transform, "Prev", "<", new Vector2(leftBtnX, 0f), new Vector2(44f, 40f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 18f, () => { _playClick?.Invoke(); onPrev?.Invoke(); }, fullPill: false);
            float centerX = leftBtnX + 28f + valW * 0.5f;
            GameObject box = DiscoUiKit.CreateRoundedBox(row.transform, "ValBox", new Vector2(centerX, 0f), new Vector2(valW, 40f), DiscoUiKit.CardFillDark, DiscoUiKit.BorderSubtle);
            TMP_Text txt = DiscoUiKit.CreateLabel(box.transform, "Val", "", Vector2.zero, new Vector2(valW - 14f, 36f), 15.5f, DiscoUiKit.TextPrimary, TextAlignmentOptions.Center, FontStyles.Bold);
            float rightBtnX = centerX + valW * 0.5f + 28f;
            DiscoUiKit.CreatePillButton(row.transform, "Next", ">", new Vector2(rightBtnX, 0f), new Vector2(44f, 40f), DiscoUiKit.CardFill, DiscoUiKit.BorderSubtle, DiscoUiKit.TextPrimary, 18f, () => { _playClick?.Invoke(); onNext?.Invoke(); }, fullPill: false);
            return txt;
        }

        public void Refresh()
        {
            if (_game == null || _game.Runner == null) return;
            var history = _game.Runner.TelemetryHistory;
            _chart?.Redraw(history);

            if (_chartLegendTxt != null && _chart != null)
            {
                float tMax = history.Count > 0 ? history[history.Count - 1].TimeSeconds : 0f;
                _chartLegendTxt.text =
                    $"Domain t: [0 .. {tMax:F2} s]  |  Peak: E_max={_chart.LastMaxEnergy:F1} J (Green) - " +
                    $"|v|_max={_chart.LastMaxSpeed:F1} m/s (Cyan) - e_max={_chart.LastMaxErrorCm:F3} cm (Orange)";
            }

            if (_tableTxt != null)
            {
                var sb = new StringBuilder();
                sb.AppendLine("Step  |  t(s)  |  E(J)  | |p|(Ns) | |v|(m/s) | Spin  | Error(m) | Method");
                sb.AppendLine("-----------------------------------------------------------------------------");
                int start = Mathf.Max(0, history.Count - 15);
                for (int i = history.Count - 1; i >= start; i--)
                {
                    var s = history[i];
                    sb.AppendFormat(
                        CultureInfo.InvariantCulture,
                        "#{0,-4} | {1,6:F2} | {2,6:F1} | {3,7:F2} | {4,8:F2} | {5,5:F1} | {6,8:F5} | {7}+{8}\n",
                        s.StepIndex, s.TimeSeconds, s.TotalKineticEnergyJ, s.TotalMomentumNs,
                        s.BallSpeedMps, s.BallSpinRadPerSec, s.TrajectoryErrorM, s.ActiveSolver, s.ActivePlanner);
                }
                _tableTxt.text = sb.ToString();
            }
        }

        private void ApplySolver(bool silent = false)
        {
            if (_solverValTxt != null) _solverValTxt.text = SolverTitles[_solverIdx];
            if (!silent && _game != null && _game.Runner != null)
            {
                _game.SwapSolverRuntime(SolverIds[_solverIdx]);
                Refresh();
            }
        }

        private void ApplyPlanner(bool silent = false)
        {
            if (_plannerValTxt != null) _plannerValTxt.text = PlannerTitles[_plannerIdx];
            if (!silent && _game != null && _game.Runner != null)
            {
                _game.SwapPlannerRuntime(PlannerIds[_plannerIdx]);
                Refresh();
            }
        }

        private void RefreshPresetLabel()
        {
            if (_presetValTxt == null || _game == null) return;
            if (_game.Presets.Count == 0) { _presetValTxt.text = "Default"; return; }
            _presetIdx = Mathf.Clamp(_presetIdx, 0, _game.Presets.Count - 1);
            _presetValTxt.text = _game.Presets[_presetIdx].title;
        }

        private void OnClickStepSingle()
        {
            try { _game.StepSingleFrame(); Refresh(); }
            catch (GameException ex) { _showPopup?.Invoke(ex.UserMessage); }
        }

        private void OnClickApplyStepH()
        {
            try
            {
                _playClick?.Invoke();
                if (_stepHInput == null || !float.TryParse(_stepHInput.text, NumberStyles.Float, CultureInfo.InvariantCulture, out float h))
                    throw new OutOfDomainParameterException("h", -1f, "0 < h <= 0.25");
                _game.SetCustomStepSize(h);
                _showPopup?.Invoke($"Applied integration step size h = {h:F4} s successfully!");
            }
            catch (GameException ex) { _showPopup?.Invoke(ex.UserMessage); }
        }

        private void OnClickLoadPreset()
        {
            if (_game == null || _game.Presets.Count == 0) return;
            _playClick?.Invoke();
            SimulationPreset p = _game.Presets[Mathf.Clamp(_presetIdx, 0, _game.Presets.Count - 1)];
            _game.LoadSimulationPreset(p);
            if (_stepHInput != null) _stepHInput.text = p.stepSizeH.ToString("F4", CultureInfo.InvariantCulture);
            if (_seedInput != null) _seedInput.text = p.seed.ToString(CultureInfo.InvariantCulture);
            Refresh();
        }

        private void OnClickApplySeedReplay()
        {
            _playClick?.Invoke();
            ulong seed = _game.AppConfig.defaultSeed;
            if (_seedInput != null && ulong.TryParse(_seedInput.text, out ulong parsed)) seed = parsed;

            _game.StartConfiguredMatch(
                _game.CurrentGameMode.ToString(),
                _game.CurrentArenaId,
                _game.CurrentSkillId,
                _game.CurrentTeamSize,
                _game.ActiveControlScheme.ToString(),
                _game.Runner.ActiveSolver.SolverName,
                _game.Runner.ActivePlanner.PlannerName,
                seed);
            Refresh();
        }

        private async void OnClickRunBenchmarkAsync()
        {
            try
            {
                _playClick?.Invoke();
                if (_tableTxt != null) _tableTxt.text = "Running async Cross-Benchmark on N = {4, 16, 64, 256}...";
                _lastBenchmarkRows = await _game.RunBenchmarkAsync();

                var sb = new StringBuilder();
                sb.AppendLine("N   | Solver  | Planner         | Time(ms)   | DriftE(%) | Error(m) | Order p");
                sb.AppendLine("-----------------------------------------------------------------------------");
                foreach (var r in _lastBenchmarkRows)
                {
                    sb.AppendFormat(
                        CultureInfo.InvariantCulture,
                        "{0,-3} | {1,-7} | {2,-15} | {3,10:F2} | {4,9:F4} | {5,8:F5} | {6,5:F2}\n",
                        r.BodyCountN, r.SolverName, r.PlannerName, r.ElapsedMs, r.EnergyDriftPct, r.TrajectoryRmsErrorM, r.ConvergenceOrderP);
                }
                if (_tableTxt != null) _tableTxt.text = sb.ToString();
            }
            catch (GameException ex) { _showPopup?.Invoke(ex.UserMessage); }
        }

        private void OnClickExportResults()
        {
            try
            {
                _playClick?.Invoke();
                Refresh();
                string csvPath = _game.Exporter.ExportTelemetryCsv(_game.Runner.TelemetryHistory);
                string pngPath = _chart != null && _chart.ChartTexture != null
                    ? _game.Exporter.ExportTexturePng(_chart.ChartTexture, "scientific_chart")
                    : "(No image)";

                var snap = new SimulationPreset
                {
                    presetId = "ExportedSnapshot",
                    title = $"Snapshot {_game.CurrentArenaId}",
                    seed = _game.Runner.Rng.Seed,
                    arenaId = _game.CurrentArenaId,
                    gameMode = _game.CurrentGameMode.ToString(),
                    solverName = _game.Runner.ActiveSolver.SolverName,
                    plannerName = _game.Runner.ActivePlanner.PlannerName,
                    stepSizeH = _game.StepDeltaTime,
                    teamSize = _game.CurrentTeamSize
                };
                string jsonPath = _game.Exporter.ExportPresetJson(snap);

                if (_lastBenchmarkRows != null && _lastBenchmarkRows.Count > 0)
                    _game.Exporter.ExportBenchmarkCsv(_lastBenchmarkRows);

                _showPopup?.Invoke($"Exported scientific experiment files:\n- CSV: {csvPath}\n- PNG: {pngPath}\n- JSON: {jsonPath}");
            }
            catch (GameException ex) { _showPopup?.Invoke(ex.UserMessage); }
        }
    }
}
