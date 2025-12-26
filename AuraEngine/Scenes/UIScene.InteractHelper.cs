using AuraEngine.Framework;
using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Scenes.Worlds;
using AuraEngine.Utilities;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using static System.Net.WebRequestMethods;

namespace AuraEngine.Scenes;

public sealed partial class UIScene
{
    private static class InteractHelper
    {
        public static void Continue(UISceneData data)
        {
            string? path = GlobalProfile.Instance.LastPlayedWorld;
            if (path.IsNullOrEmpty())
            {
                return;
            }

            World? w = null!;
            Exception? worldInitException = null;
            Task g = Task.Run(() => {
#if !DEBUG
                try
                {
#endif
                    w = new World(path);
#if !DEBUG
                }
                catch(Exception e)
                {
                    worldInitException = e;
                }
#endif
            });
            data.IntoWorldEffect.ApplyEffect();

            MusicFadeOut(data);

            Sounds.UIMenuTextClick.Play();
            data.IntoWorldEffect.RunAfter(50, () => {
                Sounds.UIMenuIntoWorld.Play();
            });

            data.IntoWorldEffect.RunAfter(200, () => {
                data.IntoWorldEffect.RunWhen(s => w != null, () => {
                    GameStates.ChangeScene(new WorldScene(w));
                });
                data.IntoWorldEffect.RunWhen(s => worldInitException != null, () => {
                    throw new NotImplementedException();
                });
            });
        }
        private static void MusicFadeOut(UISceneData data)
        { 
            data.EasingManager.Create(30, 1.0f, 0.0f)
                .Run(s => data.BackgroundMusic.Volume = s)
                .RunAfterDestroyed((obj, args) => {
                    data.BackgroundMusic.Stop();
                    data.BackgroundMusic.Dispose();
                });
        }
        public static void NewWorld(UISceneData data)
        {
            data.IntoWorldEffect.ApplyEffect();
            MusicFadeOut(data);   

            Sounds.UIMenuTextClick.Play();
            data.IntoWorldEffect.RunAfter(50, () => {
                Sounds.UIMenuIntoWorld.Play();
            });

            data.IntoWorldEffect.RunAfter(250, () => {
                GameStates.ChangeScene(new CreateWorldScene());
            });
        } 

        public static void ShowContributors()
        {
            string link = "https://github.com/Undertale-T-mas/AuraEngine";
            ExternalToolUtil.OpenBrowser(link);
        }

        internal static void SelectWorld(UISceneData sceneData)
        {
            sceneData.IntoWorldEffect.ApplyEffect();
            MusicFadeOut(sceneData);

            Sounds.UIMenuTextClick.Play();
            sceneData.IntoWorldEffect.RunAfter(50, () =>
            {
                Sounds.UIMenuIntoWorld.Play();
            });

            sceneData.IntoWorldEffect.RunAfter(250, () =>
            {
                GameStates.ChangeScene(new WorldSelectScene());
            });
        }
    }
}
