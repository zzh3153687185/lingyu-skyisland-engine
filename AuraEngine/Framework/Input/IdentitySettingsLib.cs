using Microsoft.Xna.Framework.Input;
using System.Collections.Generic;

namespace AuraEngine.Framework.Input;

public static class IdentitySettingsLib
{
    public const int IDENTITY_LENGTH = 64;
    private static readonly KeyIdentitySolution[] _map = new KeyIdentitySolution[IDENTITY_LENGTH];

    private static KeyIdentitySolution GenIdentity(KeyIdentitySolution identitySolution)
    {
        _map[(int)identitySolution.Identity] = identitySolution;
        return identitySolution;
    }

    public static bool IsIdentityValid(KeyIdentity identity)
    {
        return _map[(int)identity] != null;
    }
    public static KeyIdentitySolution GetIdentityValue(KeyIdentity identity)
    {
        return _map[(int)identity];
    }

    public static KeyIdentitySolution Cancel { get; private set; } = GenIdentity(new(KeyIdentity.Cancel, Keys.X, Keys.LeftShift));
    public static KeyIdentitySolution Alternate { get; private set; } = GenIdentity(new(KeyIdentity.Alternate, Keys.Space));
    public static KeyIdentitySolution Confirm { get; private set; } = GenIdentity(new(KeyIdentity.Confirm, Keys.Enter, Keys.Z));

    public static KeyIdentitySolution Right { get; private set; } = GenIdentity(new(KeyIdentity.Right, Keys.Right));
    public static KeyIdentitySolution Down { get; private set; } = GenIdentity(new(KeyIdentity.Down, Keys.Down));
    public static KeyIdentitySolution Left { get; private set; } = GenIdentity(new(KeyIdentity.Left, Keys.Left));
    public static KeyIdentitySolution Up { get; private set; } = GenIdentity(new(KeyIdentity.Up, Keys.Up));

}