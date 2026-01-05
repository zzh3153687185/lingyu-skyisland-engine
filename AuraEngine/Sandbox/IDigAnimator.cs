namespace AuraEngine.Sandbox;

public interface IDigAnimator : IEntityData
{
    DigActionResult DigAt(vec2 loc); 
}
