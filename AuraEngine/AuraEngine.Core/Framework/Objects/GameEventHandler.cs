using System;

namespace AuraEngine.Framework.Objects
{
    public delegate void GameEventHandler<T>(IGameObject obj, T args); 
}