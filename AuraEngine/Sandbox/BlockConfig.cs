namespace AuraEngine.Sandbox;

public readonly struct BlockConfig
{
    public int Width { get; init; }
    public int Height { get; init; }
    public bool IsTerrain { get; init; }
    public bool IsFluid { get; init; }
    public BlockConfig()
    {
        this.IsTerrain = false;
        this.IsFluid = false;
        this.Width = 1; this.Height = 1;
    } 
}
