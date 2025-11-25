using AuraEngine.Framework.Audio;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.SimpleControls;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using System;
using System.IO;
using System.Threading.Tasks;
using AuraEngine.Framework;
using AuraEngine.Scenes.Worlds;

namespace AuraEngine.Scenes;

public partial class CreateWorldScene
{
    private static class InteractHelper
    {
        private class BackgroundMusicProvider : IBackgroundMusicData
        {
            public required DynamicSong BackgroundMusic { get; set; }
        }
        public static void ReturnToMenu(IGameObject sender, IControlEventArgs<EmptyControlData> args)
        {
            DynamicSong ins = null!;
            var em = sender.SceneData.EasingManager;
            Task g = Task.Run(() =>
            {
                DynamicSongFactory _introMusicFactory = new(Path.Combine("Content", "Musics", "heaven_awaits.ogg"));
                ins = _introMusicFactory.CreateInstance();
                ins.SetPosition(41180f);
                ins.Volume = 0.0f;
                ins.Play();
            });

            em.Create(30f, 1.0f, 0.0f).Run(s => GameStates.Global.GameSettings.MasterAlpha = s).RunAfterDestroyed((_, _) =>
            {
                sender.RunWhen(_ => g.IsCompleted, () =>
                {
                    ins.SetPosition(41740f);
                    em.Create(20f, 0.0f, 1.0f)
                      .Run(s => ins.Volume = s)
                      .RunAfterDestroyed((_, _) =>
                           GameStates.ChangeScene(
                               new UIScene(new BackgroundMusicProvider() { BackgroundMusic = ins }
                           )));
                });
            });
        }

        public static void CreateWorldConfirm(IGameObject sender, IControlEventArgs<EmptyControlData> args)
        {
            var em = sender.SceneData.EasingManager;
            World? world = null!;
            Task g = Task.Run(() => {
                var srcConfig = ((ICreateWorldSceneData)sender.SceneData).CreateConfig;
                string directoryName;
                // check is srcConfig.WorldName can be use as file name. if not, use time span as directoryName
                try
                {
                    Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, srcConfig.WorldName));
                    directoryName = srcConfig.WorldName;
                }
                catch {
                    directoryName = "world_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directoryName));
                }

                world = new(new WorldSettings()
                {
                    DirectoryName = directoryName,
                    DisplayName = srcConfig.WorldName,
                    Difficulty = srcConfig.Difficulty,
                    Seeds = new WorldSeed() { ChunkSeed = srcConfig.Seed }
                });
            });
            em.Create(30f, 1.0f, 0.0f).Run(s => GameStates.Global.GameSettings.MasterAlpha = s).RunAfterDestroyed((_, _) =>
            {
                sender.RunWhen(_ => g.IsCompleted, () => {
                    GameStates.ChangeScene(new WorldScene(world));
                });
            });
        }
    }
}
