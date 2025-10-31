namespace AuraEngine.Framework.Audio
{
    public interface IWavData
    {
        int BitDepth { get; }
        float BytesOverMilliseconds { get; }
        int Channels { get; }
        int ChunkId { get; }
        int DataID { get; }
        int DataSize { get; }
        float Duration { get; }
        int FileSize { get; }
        int FmtAvgBps { get; }
        int FmtBlockAlign { get; }
        int FmtCode { get; }
        int FmtExtraSize { get; }
        int FmtId { get; }
        int FmtSize { get; }
        int RiffType { get; }
        int SampleRate { get; }
    }
}