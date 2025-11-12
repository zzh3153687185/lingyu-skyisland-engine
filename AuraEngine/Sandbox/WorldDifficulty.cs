using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Sandbox;

[Flags]
public enum WorldDifficulty
{
    Balanced = 0,
    Explorer = 0b01,
    Challenger = 0b10,
    Insane = 0b11
}
