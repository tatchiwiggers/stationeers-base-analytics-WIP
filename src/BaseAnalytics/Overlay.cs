using System;
using System.Collections.Generic;
using Assets.Scripts;
using Assets.Scripts.GridSystem;
using BaseAnalytics.Core;
using UnityEngine;

namespace BaseAnalytics
{
    /// <summary>In-game panel (hotkey, default F8) and alert pop-ups. Read-only: never takes mouse or keyboard focus.</summary>
    public class Overlay : MonoBehaviour
    {
        const int MaxPanelFix = 5;
        const int MaxPanelBuild = 3;

        static string PriorityColor(int p) => p >= 80 ? "#ff6b6b" : p >= 50 ? "#ffc04d" : "#7fb8ff";
        const int MaxToasts = 4;
        const float K = 273.15f;

        bool _visible;
        bool _wasInWorld;
        long _lastSeq;
        readonly List<(Alert alert, float until)> _toasts = new List<(Alert, float)>();

        GUIStyle _box, _title, _text, _small, _hint, _grade, _toastCrit, _toastWarn, _toastInfo, _marker;
        Texture2D _bg, _bgCrit, _bgWarn, _bgInfo;

        static bool InWorld
        {
            get
            {
                var s = GameManager.GameState;
                return s == GameState.Running || s == GameState.Paused;
            }
        }

        void Update()
        {
            var inWorld = InWorld;
            if (_wasInWorld && !inWorld)
            {
                Shared.Clear();
                Collector.RequestReset();
                _toasts.Clear();
                _lastSeq = 0;
            }
            _wasInWorld = inWorld;
            if (!inWorld) return;
            GameKnowledge.ReadPrefabsOnce();

            var typing = (KeyManager.InputState & KeyInputState.Typing) != 0;
            if (!typing && Plugin.PanelKey != null && Plugin.PanelKey.Value.IsDown())
                _visible = !_visible;

            var st = Shared.Latest;
            if (st != null && st.Sequence != _lastSeq)
            {
                // A new world restarts the sequence; don't replay its alerts as toasts.
                if (st.Sequence > _lastSeq && Plugin.Toasts.Value)
                {
                    foreach (var a in st.NewAlerts)
                    {
                        if (a.Severity == Severity.Info && !Plugin.ToastInfo.Value) continue;
                        _toasts.Add((a, Time.unscaledTime + Plugin.ToastSeconds.Value));
                    }
                }
                _lastSeq = st.Sequence;
            }
            _toasts.RemoveAll(t => t.until < Time.unscaledTime);
            while (_toasts.Count > MaxToasts) _toasts.RemoveAt(0);
        }

