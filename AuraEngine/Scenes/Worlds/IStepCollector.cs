namespace AuraEngine.Scenes.Worlds;

public interface IGroupStepCollector
{
    public void Collect(int orderBucket, IRenderGroupStep step);
}
