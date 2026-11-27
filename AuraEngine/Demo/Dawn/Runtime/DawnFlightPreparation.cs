namespace AuraEngine.Demo.Dawn.Runtime;

/// <summary>One confirmation's ordinary mouse steering intent; never saved as gameplay state.</summary>
internal enum DawnFlightLane { Left=-3, Center=0, Right=3 }

internal sealed class DawnFlightPreparation
{
    public DawnFlightLane? Choice { get; private set; }
    public void Open() => Choice=null;
    public void Select(DawnFlightLane lane)
    {
        if(lane is not DawnFlightLane.Left and not DawnFlightLane.Center and not DawnFlightLane.Right)
            throw new System.ArgumentOutOfRangeException(nameof(lane));
        Choice=lane;
    }
    // Called only after the original energy reservation succeeds.
    public double? Consume()
    {
        double? target=Choice is { } lane?(double)lane:null;
        Choice=null;
        return target;
    }
}