        void InitStyles()
        {
            if (_box != null) return;
            _bg = Solid(new Color(0.06f, 0.08f, 0.11f, 0.88f));
            _bgCrit = Solid(new Color(0.45f, 0.08f, 0.08f, 0.92f));
            _bgWarn = Solid(new Color(0.42f, 0.30f, 0.05f, 0.92f));
            _bgInfo = Solid(new Color(0.10f, 0.22f, 0.38f, 0.92f));
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(10, 10, 8, 8), alignment = TextAnchor.UpperLeft };
            _box.normal.background = _bg;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 15, fontStyle = FontStyle.Bold, richText = true };
            _title.normal.textColor = Color.white;
            _text = new GUIStyle(GUI.skin.label) { fontSize = 13, richText = true, wordWrap = true };
            _text.normal.textColor = new Color(0.9f, 0.92f, 0.95f);
            _small = new GUIStyle(_text) { fontSize = 11 };
            _small.normal.textColor = new Color(0.7f, 0.75f, 0.8f);
            _hint = new GUIStyle(_text) { fontSize = 11, fontStyle = FontStyle.Italic };
            _hint.normal.textColor = new Color(0.8f, 0.82f, 0.86f);
            _grade = new GUIStyle(_title) { fontSize = 26, alignment = TextAnchor.MiddleRight };
            _toastCrit = new GUIStyle(_box); _toastCrit.normal.background = _bgCrit;
            _toastWarn = new GUIStyle(_box); _toastWarn.normal.background = _bgWarn;
            _toastInfo = new GUIStyle(_box); _toastInfo.normal.background = _bgInfo;
            _marker = new GUIStyle(_box) { alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold, richText = true, wordWrap = false };
            _marker.normal.background = _bgInfo;
            _marker.normal.textColor = Color.white;
        }

        static Texture2D Solid(Color c)
        {
            var t = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        void OnGUI()
        {
            if (!InWorld) return;
            InitStyles();
            var st = Shared.Latest;
            if (_visible) DrawPanel(st);
            DrawToasts();
            DrawMarker();
        }

        static string SevColor(Severity s) => s == Severity.Critical ? "#ff6b6b" : s == Severity.Warning ? "#ffc04d" : "#7fb8ff";
        static string ScoreColor(int score) => score >= 90 ? "#5ee38b" : score >= 75 ? "#b5e35e" : score >= 60 ? "#ffc04d" : score >= 40 ? "#ff9a4d" : "#ff6b6b";

        void DrawPanel(BaseState st)
        {
            const float w = 430f;
            var x = Screen.width - w - 16f;
            GUILayout.BeginArea(new Rect(x, 16f, w, Screen.height - 32f));
            GUILayout.BeginVertical(_box);

            if (st == null)
            {
                GUILayout.Label("<b>Base Analytics</b>", _title);
                GUILayout.Label("Waiting for the first reading...", _text);
                GUILayout.EndVertical();
                GUILayout.EndArea();
                return;
            }

            var s = st.Snapshot;
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label("<b>Base Analytics</b>", _title);
            var save = string.IsNullOrEmpty(s.SaveName) ? "Unsaved world" : s.SaveName;
            GUILayout.Label($"{save} · {s.World} · day {s.Day} · {(s.SunUp ? "day" : "night")}", _small);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            GUILayout.Label($"<color={ScoreColor(st.Score)}>{st.Score} {st.Grade}</color>", _grade, GUILayout.Width(110));
            GUILayout.EndHorizontal();

            // Summary lines.
            float used = 0, generated = 0, stored = 0, cap = 0, rate = 0;
            foreach (var p in s.Power) { used += p.UsedW; generated += p.GeneratedW; stored += p.StoredJ; cap += p.CapacityJ; rate += p.BatteryRateW; }
            var batt = cap > 0 ? $" · batteries {stored / cap * 100:0}%{(rate < -1 ? $" (empty in {AlertEngine.FormatMinutes(stored / -rate / 60f)})" : rate > 1 ? " charging" : "")}" : "";
            GUILayout.Label($"<b>Power</b>  {Watts(used)} used · {Watts(generated)} generated{batt}", _text);
            var verdict = PowerDiagnosis.Overall(s);
            var vColor = verdict.Status == PowerStatus.Shortage ? "#ff6b6b"
                : verdict.Status == PowerStatus.Deficit ? "#ff9a4d"
                : verdict.Status == PowerStatus.OnBatteries ? "#ffc04d" : "#5ee38b";
            GUILayout.Label($"<color={vColor}>{verdict.Text}</color>", _hint);

            int habitats = 0; float o2 = 0, temp = 0;
            foreach (var r in s.Rooms) if (r.IsHabitat) { habitats++; o2 += r.O2KPa; temp += r.TempK - K; }
            GUILayout.Label(habitats > 0
                ? $"<b>Air</b>  {habitats} breathable room(s) of {s.Rooms.Count} · avg O2 {o2 / habitats:0.0} kPa · {temp / habitats:0} °C"
                : $"<b>Air</b>  {s.Rooms.Count} room(s), none breathable", _text);

            int stressed = 0, burst = 0;
            foreach (var n in s.Pipes) { stressed += n.Stressed; burst += n.Burst; }
            GUILayout.Label($"<b>Pipes</b>  {s.Pipes.Count} network(s) · {stressed} under strain · {burst} burst", _text);

            var pl = s.Player;
            if (pl.Present && !pl.Dead)
            {
                var suit = pl.HasSuit ? $" · suit air {(pl.SuitAirKPa >= 0 ? $"{pl.SuitAirKPa:0} kPa" : "none")} · suit battery {(pl.SuitBattery >= 0 ? $"{pl.SuitBattery * 100:0}%" : "none")}" : "";
                GUILayout.Label($"<b>You</b>  food {pl.Food * 100:0}% · water {pl.Water * 100:0}% · health {pl.Health * 100:0}%{suit}", _text);
                if (st.Needs.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var n in st.Needs)
                    {
                        var v = n.Value;
                        var cut = v.IndexOf(" (", StringComparison.Ordinal);
                        if (cut > 0) v = v.Substring(0, cut);
                        var col = n.Status == "bad" ? "#ff6b6b" : n.Status == "warn" ? "#ffc04d" : "#c8d2de";
                        parts.Add($"{n.Label.ToLowerInvariant()} <color={col}>{v}</color>");
                    }
                    GUILayout.Label("<b>Needs</b>  " + string.Join(" · ", parts), _text);
                }
            }
            if (s.Weather.Scheduled || s.Weather.Running)
                GUILayout.Label($"<b>Weather</b>  {s.Weather.State}{(s.Weather.Running ? "" : $" in {AlertEngine.FormatMinutes(s.Weather.SecondsUntil / 60f)}")}", _text);

            GUILayout.Space(6);
            if (st.FixNow.Count == 0)
            {
                GUILayout.Label("<color=#5ee38b><b>Fix now:</b> nothing, all good.</color>", _text);
            }
            else
            {
                GUILayout.Label($"<b>Fix now</b>  <color=#8b97a8>({st.Alerts.Count} alert{(st.Alerts.Count == 1 ? "" : "s")}{(Plugin.WebEnabled.Value ? " · stuck? \"Fix me\" on the dashboard" : "")})</color>", _text);
                for (var i = 0; i < st.FixNow.Count && i < MaxPanelFix; i++)
                {
                    var f = st.FixNow[i];
                    GUILayout.Label($"<color={PriorityColor(f.Priority)}>{i + 1}.</color> {f.Title}", _text);
                    // The reason is the answer: it stays behind the dashboard's "Fix me" button (no spoilers).
                    if (!Plugin.WebEnabled.Value) GUILayout.Label(f.Why, _hint);
                    if (f.HasPos)
                        GUILayout.Label($"<color=#4fc3f7>where:</color> {Where.Describe(f.Pos, s.Player)}{(f.Places > 1 ? $" (first of {f.Places})" : "")}", _small);
                }
            }
            if (st.BuildNext.Count > 0)
            {
                GUILayout.Space(4);
                GUILayout.Label("<b>Build next</b>", _text);
                for (var i = 0; i < st.BuildNext.Count && i < MaxPanelBuild; i++)
                    GUILayout.Label($"<color=#7fb8ff>+</color> {st.BuildNext[i].Title}", _text);
            }
            if (Plugin.WebEnabled.Value)
                GUILayout.Label($"Dashboard: http://localhost:{Plugin.WebPort.Value}/   ·   {Plugin.PanelKey.Value} closes", _small);

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        /// <summary>
        /// The "find it" marker from the dashboard: a label on the target when it is on screen,
        /// otherwise an arrow at the screen edge pointing the way. Clears itself when you arrive.
        /// </summary>
        void DrawMarker()
        {
            if (!Marker.TryGet(out var pos, out var label)) return;
            var cam = Camera.main;
            if (cam == null) return;
            var world = new Vector3(pos.X, pos.Y, pos.Z);
            var dist = Vector3.Distance(cam.transform.position, world);
            if (dist < 2.5f) { Marker.Clear(); return; }

            var sp = cam.WorldToScreenPoint(world);
            var behind = sp.z < 0f;
            float sx = sp.x, sy = Screen.height - sp.y;
            if (behind) { sx = Screen.width - sx; sy = Screen.height - sy; }
            const float m = 60f;
            var onScreen = !behind && sx >= m && sx <= Screen.width - m && sy >= m && sy <= Screen.height - m;
            float cx = Screen.width / 2f, cy = Screen.height / 2f, dx = sx - cx, dy = sy - cy;
            if (!onScreen)
            {
                if (Mathf.Abs(dx) < 1f && Mathf.Abs(dy) < 1f) dy = 1f;
                var scale = Mathf.Min((cx - m) / Mathf.Max(Mathf.Abs(dx), 0.001f), (cy - m) / Mathf.Max(Mathf.Abs(dy), 0.001f));
                sx = cx + dx * scale;
                sy = cy + dy * scale;
            }
            var arrow = Mathf.Abs(dx) > Mathf.Abs(dy) ? (dx > 0 ? "→" : "←") : (dy > 0 ? "↓" : "↑");
            var text = onScreen ? $"▼ {label}  <color=#9fd8ff>{dist:0} m</color>" : $"{arrow} {label}  <color=#9fd8ff>{dist:0} m</color>";
            var size = _marker.CalcSize(new GUIContent(text));
            var rect = new Rect(sx - size.x / 2f, onScreen ? sy - size.y - 4f : sy - size.y / 2f, size.x, size.y);
            rect.x = Mathf.Clamp(rect.x, 4f, Screen.width - size.x - 4f);
            rect.y = Mathf.Clamp(rect.y, 4f, Screen.height - size.y - 4f);
            GUI.Label(rect, text, _marker);
        }

        void DrawToasts()
        {
            if (_toasts.Count == 0) return;
            const float w = 380f, h = 64f, gap = 8f;
            var y = Screen.height - 24f;
            for (var i = _toasts.Count - 1; i >= 0; i--)
            {
                var a = _toasts[i].alert;
                y -= h;
                var style = a.Severity == Severity.Critical ? _toastCrit : a.Severity == Severity.Warning ? _toastWarn : _toastInfo;
                GUILayout.BeginArea(new Rect(Screen.width - w - 16f, y, w, h), style);
                GUILayout.Label($"<b>{a.Title}</b>", _text);
                // Red and orange: say it needs fixing, but keep the answer for the dashboard's "Fix me" button.
                GUILayout.Label(a.Severity == Severity.Info || !Plugin.WebEnabled.Value ? a.Hint
                    : a.Severity == Severity.Critical ? "Needs fixing now. Stuck? \"Fix me\" on the dashboard."
                    : "Needs fixing. Stuck? \"Fix me\" on the dashboard.", _hint);
                GUILayout.EndArea();
                y -= gap;
            }
        }

        static string Watts(float w)
        {
            var a = Mathf.Abs(w);
            if (a >= 1_000_000) return $"{w / 1_000_000:0.0} MW";
            if (a >= 1000) return $"{w / 1000:0.0} kW";
            return $"{w:0} W";
        }

        void OnDestroy()
        {
            WebServer.Stop();
        }
    }
}
