// Crimson Vigil 3D: persistent progress. Field names are kept simple so Unity's JsonUtility can
// serialise it (no dictionaries).
using System;
using System.Collections.Generic;

namespace CrimsonVigil
{
    [Serializable]
    public sealed class ShopRank
    {
        public string id;
        public int rank;
    }

    [Serializable]
    public sealed class SaveData
    {
        public int gold;
        public List<ShopRank> shop = new List<ShopRank>();
        public List<string> unlocked = new List<string> { "mara", "corvin", "ysolde" };
        public string lastChar = "mara";
        public float bestTime;
        public int bestKills, bestLevel, wins, runs, spent;
        public bool sound = true, music = true, dmgNums = true;
        public float volume = 0.8f;

        public int Rank(string id)
        {
            foreach (var r in shop) if (r.id == id) return r.rank;
            return 0;
        }

        public void SetRank(string id, int rank)
        {
            foreach (var r in shop) if (r.id == id) { r.rank = rank; return; }
            shop.Add(new ShopRank { id = id, rank = rank });
        }

        public bool IsUnlocked(string id) => unlocked.Contains(id);
    }

    public interface ISaveStore
    {
        SaveData Load();
        void Save(SaveData data);
    }

    public sealed class MemorySaveStore : ISaveStore
    {
        SaveData data = new SaveData();
        public SaveData Load() => data;
        public void Save(SaveData d) { data = d; }
    }

    public static class Progress
    {
        public static ISaveStore Store = new MemorySaveStore();
        public static SaveData Data = new SaveData();

        public static void Load()
        {
            try { Data = Store.Load() ?? new SaveData(); }
            catch (Exception) { Data = new SaveData(); }
            if (Data.unlocked == null || Data.unlocked.Count == 0) Data.unlocked = new List<string> { "mara", "corvin", "ysolde" };
            if (Data.shop == null) Data.shop = new List<ShopRank>();
        }

        public static void Save()
        {
            try { Store.Save(Data); } catch (Exception) { }
        }

        public static void Reset()
        {
            Data = new SaveData();
            Save();
        }
    }
}
