namespace AuraEngine.Framework.Audio
{
    public class SongBufferBytes(byte[] byteArray, int count, float bytesOverMilliseconds)
    {
        private readonly byte[] _byteArray = byteArray; 
        private readonly int _count = count;  
        private readonly float _bytesOverMilliseconds = bytesOverMilliseconds;

        public byte[] ByteArray => this._byteArray;

        public int Count => this._count; 

        public float BytesOverMilliseconds => this._bytesOverMilliseconds;
    }
}