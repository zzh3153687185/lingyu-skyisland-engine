namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private interface IVisibleAreaProvider {
        recti VisibleArea();
    }
}
