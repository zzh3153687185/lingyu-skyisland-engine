using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public partial class WorldScene
{
    private interface IRenderGroupManager
    {
        int StepCount { get; }

        bool BeginStep(Framework.IFrameEventArgs args, int stepId);
        IBlockGroupDrawer Create(IReadonlyBlockChunk[] chk3x3Grid, vec2i groupLocalCoord);
        void EndStep(int stepId);
    }
}
