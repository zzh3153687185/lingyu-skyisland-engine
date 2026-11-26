using AuraEngine.Framework;
using AuraEngine.Framework.Objects;
using AuraEngine.Framework.Render;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;

namespace AuraEngine.Test;

[TestClass, TestCategory("CI")]
public sealed class SceneSurfaceLifetimeTests
{
    private sealed class TrackingSurface : Surface
    {
        public int Releases { get; private set; }
        public override void BeginDraw(IFrameEventArgs args) { }
        public override void EndDraw() { RenderTarget = null!; } // no real graphics target in this ownership test
        internal override void ReleaseOwnedTargets() { Releases++; base.ReleaseOwnedTargets(); }
    }

    private sealed class Drawable : GameEntity<ISceneData>
    {
        public override void Draw(IFrameEventArgs args) { }
        public override void Update(IFrameEventArgs args) { }
    }

    private sealed class DrawArgs : ISurfaceDrawArgs
    {
        public required IEnumerable<IDrawableObject> DrawableObjects { get; init; }
        public float TimeElapsed => 0;
        public float SceneTime => 0;
    }

    [TestMethod]
    public void ReleasesRegisteredAndDynamicallyDrawnSurfacesWithoutDoubleRelease()
    {
        var manager = new SurfaceManager();
        var registered = new TrackingSurface { Name = "registered" };
        var drawn = new TrackingSurface { Name = "drawn" };
        var unused = new TrackingSurface { Name = "unused" };
        manager.Add(registered);
        manager.Add(unused);
        manager.DrawAll(new DrawArgs
        {
            DrawableObjects = [new Drawable { Surface = registered }, new Drawable { Surface = drawn }]
        });

        manager.ReleaseOwnedTargets();

        Assert.AreEqual(1, registered.Releases);
        Assert.AreEqual(1, drawn.Releases);
        Assert.AreEqual(1, unused.Releases);
    }
}
