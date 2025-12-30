using System;
using System.Runtime.Serialization;

namespace AuraEngine.Scenes.Worlds;

public static class StepLayerConstUtil
{
    extension(GroupRenderStepLayer layer)
    { 
        public float Depth
        {
            get
            { 
                int g = (int)layer;
                if (g != (g & -g)) throw new InvalidOperationException("Your inputs include multiple layers. Only one layer can be used as method input.");

                for (int k = 0; k <= 6; k++)
                {
                    if (((g >> k) & 1) != 0)
                    {
                        return (6.5f - k) / 7.0f;
                    }
                }
                return -1.0f;
            }
        }
    } 
}