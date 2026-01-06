using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Utilities;
using System;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public abstract class EscapePage : UICollection
    { 
        public bool DrawWhenNotActive { get; set; } = false;

        public void MoveNext(EscapePage next, IFrameEventArgs args)
        {
            this.SceneData.EscapeMenuController.IntoNextPage(next, args);
        }

        /// <summary>
        /// You should manually call this method when
        /// you wish to back to last page.<br/>
        /// If you wish to back after an animation, 
        /// you should run the animation
        /// and call instance destroy after the animation is finished in this method.<br/>
        /// The previous page will be shown after this object is destroyed.
        /// </summary>
        /// <param name="args"></param>
        public abstract void MoveBack(IFrameEventArgs args);

        /// <summary>
        /// This method will be automatically called when <br/>
        /// this page becomes the active page.<br/>
        /// </summary>
        /// <param name="args"></param>
        public abstract void Activate(IEscapePageActivateArgs args);

        public virtual void OnResolutionChange(vec2 resolution)
        {
        }
    }
}
