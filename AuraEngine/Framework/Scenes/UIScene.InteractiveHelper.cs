using AuraEngine.Utilities;
using System;
using System.Runtime.CompilerServices;
using static System.Net.WebRequestMethods;

namespace AuraEngine.Framework.Scenes
{
    public sealed partial class UIScene
    {
        private static class InteractiveHelper
        {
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
        }
    }
}