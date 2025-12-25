namespace AuraEngine.Sandbox;

public interface IDigAnimator : IEntityData
{
    /// <summary>
    /// Try to make current entity to dig at the position. 
    /// </summary>
    /// <param name="loc"></param>
    /// <returns>Whether this entity actually behave the dig.</returns>
    bool DigAt(vec2i loc);

    float CalcDigIntensity();
}