namespace Descent.Orchestration
{
    public interface IPlaybackController
    {
        bool IsLoaded { get; }
        SimulationPlaybackState PlaybackState { get; }
        double Speed { get; }
        double TimeSeconds { get; }
        double DurationSeconds { get; }
        void Play();
        void Pause();
        void Restart();
        void SetSpeed(double speed);
    }
}
