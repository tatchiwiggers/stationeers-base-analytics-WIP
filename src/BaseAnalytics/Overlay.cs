using System;
using System.Collections.Generic;
using Assets.Scripts;
using Assets.Scripts.GridSystem;
using BaseAnalytics.Core;
using UnityEngine;

namespace BaseAnalytics
{
    /// <summary>
    /// In-game dashboard panel (hotkey, default F8), tabbed and clickable, plus alert pop-ups.
    /// While the panel is open it registers as a MouseModeController modal (like Stationpedia or the
    /// IC editor), so the game frees the cursor and the tabs are clickable; closing it restores play.
    /// </summary>
    public class Overlay : MonoBehaviour, IModal
    {
        // IModal: tell the game to free the mouse cursor while the dashboard is open.
        public bool UnlockCursor => true;

        const int MaxPanelFix = 5;
        const int MaxPanelBuild = 3;

        static string PriorityColor(int p) => p >= 80 ? "#ff6b6b" : p >= 50 ? "#ffc04d" : "#7fb8ff";
        const int MaxToasts = 4;
        const float K = 273.15f;

        bool _visible;
        bool _modalActive;
        int _tab;
        static readonly string[] TabNames = { "Overview", "Power", "Life support", "Diagnostics" };
        bool _wasInWorld;
        long _lastSeq;
        readonly List<(Alert alert, float until)> _toasts = new List<(Alert, float)>();

        GUIStyle _box, _title, _text, _small, _hint, _grade, _toastCrit, _toastWarn, _toastInfo, _marker, _tabOn, _tabOff, _section, _card, _cardTitle;
        Texture2D _bg, _bgCrit, _bgWarn, _bgInfo, _line, _tabBg, _cardBg;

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
                SetModal(false);   // leaving the world: hand the cursor back
            }
            _wasInWorld = inWorld;
            if (!inWorld) return;
            GameKnowledge.ReadPrefabsOnce();

            var typing = (KeyManager.InputState & KeyInputState.Typing) != 0;
            if (!typing && Plugin.PanelKey != null && Plugin.PanelKey.Value.IsDown())
                _visible = !_visible;
            // F9 steps forward, F7 steps back; tabs are also clickable (see SetModal below).
            if (_visible && !typing && Plugin.TabKey != null && Plugin.TabKey.Value.IsDown())
                _tab = (_tab + 1) % TabNames.Length;
            if (_visible && !typing && Plugin.TabBackKey != null && Plugin.TabBackKey.Value.IsDown())
                _tab = (_tab + TabNames.Length - 1) % TabNames.Length;

            // Open panel => register a modal so the game frees the cursor (tabs become clickable).
            SetModal(_visible);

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

        /// <summary>Register/unregister as a MouseModeController modal so the game frees/relocks the cursor.</summary>
        void SetModal(bool on)
        {
            if (on == _modalActive) return;
            try
            {
                if (on) MouseModeController.AddModal(this);
                else MouseModeController.RemoveModal(this);
                _modalActive = on;
            }
            catch (Exception e)
            {
                // Never let a cursor hiccup break the panel; just leave the flag as-is.
                Debug.LogWarning("[BaseAnalytics] mouse mode toggle failed: " + e.Message);
            }
        }

