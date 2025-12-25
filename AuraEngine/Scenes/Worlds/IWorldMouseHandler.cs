using AuraEngine.Framework;
using AuraEngine.Sandbox;

namespace AuraEngine.Scenes.Worlds;

public interface IWorldMouseHandler
{
    vec2 WorldPosition { get; }
    WorldScene.WorldMouseState MouseState { get; } 
    InteractValidityState LeftClickValidity { get; }
}