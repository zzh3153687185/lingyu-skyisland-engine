using AuraEngine.Profile;
using AuraEngine.Sandbox;
using AuraEngine.Utilities;
using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using static System.Net.WebRequestMethods;

namespace AuraEngine.Framework.Scenes
{
    public sealed partial class UIScene
    {
        private static class InteractHelper
        {
            public static void Continue(UISceneData data)
            {
                World? w = null!;
                Task g = Task.Run(() => {
                    string path = GlobalProfile.Instance.LastPlayedWorld 
                        ?? throw new InvalidOperationException("Cannot continue before play first game");
                    w = new World(path);
                });
                data.IntoWorldEffect.ApplyEffect();

                data.EasingManager.Create(30, 1.0f, 0.0f)
                    .Run(s => data.BackgroundMusic.Volume = s)
                    .RunAfterDestroyed((obj, args) => {
                        data.BackgroundMusic.Stop();
                        data.BackgroundMusic.Dispose();
                    });

                Sounds.UIMenuTextClick.Play();
                data.IntoWorldEffect.RunAfter(50, () => {
                    Sounds.UIMenuIntoWorld.Play();
                });

                data.IntoWorldEffect.RunAfter(250, () => {
                    data.IntoWorldEffect.RunWhen(s => w != null, () => {
                        GameStates.ChangeScene(new WorldScene(w));
                    });
                });
            }
            public static void NewWorld(UISceneData data)
            {
                data.IntoWorldEffect.ApplyEffect();
                 
                data.EasingManager.Create(30, 1.0f, 0.0f)
                    .Run(s => data.BackgroundMusic.Volume = s)
                    .RunAfterDestroyed((obj, args) => {
                        data.BackgroundMusic.Stop();
                        data.BackgroundMusic.Dispose();
                    });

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
                ExternalToolUtil.OpenFolder(System.IO.Path.Combine(FileBuffer.ProfileDirectory, FileBuffer.WorldDirectory));
            }
        }
    }
}