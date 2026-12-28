using DiscoFootball.Core.Domain;

namespace DiscoFootball.Core.Contracts
{
    /// <summary>
    /// [Audio Contract - DIP] Tách biệt hoàn toàn AudioManager khỏi gọi Singleton toàn cục.
    /// </summary>
    public interface IAudioService
    {
        AudioConfigData Config { get; }
        void StartBgmIfReady();
        void SetBgmVolume(float value);
        void SetSfxVolume(float value);
        void ToggleMute();
        void PlayKick();
        void PlayPass();
        void PlaySkill();
        void PlayGoalWhistle();
        void PlayUiClick();
        void PlayCollision();
        void PlayPostClang();
        void PlayBumperBounce();
        void PlayCrowdCheer();
        void PlayKickoffWhistle();
        void PlayCountdownBeep();
        void PlayVictoryFanfare();
        void PlayDefeatTone();
        void PlayLanNotify();
    }
}
