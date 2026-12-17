using System;
using System.IO;
using UnityEngine;

namespace Chastota885
{
    /// <summary>Записывает снимок прогресса и хранит резервную копию.</summary>
    public static class SaveSystem
    {
        private static string SavePath => Path.Combine(Application.persistentDataPath, "chastota885_story2.json");
        public static bool HasSave => File.Exists(SavePath) || File.Exists(SavePath + ".bak");

        /// <summary>Подменяет файл после завершения записи во временный файл.</summary>
        /// <param name="state">Состояние прохождения.</param>
        public static bool Save(GameState state)
        {
            try
            {
                string temporary = SavePath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(state.ToSaveData(), true));
                if (File.Exists(SavePath))
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        try
                        {
                            File.Copy(SavePath, SavePath + ".bak", true);
                            File.Replace(temporary, SavePath, null);
                            break;
                        }
                        catch (IOException) when (attempt < 3 && File.Exists(temporary))
                        {
                            System.Threading.Thread.Sleep(15 * (attempt + 1));
                        }
                    }
                }
                else File.Move(temporary, SavePath);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning(exception.Message);
                return false;
            }
        }

        /// <summary>Загружает основную либо резервную копию.</summary>
        /// <param name="state">Получатель данных.</param>
        public static bool TryLoad(GameState state)
        {
            foreach (string path in new[] { SavePath, SavePath + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(path));
                    if (data == null || data.currentDay < 1 || data.currentDay > GameManager.LastDay ||
                        data.activeFlags == null || data.completedSignalIds == null) continue;
                    state.LoadFrom(data);
                    return true;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning(exception.Message);
                }
            }
            return false;
        }
    }
}
