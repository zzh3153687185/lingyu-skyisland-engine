using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using System;
using System.Reflection;

namespace AuraEngine.Framework.Audio
{
    public class DynamicSong : IDynamicSong, IDisposable
    {
        ~DynamicSong() { 
            this.Dispose();
        }
        // Properties

        // Public

        public float Volume
        {
            get => this.dynamicSound.Volume;
            set => this.dynamicSound.Volume = Math.Min(Math.Max(0, value), 1);
        }

        private float _pitch;

        public float Pitch
        {
            get => this._pitch;
            set => this._pitch = Math.Min(Math.Max(-1, value), 1);
        }

        // Private

        private readonly float _originalVolume;
        private DynamicSoundEffectInstance dynamicSound;
        private readonly byte[] _byteArray;
        private int _position;
        private readonly int _count;
        private bool _disposed = false;
        private readonly int _loopLengthBytes;
        private readonly int _loopEndBytes;
        private readonly float _bytesOverMilliseconds;
        private readonly float _samplerRate;

        // Methods

        // Public

        public DynamicSong(DynamicSoundEffectInstance dynamicSound, byte[] byteArray, int count, int loopLengthBytes, int loopEndBytes, float bytesOverMilliseconds, float samplerRate)
        {
            this.dynamicSound = dynamicSound;
            this._byteArray = byteArray;
            this._count = count;
            this._loopLengthBytes = loopLengthBytes;
            this._samplerRate = samplerRate;
            this._loopEndBytes = loopEndBytes;
            this._bytesOverMilliseconds = bytesOverMilliseconds;

            this.dynamicSound.BufferNeeded += new EventHandler<EventArgs>(this.UpdateBuffer);
        }

        public DynamicSong(DynamicSong ins) : this(ins.dynamicSound, ins._byteArray, ins._count, ins._loopLengthBytes, ins._loopEndBytes, ins._bytesOverMilliseconds, ins._samplerRate)
        {

        }

        public SongBufferBytes BufferBytes => new(this._byteArray, this._count, this._bytesOverMilliseconds);

        public SoundState State => this.dynamicSound.IsDisposed ? SoundState.Stopped : this.dynamicSound.State;

        public void ClearBuffer()
        {
            int cnt = this.dynamicSound.PendingBufferCount;
            this.dynamicSound.Stop();
            int a_count = (this._count >> (BIT_OFFS << 1)) << (BIT_OFFS << 1);
            this._position -= cnt * (a_count >> BIT_OFFS);
            Type type = this.dynamicSound.GetType();
            var field = type.GetField("_sampleRate", BindingFlags.NonPublic | BindingFlags.Instance);
            field!.SetValue(this.dynamicSound, (int)(this.Speed * this._samplerRate));
            float adjust = 0f; // MathF.Log2(this.Speed);
            this.dynamicSound.Pitch = MathHelper.Clamp(this._pitch - adjust, -1f, 1f);
            this.dynamicSound.Play();
        }

        public void Play()
        {
            if (this.dynamicSound.State == SoundState.Paused)
            {
                this.dynamicSound.Resume();
                return;
            }
            this.dynamicSound.Pitch = 0;
            this.dynamicSound.Play();
            Type type = this.dynamicSound.GetType();
            var field = type.GetField("_sampleRate", BindingFlags.NonPublic | BindingFlags.Instance);
            field!.SetValue(this.dynamicSound, (int)(MathF.Min(this.Speed * this._samplerRate, int.MaxValue >> 1)));
        }

        public void Pause()
        {
            this.dynamicSound?.Pause();
        }

        public void Stop()
        {
            if (!this.dynamicSound.IsDisposed)
            {
                this.dynamicSound?.Stop();
            }
            this._position = 0;
        }

        public void SetPosition(float milliseconds)
        {
            this._position = (int)Math.Floor(milliseconds * 1.0 * this._bytesOverMilliseconds);
            while (this._position % 8 != 0) this._position -= 1;
            this.dynamicSound.Stop();
            this.dynamicSound.Play();

            int cnt = (this._count >> (BIT_OFFS << 1)) << (BIT_OFFS << 1);
            for (int i = 0; i < 8; i++)
            {
                if (this._position + cnt >= this._byteArray.Length) break;
                this.dynamicSound.SubmitBuffer(this._byteArray, this._position, cnt >> BIT_OFFS);
                this._position += (cnt >> BIT_OFFS);
            }
        }
        private const int BIT_OFFS = 3;
        /// <summary>
        /// Total milliseconds elapsed in this song.
        /// </summary>
        public float GetPosition()
        {
            int a_count = (this._count >> (BIT_OFFS << 1)) << (BIT_OFFS << 1);
            return (this._position - this.dynamicSound.PendingBufferCount * (a_count >> BIT_OFFS)) / this._bytesOverMilliseconds;
        }

        // Private

        private void UpdateBuffer(object? sender, EventArgs e)
        {
            int a_count = (this._count >> (BIT_OFFS << 1)) << (BIT_OFFS << 1);
            for (int i = 0; i < (1 << BIT_OFFS); i++)
            {
                if (this._position + (a_count >> BIT_OFFS) >= this._byteArray.Length) return; 
                var (src, pos, len) = this.GenerateBuffer(this._byteArray, this._position, a_count >> BIT_OFFS);
                this.dynamicSound.SubmitBuffer(src, pos, len);
                this._position += len;
            }

            if ((this._loopEndBytes > 0) && (this._loopLengthBytes > 0) && (this._position + a_count >= this._loopEndBytes))
            {
                this._position -= this._loopLengthBytes;
            }
        }
          
        private (byte[] src, int pos, int len) GenerateBuffer(byte[] byteArray, int position, int length)
        {
            return (byteArray, position, length); 
        }

        public float Speed { get; set; } = 1.0f;

        internal void Resume()
        {
            this.dynamicSound.Resume();
        }

        public void Dispose()
        {
            GC.SuppressFinalize(this);
            this._disposed = true;
            this.dynamicSound?.Dispose();
        }

        internal void TryPushBuffer()
        {
            if (this.dynamicSound.PendingBufferCount < 32)
                this.UpdateBuffer(null, null!);
        }

        public bool Disposed => this._disposed;

        public float Length => this._byteArray.Length / this._bytesOverMilliseconds * 1e-3f;
    }
}