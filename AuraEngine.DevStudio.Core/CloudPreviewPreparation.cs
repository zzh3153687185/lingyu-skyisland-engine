using AuraEngine.Development;

namespace AuraEngine.DevStudio.Core;

public sealed class CloudPreviewPreparationException(Exception inner)
    : Exception("云海预览素材准备失败，本次未发送预览。请检查图片是否为有效 PNG、文件不超过 8 MB、尺寸不超过 4096 像素且总像素不超过 4194304；同时检查素材和会话目录是否可读写。技术详情见下方。", inner);

public static class CloudPreviewPreparation
{
    public static string Stage(string source, string session, string id)
    {
        try { return CloudPreviewFile.Stage(source, session, id); }
        catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            throw new CloudPreviewPreparationException(error);
        }
    }
}
