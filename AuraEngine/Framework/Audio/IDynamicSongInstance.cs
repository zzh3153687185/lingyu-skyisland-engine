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
        float GetPositionMs();
        float LengthSec { get; }
        void Pause();
        void Play();
        void SetPositionMs(float milliseconds);
        void Stop();
    }
}