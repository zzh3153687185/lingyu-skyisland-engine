namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IOfflineRenderQueue
    {
        void InsertTask(OfflineRenderTask task); 
    }
}