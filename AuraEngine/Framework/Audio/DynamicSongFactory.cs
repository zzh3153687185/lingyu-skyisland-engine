using AuraEngine.Utilities;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Content;
using NVorbis;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq; 

namespace AuraEngine.Framework.Audio
{
    public class DynamicSongFactory : IWavData
    {
        public string Name;

        private float _duration;
        private float _bytesOverMilliseconds;

        private byte[] _byteArray;
        private int _count;
        private int _loopLengthBytes;
        private int _loopEndBytes;
        private long _loopStartSamples = 0;
        private long _loopLengthSamples = 0;
        private long _loopEndSamples = 0;

        private int _chunkId;
        private int _fileSize;
        private int _riffType;
        private int _fmtId;
        private int _fmtSize;
        private int _fmtCode;
        private int _channels;
        private int _sampleRate;
        private int _fmtAvgBps;
        private int _fmtBlockAlign;
        private int _bitDepth;
        private int _fmtExtraSize;
        private int _dataID;
        private int _dataSize;
        private const int _bufferDuration = 64;

        public int ChunkId { get => this._chunkId; }
        public int FileSize { get => this._fileSize; }
        public int RiffType { get => this._riffType; }
        public int FmtId { get => this._fmtId; }
        public int FmtSize { get => this._fmtSize; }
        public int FmtCode { get => this._fmtCode; }
        public int Channels { get => this._channels; }
        public int SampleRate { get => this._sampleRate; }
        public int FmtAvgBps { get => this._fmtAvgBps; }
        public int FmtBlockAlign { get => this._fmtBlockAlign; }
        public int BitDepth { get => this._bitDepth; }
        public int FmtExtraSize { get => this._fmtExtraSize; }
        public int DataID { get => this._dataID; }
        public int DataSize { get => this._dataSize; }
        public float Duration { get => this._duration; }
        public float BytesOverMilliseconds { get => this._bytesOverMilliseconds; }

        public string Path { get; private init; }

        // Private

        public DynamicSongFactory(string path)
        {
            this.Path = path;
            this.ReadOgg(path);
            this.Name = path.Split("/").Last();
            this.Name = this.Name.Split(".")[0];
        }

        public DynamicSong CreateInstance()
        {
            DynamicSoundEffectInstance dynamicSound = new(this._sampleRate, (AudioChannels)this._channels);

            this._count = AlignTo8Bytes(dynamicSound.GetSampleSizeInBytes(TimeSpan.FromMilliseconds(_bufferDuration)) + 4);
            this._loopLengthBytes = AlignTo8Bytes(dynamicSound.GetSampleSizeInBytes(TimeSpan.FromSeconds((double)this._loopLengthSamples / this._sampleRate)));
            this._loopEndBytes = dynamicSound.GetSampleSizeInBytes(TimeSpan.FromSeconds((double)this._loopEndSamples / this._sampleRate)); // doesn't need alignment

            return new DynamicSong(dynamicSound, this._byteArray, this._count, this._loopLengthBytes, this._loopEndBytes, this._bytesOverMilliseconds, this._sampleRate);
        }

        private static int AlignTo8Bytes(int unalignedBytes)
        {
            int result = unalignedBytes + 4;
            result -= result % 8;
            return result;
        }

        [MemberNotNull(nameof(_byteArray))]
        private void ReadOgg(string path)
        {
            using VorbisReader vorbis = new(path);
            this._channels = vorbis.Channels;
            this._sampleRate = vorbis.SampleRate;
            this._bitDepth = 32;
            this._duration = (float)vorbis.TotalTime.TotalMilliseconds;

            TimeSpan totalTime = vorbis.TotalTime;

            float[] buffer = new float[this._channels * this._sampleRate / 5];

            List<byte> byteList = [];
            int count;
            while ((count = vorbis.ReadSamples(buffer, 0, buffer.Length)) > 0)
            {
                for (int i = 0; i < count; i++)
                {
                    short temp = (short)(32767f * buffer[i]);
                    if (temp > 32767)
                    {
                        byteList.Add(0xFF);
                        byteList.Add(0x7F);
                    }
                    else if (temp < -32768)
                    {
                        byteList.Add(0x80);
                        byteList.Add(0x00);
                    }
                    byteList.Add((byte)temp);
                    byteList.Add((byte)(temp >> 8));
                }
            }

            this._byteArray = [.. byteList];
            this._bytesOverMilliseconds = this._byteArray.Length / this._duration;

            _ = long.TryParse(
                vorbis.Tags.GetTagSingle("LOOPSTART").NullIfEmpty()?.Split("LOOPSTART=")[1],
                out this._loopStartSamples
            );

            _ = long.TryParse(
                vorbis.Tags.GetTagSingle("LOOPLENGTH").NullIfEmpty()?.Split("LOOPLENGTH=")[1],
                out this._loopLengthSamples
            );

            _ = long.TryParse(
                vorbis.Tags.GetTagSingle("LOOPEND").NullIfEmpty()?.Split("LOOPEND=")[1],
                out this._loopEndSamples
            );

            if (this._loopStartSamples != 0)
            {
                if (this._loopEndSamples == 0)
                {
                    this._loopEndSamples = (long)this._duration * this._sampleRate / 1000;
                }

                if (this._loopLengthSamples == 0)
                {
                    this._loopLengthSamples = this._loopEndSamples - this._loopStartSamples;
                }
            }
        }