        void InitStyles()
        {
            if (_box != null) return;
            _bg = Solid(new Color(0.06f, 0.08f, 0.11f, 0.88f));
            _bgCrit = Solid(new Color(0.45f, 0.08f, 0.08f, 0.92f));
            _bgWarn = Solid(new Color(0.42f, 0.30f, 0.05f, 0.92f));
            _bgInfo = Solid(new Color(0.10f, 0.22f, 0.38f, 0.92f));
            _line = Solid(new Color(1f, 1f, 1f, 0.12f));
            _tabBg = Solid(new Color(1f, 1f, 1f, 0.09f));
            _box = new GUIStyle(GUI.skin.box) { padding = new RectOffset(18, 18, 16, 16), alignment = TextAnchor.UpperLeft };
            _box.normal.background = _bg;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, richText = true };
            _title.normal.textColor = Color.white;
            // Vertical margins on every line give the panel breathing room (fixes the "cramped" look).
            _text = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, wordWrap = true, margin = new RectOffset(0, 0, 3, 3) };
            _text.normal.textColor = new Color(0.9f, 0.92f, 0.95f);
            _small = new GUIStyle(_text) { fontSize = 12, margin = new RectOffset(0, 0, 2, 2) };
            _small.normal.textColor = new Color(0.72f, 0.77f, 0.82f);
            _hint = new GUIStyle(_text) { fontSize = 12, fontStyle = FontStyle.Italic, margin = new RectOffset(0, 0, 2, 4) };
            _hint.normal.textColor = new Color(0.8f, 0.82f, 0.86f);
            _section = new GUIStyle(_text) { fontSize = 11, fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 2, 4) };
            _section.normal.textColor = new Color(0.55f, 0.62f, 0.72f);
            // Cards: an inset box with a visible outline so each section reads as its own panel
            // instead of a wall of text. A 9-sliced bordered texture keeps a crisp 1px edge.
            _cardBg = BorderTex(new Color(1f, 1f, 1f, 0.06f), new Color(0.52f, 0.66f, 0.86f, 0.33f));
            _card = new GUIStyle(GUI.skin.box) { padding = new RectOffset(14, 14, 11, 13), margin = new RectOffset(0, 0, 0, 0), border = new RectOffset(2, 2, 2, 2), alignment = TextAnchor.UpperLeft };
            _card.normal.background = _cardBg;
            _cardTitle = new GUIStyle(_text) { fontSize = 12, fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 0, 6) };
            _cardTitle.normal.textColor = new Color(0.66f, 0.81f, 1f);
            _grade = new GUIStyle(_title) { fontSize = 28, alignment = TextAnchor.MiddleRight };
            _tabOn = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, richText = true, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(12, 12, 6, 6) };
            _tabOn.normal.textColor = Color.white; _tabOn.normal.background = _tabBg;
            _tabOff = new GUIStyle(_tabOn) { fontStyle = FontStyle.Normal };
            _tabOff.normal.textColor = new Color(0.6f, 0.66f, 0.74f); _tabOff.normal.background = null;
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

        /// <summary>
        /// A small texture with a 1px <paramref name="edge"/> outline around a <paramref name="fill"/>
        /// interior, for 9-slice card backgrounds (pair with GUIStyle.border = (2,2,2,2) so the
        /// outline stays a crisp 1px as the card stretches).
        /// </summary>
        static Texture2D BorderTex(Color fill, Color edge)
        {
            const int n = 6;
            var t = new Texture2D(n, n) { hideFlags = HideFlags.HideAndDontSave };
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                    t.SetPixel(x, y, (x == 0 || y == 0 || x == n - 1 || y == n - 1) ? edge : fill);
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
            const float w = 480f;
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
            Divider();

            DrawTabBar();
            switch (_tab)
            {
                case 1: DrawPower(s); break;
                case 2: DrawLife(st, s); break;
                case 3: DrawDiagnostics(st, s); break;
                default: DrawOverview(st, s); break;
            }

            GUILayout.FlexibleSpace();
            var web = Plugin.WebEnabled.Value ? $" · web http://localhost:{Plugin.WebPort.Value}/" : "";
            GUILayout.Label($"<color=#8b97a8>click or {Plugin.TabBackKey.Value}/{Plugin.TabKey.Value} = tabs · {Plugin.PanelKey.Value} closes{web}</color>", _small);

            GUILayout.EndVertical();
            GUILayout.EndArea();
        }

        void DrawTabBar()
        {
            GUILayout.BeginHorizontal();
            for (var i = 0; i < TabNames.Length; i++)
            {
                if (GUILayout.Button(i == _tab ? $"▸ {TabNames[i]}" : TabNames[i],
                        i == _tab ? _tabOn : _tabOff, GUILayout.ExpandWidth(false)))
                    _tab = i;
                GUILayout.Space(6);
            }
            GUILayout.FlexibleSpace();
            GUILayout.EndHorizontal();
            Divider();
        }

        /// <summary>A thin full-width separator line with space above and below.</summary>
        void Divider()
        {
            GUILayout.Space(6);
            var r = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            GUI.DrawTexture(r, _line);
            GUILayout.Space(8);
        }

        // --- Cards -------------------------------------------------------------
        // Each section of a tab sits in its own inset box with a coloured header, so
        // the panel reads as a set of cards instead of one long block of text.

        /// <summary>Open a full-width card with a header. Pair with EndCard().</summary>
        void BeginCard(string header, string headerColor = null)
        {
            GUILayout.BeginVertical(_card);
            if (!string.IsNullOrEmpty(header))
                GUILayout.Label(headerColor == null ? header : $"<color={headerColor}>{header}</color>", _cardTitle);
        }

        /// <summary>Open a fixed-width card (used for the two-column stat rows).</summary>
        void BeginCard(string header, float width, string headerColor = null)
        {
            GUILayout.BeginVertical(_card, GUILayout.Width(width));
            if (!string.IsNullOrEmpty(header))
                GUILayout.Label(headerColor == null ? header : $"<color={headerColor}>{header}</color>", _cardTitle);
        }

        void EndCard()
        {
            GUILayout.EndVertical();
            GUILayout.Space(CardGap);
        }

        // Vertical gap between stacked cards, and horizontal gap between the two columns.
        const float CardGap = 11f;
        // Half-width for the two-column stat row (panel inner width ≈ 444, minus the gap).
        const float HalfCard = 214f;

        void DrawOverview(BaseState st, Snapshot s)
        {
            // Power card (full width: it carries the verdict line).
            float used = 0, generated = 0, stored = 0, cap = 0, rate = 0;
            foreach (var p in s.Power) { used += p.UsedW; generated += p.GeneratedW; stored += p.StoredJ; cap += p.CapacityJ; rate += p.BatteryRateW; }
            var batt = cap > 0 ? $" · batteries {stored / cap * 100:0}%{(rate < -1 ? $" (empty in {AlertEngine.FormatMinutes(stored / -rate / 60f)})" : rate > 1 ? " charging" : "")}" : "";
            var verdict = PowerDiagnosis.Overall(s);
            var vColor = verdict.Status == PowerStatus.Shortage ? "#ff6b6b"
                : verdict.Status == PowerStatus.Deficit ? "#ff9a4d"
                : verdict.Status == PowerStatus.OnBatteries ? "#ffc04d" : "#5ee38b";
            BeginCard("POWER");
            GUILayout.Label($"{Watts(used)} used · {Watts(generated)} generated{batt}", _text);
            GUILayout.Label($"<color={vColor}>{verdict.Text}</color>", _hint);
            EndCard();

            // Two-column stat row: Air | Pipes.
            int habitats = 0; float o2 = 0, temp = 0;
            foreach (var r in s.Rooms) if (r.IsHabitat) { habitats++; o2 += r.O2KPa; temp += r.TempK - K; }
            int stressed = 0, burst = 0;
            foreach (var n in s.Pipes) { stressed += n.Stressed; burst += n.Burst; }
            GUILayout.BeginHorizontal();
            BeginCard("AIR", HalfCard);
            if (habitats > 0)
            {
                GUILayout.Label($"{habitats} breathable of {s.Rooms.Count}", _text);
                GUILayout.Label($"avg O2 {o2 / habitats:0.0} kPa · {temp / habitats:0} °C", _small);
            }
            else GUILayout.Label($"{s.Rooms.Count} room(s), none breathable", _text);
            GUILayout.EndVertical();
            GUILayout.Space(CardGap);
            BeginCard("PIPES", HalfCard);
            GUILayout.Label($"{s.Pipes.Count} network(s)", _text);
            GUILayout.Label($"<color={(stressed > 0 ? "#ffc04d" : "#8b97a8")}>{stressed} strained</color> · <color={(burst > 0 ? "#ff6b6b" : "#8b97a8")}>{burst} burst</color>", _small);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(CardGap);

            // You / Needs card.
            var pl = s.Player;
            if (pl.Present && !pl.Dead)
            {
                BeginCard("YOU");
                var suit = pl.HasSuit ? $" · suit air {(pl.SuitAirKPa >= 0 ? $"{pl.SuitAirKPa:0} kPa" : "none")} · suit battery {(pl.SuitBattery >= 0 ? $"{pl.SuitBattery * 100:0}%" : "none")}" : "";
                GUILayout.Label($"food {pl.Food * 100:0}% · water {pl.Water * 100:0}% · health {pl.Health * 100:0}%{suit}", _text);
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
                    GUILayout.Label(string.Join(" · ", parts), _small);
                }
                EndCard();
            }

            if (s.Weather.Scheduled || s.Weather.Running)
            {
                BeginCard("WEATHER");
                GUILayout.Label($"{s.Weather.Display}{(s.Weather.Running ? " (now)" : $" in {AlertEngine.FormatMinutes(s.Weather.SecondsUntil / 60f)}")}", _text);
                EndCard();
            }

            // Fix now card.
            if (st.FixNow.Count == 0)
            {
                BeginCard("FIX NOW", "#5ee38b");
                GUILayout.Label("<color=#5ee38b>Nothing, all good.</color>", _text);
                EndCard();
            }
            else
            {
                BeginCard($"FIX NOW  <color=#8b97a8>({st.Alerts.Count} alert{(st.Alerts.Count == 1 ? "" : "s")}{(Plugin.WebEnabled.Value ? " · stuck? \"Fix me\" on the dashboard" : "")})</color>");
                for (var i = 0; i < st.FixNow.Count && i < MaxPanelFix; i++)
                {
                    var f = st.FixNow[i];
                    GUILayout.Label($"<color={PriorityColor(f.Priority)}>{i + 1}.</color> {f.Title}", _text);
                    // The reason is the answer: it stays behind the dashboard's "Fix me" button (no spoilers).
                    if (!Plugin.WebEnabled.Value) GUILayout.Label(f.Why, _hint);
                    if (f.HasPos)
                        GUILayout.Label($"<color=#4fc3f7>where:</color> {Where.Describe(f.Pos, s.Player)}{(f.Places > 1 ? $" (first of {f.Places})" : "")}", _small);
                }
                EndCard();
            }

            // Build next card.
            if (st.BuildNext.Count > 0)
            {
                BeginCard("BUILD NEXT", "#7fb8ff");
                for (var i = 0; i < st.BuildNext.Count && i < MaxPanelBuild; i++)
                    GUILayout.Label($"<color=#7fb8ff>+</color> {st.BuildNext[i].Title}", _text);
                EndCard();
            }
        }

        void DrawPower(Snapshot s)
        {
            if (s.Power.Count == 0)
            {
                GUILayout.Label("No powered networks yet. Build a generator (or solar + a battery) to start.", _text);
                return;
            }
            var shown = 0;
            foreach (var p in s.Power)
            {
                if (shown++ >= 4) { GUILayout.Label($"<color=#8b97a8>+{s.Power.Count - 4} more network(s) on the web dashboard</color>", _small); break; }
                var v = PowerDiagnosis.Diagnose(p, s);
                var col = v.Status == PowerStatus.Shortage ? "#ff6b6b"
                    : v.Status == PowerStatus.Deficit ? "#ff9a4d"
                    : v.Status == PowerStatus.OnBatteries ? "#ffc04d" : "#5ee38b";
                BeginCard(PowerDiagnosis.NetName(p));
                var life = p.BatteryRateW < -1 ? $" · empty in {AlertEngine.FormatMinutes(p.StoredJ / -p.BatteryRateW / 60f)}"
                    : p.BatteryRateW > 1 ? " · charging" : "";
                var battpct = p.CapacityJ > 0 ? $"{p.StoredRatio * 100:0}%" : "none";
                GUILayout.Label($"{Watts(p.UsedW)} used · {Watts(p.GeneratedW)} generated · batt {battpct}{life}", _small);
                if (p.SolarPanels > 0)
                    GUILayout.Label($"solar {p.SolarPanels} panel(s), {p.StormProofPanels} storm-proof · {Watts(p.SolarW)} now", _small);
                if (p.CableLimitW > 0)
                {
                    var ccol = p.CableUse >= 0.95f ? "#ff6b6b" : p.CableUse >= 0.8f ? "#ffc04d" : "#8b97a8";
                    GUILayout.Label($"<color={ccol}>cables at {p.CableUse * 100:0}% of limit</color>", _small);
                }
                GUILayout.Label($"<color={col}>{v.Text}</color>", _hint);
                EndCard();
            }
        }

        void DrawLife(BaseState st, Snapshot s)
        {
            // Rooms card.
            if (s.Rooms.Count == 0)
            {
                BeginCard("ROOMS");
                GUILayout.Label("No sealed rooms yet. Seal a room and pressurise it to make it breathable.", _text);
                EndCard();
            }
            else
            {
                BeginCard($"ROOMS  <color=#8b97a8>({s.Rooms.Count})</color>");
                var shown = 0;
                foreach (var r in s.Rooms)
                {
                    if (shown++ >= 6) { GUILayout.Label($"<color=#8b97a8>+{s.Rooms.Count - 6} more on the web dashboard</color>", _small); break; }
                    var o2pct = r.PressureKPa > 0 ? r.O2KPa / r.PressureKPa * 100 : 0;
                    var col = r.Fire ? "#ff6b6b" : r.IsHabitat ? "#5ee38b" : "#ffc04d";
                    GUILayout.Label($"<color={col}>•</color> {r.PressureKPa:0} kPa · O2 {o2pct:0}% · CO2 {r.CO2KPa:0.0} kPa · {r.TempK - K:0} °C{(r.Fire ? "  <color=#ff6b6b>FIRE</color>" : "")}", _small);
                }
                EndCard();
            }

            // Pipes + Plants, two columns.
            int stressed = 0, burst = 0;
            foreach (var n in s.Pipes) { stressed += n.Stressed; burst += n.Burst; }
            GUILayout.BeginHorizontal();
            BeginCard("PIPES", HalfCard);
            GUILayout.Label($"{s.Pipes.Count} network(s)", _text);
            GUILayout.Label($"<color={(stressed > 0 ? "#ffc04d" : "#8b97a8")}>{stressed} strained</color> · <color={(burst > 0 ? "#ff6b6b" : "#8b97a8")}>{burst} burst</color>", _small);
            GUILayout.EndVertical();
            GUILayout.Space(CardGap);
            BeginCard("PLANTS", HalfCard);
            GUILayout.Label($"{s.Plants.Count} growing", _text);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(CardGap);

            // Devices card.
            var bad = new List<string>(); var badCount = 0;
            foreach (var d in s.Devices) if (d.Error || d.Broken) { badCount++; if (bad.Count < 5) bad.Add(d.Name); }
            BeginCard("DEVICES");
            if (badCount == 0) GUILayout.Label("<color=#5ee38b>All healthy</color>", _text);
            else GUILayout.Label($"<color=#ff9a4d>{badCount} need attention</color>: {string.Join(", ", bad)}", _text);
            EndCard();
        }

        void DrawDiagnostics(BaseState st, Snapshot s)
        {
            var checks = Diagnostics.Run(s, st.Alerts);
            if (checks.Count == 0) { BeginCard("DIAGNOSTICS"); GUILayout.Label("No checks to run yet.", _text); EndCard(); return; }
            string group = null; var shown = 0; var open = false;
            foreach (var c in checks)
            {
                if (shown++ >= 16)
                {
                    if (open) EndCard();
                    GUILayout.Label($"<color=#8b97a8>+{checks.Count - 16} more in the web Diagnostics tab</color>", _small);
                    return;
                }
                if (c.Group != group)
                {
                    if (open) EndCard();
                    group = c.Group;
                    BeginCard(group.ToUpperInvariant());
                    open = true;
                }
                string g, col;
                switch (c.Status)
                {
                    case CheckStatus.Fail: g = "✖"; col = "#ff6b6b"; break;
                    case CheckStatus.Warn: g = "▲"; col = "#ffc04d"; break;
                    case CheckStatus.Pass: g = "✔"; col = "#5ee38b"; break;
                    default: g = "•"; col = "#7fb8ff"; break;
                }
                GUILayout.Label($"<color={col}>{g}</color> {c.Title}", _small);
            }
            if (open) EndCard();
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
            SetModal(false);
            WebServer.Stop();
        }
    }
}
