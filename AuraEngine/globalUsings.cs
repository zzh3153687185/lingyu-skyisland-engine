/*
 *  ████████╗   ███╗   ███╗ █████╗ ███████╗
 *  ╚══██╔══╝   ████╗ ████║██╔══██╗██╔════╝
 *     ██║█████╗██╔████╔██║███████║███████╗
 *     ██║╚════╝██║╚██╔╝██║██╔══██║╚════██║
 *     ██║      ██║ ╚═╝ ██║██║  ██║███████║
 *     ╚═╝      ╚═╝     ╚═╝╚═╝  ╚═╝╚══════╝
 */

#pragma warning disable CS8981 // 该类型名称仅包含小写 ascii 字符。此类名称可能会成为该语言的保留值。
global using col = Microsoft.Xna.Framework.Color;
global using rect = AuraEngine.Framework.RectangleF;
global using recti = AuraEngine.Framework.RectangleI;
#pragma warning restore CS8981 // 该类型名称仅包含小写 ascii 字符。此类名称可能会成为该语言的保留值。

global using vec2 = Microsoft.Xna.Framework.Vector2;
global using vec3 = Microsoft.Xna.Framework.Vector3;
global using vec4 = Microsoft.Xna.Framework.Vector4;
global using vec2i = Microsoft.Xna.Framework.Point;
global using vec2e = AuraEngine.Framework.Animation.Vector2EasingAdapter;
global using vec3e = AuraEngine.Framework.Animation.Vector3EasingAdapter;
global using static AuraEngine.Utilities.MathUtil;
global using static AuraEngine.AssetLoading.SharedAssets;
global using AuraEngine.Framework.Animation;
global using IDType = ushort;
global using SeedType = ulong;