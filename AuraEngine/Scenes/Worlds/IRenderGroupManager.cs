using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private interface IRenderGroupManager
    {
        int StepCount { get; }

        bool BeginStep(int stepId);
        IBlockGroupDrawer Create(IReadonlyBlockChunk[] chk3x3Grid, vec2i groupLocalCoord);
    }
}
