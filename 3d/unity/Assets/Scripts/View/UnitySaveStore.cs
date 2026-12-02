// Crimson Vigil 3D: stores progress (gold, unlocks, armory, settings) in PlayerPrefs as JSON.
using UnityEngine;

namespace CrimsonVigil.View
{
    public sealed class UnitySaveStore : ISaveStore
    {
        const string Key = "crimson-vigil-3d-save";

        public SaveData Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new SaveData();
            return JsonUtility.FromJson<SaveData>(json) ?? new SaveData();
        }

        public void Save(SaveData d)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
        }
    }
}
