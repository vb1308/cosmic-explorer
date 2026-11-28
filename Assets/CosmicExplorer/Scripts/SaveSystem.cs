using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    [Serializable]
    public class ProgressData
    {
        public List<string> explored = new List<string>();
        public List<string> failed = new List<string>();
        public int stardust;
        public List<string> owned = new List<string> { "hull_white", "trail_cyan" };
        public string hull = "hull_white";
        public string trail = "trail_cyan";
        public List<string> achievements = new List<string>();
        public List<string> secrets = new List<string>();
        public List<string> telescopeDone = new List<string>();
        public int perfectCount;
    }

    /// <summary>All achievements in the game.</summary>
    public static class Achievements
    {
        public static readonly (string id, string title, string desc)[] All =
        {
            ("first_steps", "First Steps", "Explore your first stop"),
            ("moonwalker", "Moonwalker", "Explore the Moon"),
            ("ring_master", "Ring Master", "Explore Saturn"),
            ("planet_hunter", "Planet Hunter", "Explore all 8 planets"),
            ("warp_speed", "Warp Speed", "Fly through a warp gate"),
            ("astronomer", "Astronomer", "Connect a constellation with the telescope"),
            ("star_gazer", "Star Gazer", "Explore 3 constellations"),
            ("perfect_mind", "Perfect Mind", "Get 5 quizzes right on the first try"),
            ("shopper", "Upgrade Time", "Buy your first ship upgrade"),
            ("moon_collector", "Moon Collector", "Visit 6 bonus moons"),
            ("rashi_master", "Rashi Master", "Visit all 12 rashis of the zodiac"),
            ("escape_artist", "Escape Artist", "Escape the black hole's gravity"),
            ("secret_finder", "Secret Finder", "Discover a hidden secret"),
            ("treasure_hunter", "Treasure Hunter", "Discover all 3 hidden secrets"),
            ("photographer", "Space Photographer", "Take a photo in photo mode"),
            ("event_horizon", "Event Horizon", "Explore Sagittarius A*"),
            ("cosmic_legend", "Cosmic Legend", "Explore every stop in the game"),
        };

        public static string Title(string id)
        {
            foreach (var a in All) if (a.id == id) return a.title;
            return id;
        }
    }

    /// <summary>Saves progress on this computer (PlayerPrefs), so the game continues where you left off.</summary>
    public static class SaveSystem
    {
        const string Key = "CosmicExplorer.Save.v1";

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        public static ProgressData Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new ProgressData();
            try { return JsonUtility.FromJson<ProgressData>(json) ?? new ProgressData(); }
            catch { return new ProgressData(); }
        }

        public static void Save(ProgressData data)
        {
            if (GameManager.DemoMode) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }

    public class ShopItem
    {
        public string id, name, kind;
        public int cost;
        public Color color;
        public string requires;
    }

    /// <summary>Everything you can buy in the hangar with Stardust.</summary>
    public static class Shop
    {
        public static readonly ShopItem[] Items =
        {
            new ShopItem { id = "engine1", name = "Engine Boost I  (+35% speed)", kind = "engine", cost = 300 },
            new ShopItem { id = "engine2", name = "Engine Boost II  (+70% speed)", kind = "engine", cost = 600, requires = "engine1" },
            new ShopItem { id = "hull_white", name = "Hull: Classic White", kind = "hull", cost = 0, color = new Color(0.86f, 0.88f, 0.92f) },
            new ShopItem { id = "hull_crimson", name = "Hull: Crimson", kind = "hull", cost = 150, color = new Color(0.75f, 0.08f, 0.1f) },
            new ShopItem { id = "hull_midnight", name = "Hull: Midnight Blue", kind = "hull", cost = 150, color = new Color(0.08f, 0.12f, 0.32f) },
            new ShopItem { id = "hull_emerald", name = "Hull: Emerald", kind = "hull", cost = 150, color = new Color(0.05f, 0.55f, 0.3f) },
            new ShopItem { id = "hull_gold", name = "Hull: Royal Gold", kind = "hull", cost = 250, color = new Color(1f, 0.72f, 0.2f) },
            new ShopItem { id = "trail_cyan", name = "Engine Trail: Cyan", kind = "trail", cost = 0, color = new Color(0.6f, 2.4f, 5f) },
            new ShopItem { id = "trail_pink", name = "Engine Trail: Nebula Pink", kind = "trail", cost = 100, color = new Color(5f, 0.8f, 3f) },
            new ShopItem { id = "trail_gold", name = "Engine Trail: Solar Gold", kind = "trail", cost = 100, color = new Color(5f, 3.2f, 0.6f) },
            new ShopItem { id = "trail_green", name = "Engine Trail: Aurora Green", kind = "trail", cost = 100, color = new Color(0.8f, 5f, 1.6f) },
        };

        public static ShopItem Get(string id)
        {
            foreach (var i in Items) if (i.id == id) return i;
            return null;
        }

        static readonly (int need, string name)[] Ranks =
        {
            (0, "Space Cadet"), (6, "Navigator"), (12, "Captain"), (18, "Star Commander"), (25, "Cosmic Legend")
        };

        public static string RankFor(int explored)
        {
            string r = Ranks[0].name;
            foreach (var (need, name) in Ranks) if (explored >= need) r = name;
            return r;
        }
    }
}
