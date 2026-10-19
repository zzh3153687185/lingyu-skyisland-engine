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
