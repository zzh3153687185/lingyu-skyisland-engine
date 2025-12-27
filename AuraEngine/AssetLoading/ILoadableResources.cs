using Microsoft.Xna.Framework.Content;

namespace AuraEngine.AssetLoading;

public interface ILoadableResources
{
    public void Load(ContentManager content, string relativePath);
}