        public void ReadWav(string path, string absolutePath)
        {
            byte[] allBytes = File.ReadAllBytes(absolutePath);
            int byterate = BitConverter.ToInt32([allBytes[28], allBytes[29], allBytes[30], allBytes[31]], 0);
            this._duration = (int)Math.Floor((allBytes.Length - 8) / (float)byterate * 1000);

            Stream waveFileStream = TitleContainer.OpenStream(path);
            BinaryReader reader = new(waveFileStream);

            this._chunkId = reader.ReadInt32();
            this._fileSize = reader.ReadInt32();
            this._riffType = reader.ReadInt32();
            this._fmtId = reader.ReadInt32();
            this._fmtSize = reader.ReadInt32();
            this._fmtCode = reader.ReadInt16();

            this._channels = reader.ReadInt16();
            this._sampleRate = reader.ReadInt32();

            this._fmtAvgBps = reader.ReadInt32();
            this._fmtBlockAlign = reader.ReadInt16();
            this._bitDepth = reader.ReadInt16();

            if (this._fmtSize == 18)
            {
                // Read any extra values
                this._fmtExtraSize = reader.ReadInt16();
                reader.ReadBytes(this._fmtExtraSize);
            }

            this._dataID = reader.ReadInt32();
            this._dataSize = reader.ReadInt32();

            this._byteArray = reader.ReadBytes(this._dataSize);
            this._bytesOverMilliseconds = this._byteArray.Length / this._duration;

            // Load metainfo, or specifically, TXXX "LOOP_____" tags

            char[] sectionHeader = new char[4];
            int sectionSize;
            long sectionBasePosition;

            char[] localSectionHeader = new char[4];
            int localSectionSize;
            short localFlags;

            bool isData;
            char inChar;
            string tagTitle;
            string tagData;

            while (waveFileStream.Position < waveFileStream.Length - 10) // -10s are to prevent overrunning the end of the file when a partial header or filler bytes are present
            {
                sectionHeader = reader.ReadChars(4);
                sectionSize = reader.ReadInt32();
                sectionBasePosition = waveFileStream.Position;

                if (new string(sectionHeader) != "id3 ")
                {
                    waveFileStream.Position += sectionSize;
                    continue;
                }

                waveFileStream.Position += 10; // skip the header

                while ((waveFileStream.Position < sectionBasePosition + sectionSize - 10) && (waveFileStream.Position < waveFileStream.Length))
                {
                    localSectionHeader = reader.ReadChars(4);
                    localSectionSize = 0;
                    // need to read this as big-endian
                    for (int i = 0; i < 4; i++)
                    {
                        localSectionSize = (localSectionSize << 8) + reader.ReadByte();
                    }
                    localFlags = reader.ReadInt16(); // probably also needs endian swap... if we were paying attention to it, which we don't need to

                    if (new string(localSectionHeader) != "TXXX")
                    {
                        waveFileStream.Position += localSectionSize;
                        continue;
                    }

                    isData = false;
                    tagTitle = "";
                    tagData = "";

                    reader.ReadByte(); // text encoding byte, we're gonna just ignore this

                    for (int i = 0; i < localSectionSize - 1; i++) // -1 due to aforementioned ignored byte
                    {
                        inChar = reader.ReadChar();
                        if (isData)
                        {
                            tagData += inChar;
                        }
                        else if (inChar == '\x00')
                        {
                            isData = true;
                        }
                        else
                        {
                            tagTitle += inChar;
                        }
                    }

                    // Process specific tag types we're looking for. If you want to use this for general tag-reading, you'll need to implement that yourself,
                    // keeping in mind this code has also filtered for TXXX records only.

                    switch (tagTitle)
                    {
                        case "LOOPSTART":
                            Int64.TryParse(tagData, out this._loopStartSamples);
                            break;
                        case "LOOPLENGTH":
                            long.TryParse(tagData, out this._loopLengthSamples);
                            break;
                        case "LOOPEND":
                            long.TryParse(tagData, out this._loopEndSamples);
                            break;
                    }
                }

                if (this._loopEndSamples == 0)
                {
                    this._loopEndSamples = (long)this._duration * this._sampleRate / 1000;
                }

                if (this._loopLengthSamples == 0)
                {
                    this._loopLengthSamples = this._loopEndSamples - this._loopStartSamples;
                }
            }
        } 
    }
}