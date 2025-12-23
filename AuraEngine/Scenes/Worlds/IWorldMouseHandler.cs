using AuraEngine.Framework;

namespace AuraEngine.Scenes.Worlds;

public interface IWorldMouseHandler
{
    vec2 WorldPosition { get; }
    WorldScene.WorldMouseState MouseState { get; }
}