using AuraEngine.Framework;
using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using Microsoft.Xna.Framework.Audio;
using System.Threading.Tasks;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private class AmbientMusicPlayer : GameObject<IWorldSceneData>
    {
        private DynamicSong? song;
        private enum PlayState
        {
            None = 0,
            Loading = 1,
            WaitToPlay = 2,
            Playing = 3,
            Error = 4
        }
        private PlayState _state = PlayState.None;
        private Task? _loadingTask;

        public override void Initialize(ISceneData data)
        {
            base.Initialize(data);
            this.Destroy += this.AmbientMusicPlayer_Destroy;
        }

        private void AmbientMusicPlayer_Destroy(IGameObject obj, IDestroyEventArgs args)
        {
            if(song is not null)
            {
                song.Stop();
                song.Dispose();
            }
        }

        public override void Update(IFrameEventArgs args)
        {
            // Dawn owns its small original ambience and its focus/pause lifecycle.
            // Keep the upstream overworld soundtrack for every other world.
            if (this.SceneData.World.Settings.DemoId == "dawn") return;
            if (this._state == PlayState.None)
            {
                this._state = PlayState.Loading;
                this._loadingTask = Task.Run(async () =>
                {
                    await Task.Delay(1);
                    DynamicSongFactory fac = new(Musics.AmbientOverworldRebirth);
                    this.song = fac.CreateInstance();
                });
            }
            else if (this._state == PlayState.Loading)
            {
                if (this._loadingTask is null)
                {
                    this._state = PlayState.Error;
                }
                else if (this._loadingTask.IsCompleted)
                {
                    if (this.song is null)
                    {
                        this._state = PlayState.Error;
                    }
                    else
                    {
                        this.song.Play();
                        if (this.song.State == SoundState.Playing)
                            this._state = PlayState.Playing;
                    }
                }
            }
            else if (this._state == PlayState.Playing)
            {
                // TO DO
                if(this.song is null)
                {
                    this._state = PlayState.Error;
                }
                else
                {
                    if(this.song.State == SoundState.Stopped || this.song.GetPositionMs() > this.song.LengthMs)
                    {
                        song.SetPositionMs(0f);
                        song.Play();
                    }
                }
            }
            else
            {
                ;
            }
        }
    }
}
