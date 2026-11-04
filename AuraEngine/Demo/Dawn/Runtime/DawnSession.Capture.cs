using AuraEngine.Development;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.IO;

namespace AuraEngine.Demo.Dawn.Runtime;

public sealed partial class DawnSession
{
    public void CaptureIfRequested(RenderTarget2D renderedFrame)
    {
        if(!_captureRequested)return;_captureRequested=false;
        string directory=DevelopmentRuntime.SessionDirectory is string session?Path.Combine(session,"captures"):Path.Combine("Screenshots");
        try
        {
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,"dawn-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff")+".png");
            using FileStream output=new(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);
            renderedFrame.SaveAsPng(output,renderedFrame.Width,renderedFrame.Height);
            Toast(DawnText.Get("ScreenshotSaved"));DevelopmentRuntime.Log("dawn.capture",Path.GetFullPath(path));
        }
        catch(Exception exception) when(exception is IOException or UnauthorizedAccessException)
        {DevelopmentRuntime.ReportException(exception,"dawn.capture");Toast(DawnText.Get("ScreenshotFailed"));}
    }
}
