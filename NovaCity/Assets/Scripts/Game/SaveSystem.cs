using UnityEngine;
using Vetanova.Economy;

namespace Vetanova.Game
{
    /// <summary>Saves the game state as JSON in PlayerPrefs. Fine for a prototype; the real game keeps it on the server.</summary>
    public static class SaveSystem
    {
        private const string Key = "vetanova.save.v1";

        public static bool HasSave => PlayerPrefs.HasKey(Key);

        public static void Save(GameState state)
        {
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(state));
            PlayerPrefs.Save();
        }

        public static GameState Load()
        {
            if (!HasSave) return null;
            try
            {
                var s = JsonUtility.FromJson<GameState>(PlayerPrefs.GetString(Key));
                return s != null && s.Ledger != null ? s : null;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Could not read the save, starting fresh: " + e.Message);
                return null;
            }
        }

        public static void Delete()
        {
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
        }
    }
}
