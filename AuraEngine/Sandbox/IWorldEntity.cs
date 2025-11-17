using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Sandbox;

public interface IWorldEntity
{
    vec2 Location { get; }
    float Rotation { get; }
}
