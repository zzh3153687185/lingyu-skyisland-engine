using AuraEngine;
using AuraEngine.Development;
using System;
using System.Text;

#nullable enable
DevelopmentRuntime? runtime = null;
try
{
    // The workbench and redirected run logs use the same explicit encoding on Chinese Windows.
    Console.OutputEncoding = new UTF8Encoding(false);
    // Content modules register their player entry and developer nodes before Start.
    AuraEngine.Demo.Dawn.Runtime.DawnModule.Register();
    runtime = DevelopmentRuntime.Start(args);
    using AuraEngineGame game = new();
    game.Run();
    runtime.Complete();
    // The final Dawn scene still owns graphics and audio objects after the save has completed.
    // Release them on the game thread before the MonoGame graphics context is destroyed.
    if (AuraEngine.Demo.Dawn.Runtime.DawnModule.Current is { Initialized: true } dawn &&
        ReferenceEquals(dawn.SceneData, AuraEngine.Framework.GameStates.CurrentScene.Data))
        AuraEngine.Framework.GameStates.CurrentScene.Leave();
    return 0;
}
catch (Exception exception)
{
    runtime?.Fail(exception);
    Console.Error.WriteLine(exception.ToString());
    return 1;
}
finally
{
    runtime?.Dispose();
}
