using AuraEngine.Framework.Physics;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    public interface IWorldBlockDrawer
    {
        IAtlasManager BlockAtlasManager { get; }

        GroupRenderStepManager GetStepManager<TStep>() where TStep : IRenderGroupStep;

        public void AcceptMomentum(MomentumDistribution momentum);
    }
}
