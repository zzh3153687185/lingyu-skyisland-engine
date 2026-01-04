using System;

namespace AuraEngine.Sandbox;

[Flags]
public enum CellLinkStatus : byte
{
    None = 0,
    ConnectedUp = 1 << 0,
    ConnectedRight = 1 << 1,
    ConnectedDown = 1 << 2,
    ConnectedLeft = 1 << 3,
}
