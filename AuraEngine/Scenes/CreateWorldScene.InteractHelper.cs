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
                DynamicSongFactory _introMusicFactory = new(Musics.MusicHeavenAwaits);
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
            Task g = Task.Run(() => 
            {
                var srcConfig = ((ICreateWorldSceneData)sender.SceneData).CreateConfig;
                
                string inputName = srcConfig.WorldName;
                if (inputName.IsNullOrEmpty()) inputName = "world_";
                // check is srcConfig.WorldName + time span can be use as file name. if not, use world + time span as directoryName
                string directoryName = 
                    inputName.Replace(' ', '_').Replace(Path.PathSeparator, '_') + 
                    DateTime.Now.ToString("yyyyMMdd_HHmmss");
                try
                {
                    Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directoryName));
                }
                catch {
                    directoryName = "world_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
                    Directory.CreateDirectory(Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory, directoryName));
                }

                world = new(new WorldSettings(directoryName)
                { 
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
