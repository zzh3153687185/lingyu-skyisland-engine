using AuraEngine;
using AuraEngine.Development;
using System;

#nullable enable
DevelopmentRuntime? runtime = null;
try
{
    // Content modules register their player entry and developer nodes before Start.
    AuraEngine.Demo.Dawn.Runtime.DawnModule.Register();
    runtime = DevelopmentRuntime.Start(args);
    using AuraEngineGame game = new();
    game.Run();
    runtime.Complete();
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
