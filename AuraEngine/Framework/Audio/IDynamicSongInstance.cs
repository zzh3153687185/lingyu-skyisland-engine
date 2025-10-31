using Microsoft.Xna.Framework.Audio;

namespace AuraEngine.Framework.Audio
{
    public interface IDynamicSong
    {
        SongBufferBytes BufferBytes { get; }
        bool Disposed { get; }
        float Pitch { get; set; }
        SoundState State { get; }
        float Volume { get; set; }

        void Dispose();
        float GetPosition();
        float Length { get; }
        void Pause();
        void Play();
        void SetPosition(float milliseconds);
        void Stop();
    }
}