using System;
using System.Collections.Generic;
using UnityEngine;

namespace CosmicExplorer
{
    [Serializable]
    public class QuizQuestion
    {
        public string q;
        public string[] options;
        public int answer;
    }

    [Serializable]
    public class DestinationInfo
    {
        public string id;
        public string name;
        public string indianName;
        public string kind;
        public string subtitle;
        public string[] stats;
        public string[] facts;
        public QuizQuestion[] quiz;
    }

    [Serializable]
    public class GameDataFile
    {
        public DestinationInfo[] destinations;
    }

    /// <summary>Loads all facts and quiz questions from Resources/destinations.json.</summary>
    public static class GameData
    {
        static Dictionary<string, DestinationInfo> map;
        static List<string> order;

        /// <summary>Position of a destination in the data file (used to sort the Explorer's Log).</summary>
        public static int OrderOf(string id)
        {
            Load();
            int i = order.IndexOf(id);
            return i < 0 ? 999 : i;
        }

        public static DestinationInfo Get(string id)
        {
            Load();
            map.TryGetValue(id, out var d);
            return d;
        }

        static void Load()
        {
            if (map != null) return;
            map = new Dictionary<string, DestinationInfo>();
            order = new List<string>();
            var ta = Resources.Load<TextAsset>("destinations");
            if (ta == null)
            {
                Debug.LogError("Cosmic Explorer: Resources/destinations.json is missing.");
                return;
            }
            var file = JsonUtility.FromJson<GameDataFile>(ta.text);
            foreach (var d in file.destinations) { map[d.id] = d; order.Add(d.id); }
        }
    }
}
