namespace AuraEngine.Sandbox;

public struct BlockConfig
{
    public readonly int Width, Height;
    public readonly bool IsDecorate;
    public BlockConfig()
    {
        IsDecorate = false;
        Width = 1; Height = 1;
    }
}
