using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [DIP / Storage Contract] Cho phép tiêm JsonSaveStorage thực tế hoặc InMemorySaveStorage (Stub/Fake) khi Unit Test.
    /// </summary>
    public interface ISaveStorage
    {
        string SaveFilePath { get; }
        bool HasSavedMatch();
        void SaveGame(SaveGameData data);
        SaveGameData LoadGame();
        bool HasSavedLeague();
        void SaveLeague(LeagueSaveData data);
        LeagueSaveData LoadLeague();
        void ClearSavedLeague();
        HighScoreDatabase LoadHighScores();
        void RecordMatchResult(HighScoreEntry entry);
        void SaveAudioConfig(AudioConfigData cfg);
        AudioConfigData LoadAudioConfig();
    }
}
