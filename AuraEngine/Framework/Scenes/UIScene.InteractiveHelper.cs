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