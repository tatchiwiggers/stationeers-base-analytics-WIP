using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Assets.Scripts.Objects;
using Assets.Scripts.Objects.Electrical;
using BaseAnalytics.Core;
using UnityEngine;

namespace BaseAnalytics
{
    /// <summary>
    /// Builds the guide catalog from the player's own game install: names and recipes from
    /// StreamingAssets (background thread, at startup), then kit mappings and solar/window facts from
    /// the loaded prefabs (main thread, once a world is running).
    /// </summary>
    public static class GameKnowledge
    {
        static Catalog _catalog = Catalog.Empty;
        static GameFacts _facts = new GameFacts();
        static volatile bool _filesLoaded;
        static bool _prefabsRead;
        static string _guidesJson;
        static readonly object _lock = new object();

        public static Catalog Catalog => _catalog;
        public static GameFacts Facts => _facts;

        public static void LoadFilesInBackground()
        {
            var path = Application.streamingAssetsPath;
            new Thread(() =>
            {
                try
                {
                    var c = Catalog.Load(path);
                    lock (_lock) { _catalog = c; _guidesJson = null; _topicsJson = null; }
                    _filesLoaded = true;
                    Debug.Log($"[BaseAnalytics] catalog: {c.Count} items from game data");
                }
                catch (Exception e)
                {
                    Debug.LogWarning($"[BaseAnalytics] could not read game data: {e.Message}");
                }
            }) { IsBackground = true, Name = "BaseAnalytics.Catalog" }.Start();
        }

        /// <summary>Call from the main thread while in a world; does its work once.</summary>
        public static void ReadPrefabsOnce()
        {
            if (_prefabsRead || !_filesLoaded) return;
            _prefabsRead = true;
            var facts = new GameFacts();
            var kits = new List<(string kit, List<string> builds)>();
            try
            {
                var prefabs = new List<Thing>(Prefab.AllPrefabs);
                var panelMasks = new List<int>();

                foreach (var t in prefabs)
                {
                    if (t == null) continue;
                    try
                    {
                        if (t is IConstructionKit kit)
                        {
                            var built = kit.GetConstructedPrefabs();
                            if (built != null && built.Count > 0)
                                kits.Add((t.PrefabName, built.Where(b => b != null).Select(b => b.PrefabName).ToList()));
                        }
                        if (t is SolarPanel sp)
                        {
                            facts.SolarPanels.Add(new SolarPanelFact { Prefab = sp.PrefabName, WeatherDamageScale = sp.WeatherDamageScale });
                            panelMasks.Add(sp.CollisionMask.value);
                        }
                        if (t is Cable cable && !(t.PrefabName ?? "").Contains("Burnt"))
                        {
                            var type = cable.CableType.ToString();
                            if (!facts.CableLimitW.ContainsKey(type)) facts.CableLimitW[type] = cable.MaxVoltage;
                        }
                        if (t.PrefabName == "StructurePipeStraight") facts.PipeHeatScale = t.ThermodynamicsScale;
                        if (t.PrefabName == "StructureInsulatedPipeStraight") facts.InsulatedPipeHeatScale = t.ThermodynamicsScale;
                    }
                    catch (Exception e) { if (facts.Errors.Count < 10) facts.Errors.Add($"{t.PrefabName}: {e.Message}"); }
                }

                // A window blocks the sun if any solid collider sits on a layer the panels' sun ray checks.
                var mask = panelMasks.Count > 0 ? panelMasks.Aggregate((a, b) => a | b) : 0;
                foreach (var t in prefabs)
                {
                    if (t == null) continue;
                    var name = t.PrefabName ?? "";
                    var isWindow = t is WallTransparent || (t is Structure && (name.Contains("Window") || name.Contains("Glass")));
                    if (!isWindow || name.Contains("Shutter") || name.Contains("Chute")) continue;
                    try
                    {
                        var layers = t.GetComponentsInChildren<Collider>(true)
                            .Where(c => c != null && !c.isTrigger)
                            .Select(c => c.gameObject.layer).Distinct().ToList();
                        facts.Windows.Add(new WindowFact
                        {
                            Prefab = name,
                            Layers = layers,
                            BlocksSun = layers.Any(l => (mask & (1 << l)) != 0),
                        });
                    }
                    catch (Exception e) { if (facts.Errors.Count < 10) facts.Errors.Add($"{name}: {e.Message}"); }
                }
                facts.Loaded = true;
            }
            catch (Exception e)
            {
                facts.Errors.Add(e.Message);
            }

            lock (_lock)
            {
                foreach (var (kit, builds) in kits) _catalog.AddKit(kit, builds);
                _facts = facts;
                _guidesJson = null;
                _topicsJson = null;
            }
            Debug.Log($"[BaseAnalytics] facts: {kits.Count} kits, {facts.SolarPanels.Count} solar panels ({facts.StormProofPanels.Count()} storm-proof), " +
                      $"{facts.Windows.Count} windows ({facts.SunWindows.Count()} let sunlight through), " +
                      $"cable limits {string.Join("/", facts.CableLimitW.Select(kv => kv.Key + "=" + kv.Value))} W, pipe heat {facts.PipeHeatScale} vs insulated {facts.InsulatedPipeHeatScale}");
        }

        public static string GuidesJson()
        {
            lock (_lock)
            {
                return _guidesJson ??= GuideJson.All(_catalog, _facts);
            }
        }

        static string _topicsJson;

        public static string TopicsJson()
        {
            lock (_lock)
            {
                return _topicsJson ??= GuideJson.Topics(_catalog, _facts);
            }
        }

        public static string SearchJson(string query)
        {
            if (query != null && query.Length > 80) query = query.Substring(0, 80);
            lock (_lock) return GuideJson.Search(_catalog, _facts, query ?? "");
        }

        public static string FactsJson()
        {
            lock (_lock) return GuideJson.Facts(_catalog, _facts);
        }
    }
}
