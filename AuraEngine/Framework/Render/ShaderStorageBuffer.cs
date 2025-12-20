using OpenTK.Graphics.OpenGL4;
using System;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render;

public class ShaderStorageBuffer<T> where T : unmanaged
{
    private readonly int _ssboHandle;
    private readonly int _count;

    public int Count => this._count;
    public int SSBOHandle => this._ssboHandle;

    public unsafe ShaderStorageBuffer(int count, BufferUsageHint usage = BufferUsageHint.DynamicCopy)
    {
        this._count = count;
        this._ssboHandle = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, this._ssboHandle);
        GL.BufferData(BufferTarget.ShaderStorageBuffer, count * sizeof(T), IntPtr.Zero, usage);
    }
    public unsafe void SetData(T[] data, int offsetCount = 0)
    {
        if (data.Length + offsetCount > this._count)
            throw new ArgumentException("Data length exceeds buffer size.", nameof(data));
        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, this._ssboHandle);
        fixed (T* ptr = &data[0])
        {
            GL.BufferSubData(BufferTarget.ShaderStorageBuffer, offsetCount * sizeof(T), data.Length * sizeof(T), (IntPtr)ptr);
        }
    }
    public unsafe T[] GetResult(int leftInclusive = 0, int rightExclusive = -1)
    {
        if (rightExclusive < 0) rightExclusive += this._count;
        if (leftInclusive < 0) leftInclusive += this._count;
        ArgumentOutOfRangeException.ThrowIfNegative(rightExclusive);
        ArgumentOutOfRangeException.ThrowIfNegative(leftInclusive);

        GL.BindBuffer(BufferTarget.ShaderStorageBuffer, this._ssboHandle);
        IntPtr ptr = GL.MapBuffer(BufferTarget.ShaderStorageBuffer, BufferAccess.ReadOnly);
        T[] result = new T[rightExclusive - leftInclusive];
        if (ptr != IntPtr.Zero)
        {
            for (int i = leftInclusive; i < rightExclusive; i++)
            {
                result[i] = Marshal.PtrToStructure<T>(ptr + i * sizeof(T));
            }
            GL.UnmapBuffer(BufferTarget.ShaderStorageBuffer);
        }
        return result;
    }

    public void Dispose()
    {
        GL.DeleteBuffer(this._ssboHandle);
    }
}