using System;
using System.IO;
using UnityEngine;
using DiscoFootball.Core.Contracts;
using DiscoFootball.Core.Domain;

namespace DiscoFootball.Infrastructure
{
    public class JsonSaveStorage : ISaveStorage
    {
        private readonly string _savePath;
        private readonly string _leaguePath;
        private readonly string _highScorePath;
        private readonly string _audioConfigPath;

        public JsonSaveStorage(string customDirectory = null)
        {
            string baseDir = string.IsNullOrWhiteSpace(customDirectory)
                ? Application.persistentDataPath
                : customDirectory;

            _savePath = Path.Combine(baseDir, "savegame.json");
            _leaguePath = Path.Combine(baseDir, "league_season.json");
            _highScorePath = Path.Combine(baseDir, "highscores.json");
            _audioConfigPath = Path.Combine(baseDir, "audio_config.json");
        }

        public string SaveFilePath => _savePath;
        public bool HasSavedMatch() => File.Exists(_savePath);
        public bool HasSavedLeague() => File.Exists(_leaguePath);

        public void SaveGame(SaveGameData data)
        {
            if (data == null) throw new SaveCorruptedException("SaveGameData is null.");
            ValidateSaveData(data);
            string json = JsonUtility.ToJson(data, true);
            WriteTextAtomically(_savePath, json);
            Debug.Log($"[Save] Đã lưu an toàn (atomic .tmp) tại: {_savePath}");
        }

        public SaveGameData LoadGame()
        {
            if (!File.Exists(_savePath))
                throw new SaveCorruptedException($"File not found at {_savePath}");

            try
            {
                string json = File.ReadAllText(_savePath);
                if (string.IsNullOrWhiteSpace(json))
                    throw new SaveCorruptedException("Save file is empty.");

                SaveGameData data = JsonUtility.FromJson<SaveGameData>(json);
                ValidateSaveData(data);
                return data;
            }
            catch (GameException)
            {
                throw;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new StorageIOException(_savePath, ex.Message, ex);
            }
            catch (Exception ex)
            {
                throw new SaveCorruptedException($"JSON parse failed: {ex.Message}", ex);
            }
        }

        private static void ValidateSaveData(SaveGameData d)
        {
            if (d == null || d.formatVersion <= 0 || string.IsNullOrEmpty(d.arenaId) ||
                d.blueScore < 0 || d.redScore < 0 || d.timeRemaining < 0f || float.IsNaN(d.timeRemaining) ||
                d.blueStamina < 0f || float.IsNaN(d.ballPosX) || float.IsNaN(d.ballPosY) ||
                float.IsNaN(d.ballVelX) || float.IsNaN(d.ballVelY))
            {
                throw new SaveCorruptedException("Save data failed integrity validation.");
            }
        }

        public void SaveLeague(LeagueSaveData data)
        {
            if (data == null) throw new SaveCorruptedException("LeagueSaveData is null.");
            WriteTextAtomically(_leaguePath, JsonUtility.ToJson(data, true));
        }

        public LeagueSaveData LoadLeague()
        {
            if (!File.Exists(_leaguePath)) return null;
            try
            {
                string json = File.ReadAllText(_leaguePath);
                if (string.IsNullOrWhiteSpace(json)) return null;
                return JsonUtility.FromJson<LeagueSaveData>(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[League] Không thể đọc league_season.json: {ex.Message}");
                return null;
            }
        }

        public void ClearSavedLeague()
        {
            try
            {
                if (File.Exists(_leaguePath)) File.Delete(_leaguePath);
            }
            catch (IOException ex)
            {
                Debug.LogWarning($"[League] Không thể xóa tệp mùa giải cũ: {ex.Message}");
            }
        }

        public HighScoreDatabase LoadHighScores()
        {
            if (!File.Exists(_highScorePath)) return new HighScoreDatabase();
            try
            {
                string json = File.ReadAllText(_highScorePath);
                return JsonUtility.FromJson<HighScoreDatabase>(json) ?? new HighScoreDatabase();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[HighScore] File hỏng, tạo mới: {ex.Message}");
                return new HighScoreDatabase();
            }
        }

        public void RecordMatchResult(HighScoreEntry entry)
        {
            if (entry == null) return;
            HighScoreDatabase db = LoadHighScores();
            db.totalMatches++;
            if (entry.isVictory) db.totalWins++;
            else if (entry.isDraw) db.totalDraws++;
            db.totalGoalsScored += entry.blueScore;
            db.records.Insert(0, entry);
            if (db.records.Count > 10) db.records.RemoveRange(10, db.records.Count - 10);

            WriteTextAtomically(_highScorePath, JsonUtility.ToJson(db, true));
        }

        public void SaveAudioConfig(AudioConfigData cfg)
        {
            if (cfg == null) return;
            WriteTextAtomically(_audioConfigPath, JsonUtility.ToJson(cfg, true));
        }

        public AudioConfigData LoadAudioConfig()
        {
            if (!File.Exists(_audioConfigPath)) return new AudioConfigData();
            try
            {
                return JsonUtility.FromJson<AudioConfigData>(File.ReadAllText(_audioConfigPath)) ?? new AudioConfigData();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AudioConfig] Lỗi đọc config âm thanh: {ex.Message}");
                return new AudioConfigData();
            }
        }

        /// <summary>
        /// Ghi tệp nguyên tử qua tệp tạm (.tmp) rồi đổi tên/thay thế, bảo vệ dữ liệu không bao giờ bị cụt nửa chừng nếu mất điện/crash.
        /// </summary>
        private static void WriteTextAtomically(string targetPath, string content)
        {
            string tempPath = targetPath + ".tmp";
            try
            {
                string dir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(tempPath, content);
                if (File.Exists(targetPath))
                {
                    File.Replace(tempPath, targetPath, null);
                }
                else
                {
                    File.Move(tempPath, targetPath);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                throw new StorageIOException(targetPath, ex.Message, ex);
            }
            finally
            {
                try
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                }
                catch (IOException)
                {
                    // Bỏ qua tệp tạm nếu OS đã dọn sau File.Replace
                }
            }
        }
    }
}
