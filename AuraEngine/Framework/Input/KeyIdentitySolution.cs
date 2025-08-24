using Microsoft.Xna.Framework.Input;

namespace AuraEngine.Framework.Input;

public class KeyIdentitySolution(KeyIdentity identity, params Keys[] defaultKeys)
{
    public KeyIdentity Identity { get; init; } = identity;

    public Keys[] DefaultKeys { internal get; init; } = defaultKeys;
    public Keys[] Relatives { get; private set; } = defaultKeys;

    public void SetKeys(params Keys[] keys)
    {
        this.Relatives = keys;
    }
    public void ResetToDefault()
    {
        this.Relatives = this.DefaultKeys;
    }
}