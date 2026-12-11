using UnityEngine;
using System.IO;

namespace Frauma.Sinek {
    public static class SaveManager {

        private static string SavePath => Path.Combine(Application.persistentDataPath, "settings.json");

        public static void SaveGameSettings(GameSettingsData data) {
            var s = JsonUtility.ToJson(data);
            File.WriteAllText(SavePath, s);
            Debug.Log("Saved game to: " + SavePath);
        }

        public static GameSettingsData LoadGameSettings() {
            if (!File.Exists(SavePath)) return null;

            var json = File.ReadAllText(SavePath);
            Debug.Log("Loaded game from: " + SavePath);
            return JsonUtility.FromJson<GameSettingsData>(json);
        }
    }
}