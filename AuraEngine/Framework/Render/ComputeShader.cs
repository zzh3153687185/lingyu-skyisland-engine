using AuraEngine.Utilities;
using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;
using System.Text;

namespace AuraEngine.Framework.Render;

public partial class ComputeShader : IDisposable
{
    public int ProgramHandle { get; private set; }
    public int ShaderHandle { get; private set; }

    public int LocalSizeX { get; private set; }
    public int LocalSizeY { get; private set; }
    public int LocalSizeZ { get; private set; }

    private bool _begin = false;

    public void Begin()
    {
        if (this._disposed)
            throw new InvalidOperationException("You cannot activate a disposed compute shader program");
        if (this._begin)
            throw new InvalidOperationException("You have already begun this compute shader. Call End() before calling Begin() again.");
        this._begin = true;

        GL.UseProgram(this.ProgramHandle);
    }

    private class UniformVarible : IUniformVarible
    {
        private readonly int _location;
        private readonly ComputeShader _shader;

        public UniformVarible(ComputeShader shader, string varName)
        {
            _shader = shader;
            this.ThrowIfNotBinded();
            this._location = GL.GetUniformLocation(shader.ProgramHandle, varName);
        }

        private void ThrowIfNotBinded()
        {
            if (!_shader._begin)
                throw new InvalidOperationException("You must call Begin() on the compute shader before setting uniform values.");
        }

        public void SetValue(int value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform1(this._location, value);
        }
        public void SetValue(bool value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform1(this._location, value ? 1 : 0);
        }
        public void SetValue(float value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform1(this._location, value);
        }
        public void SetValue(vec2 value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform2(this._location, value.X, value.Y);
        }
        public void SetValue(vec2i value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform2(this._location, value.X, value.Y);
        }
        public void SetValue(vec3 value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform3(this._location, value.X, value.Y, value.Z);
        }
        public void SetValue(vec4 value)
        {
            this.ThrowIfNotBinded();
            GL.Uniform4(this._location, value.X, value.Y, value.Z, value.W);
        }
    }
    private readonly Dictionary<string, UniformVarible> _uniforms = [];

    public IUniformVarible this[string index]
    {
        get
        {
            if (this._uniforms.TryGetValue(index, out var uniform))
            {
                return uniform;
            }
            UniformVarible ret = new(this, index);
            this._uniforms.Add(index, ret);
            return ret;
        }
    }
    public ComputeShader(string source)
    {
        this.CompileSource(source);
        this.GetWorkGroupSize();
    }

    private void GetWorkGroupSize()
    {
        int[] workGroupSize = new int[3];
        GL.GetProgram(this.ProgramHandle,
            (GetProgramParameterName)All.ComputeWorkGroupSize,
            workGroupSize);

        this.LocalSizeX = workGroupSize[0];
        this.LocalSizeY = workGroupSize[1];
        this.LocalSizeZ = workGroupSize[2];
    }

    private void CompileSource(string source)
    {
        // before compile, remove the comment from source
        StringBuilder sb = new();
        foreach(string line in source.Split('\n'))
        { 
            sb.AppendLine(line.Split("//")[0]);
        }
        source = sb.ToString();

        this.ShaderHandle = GL.CreateShader(ShaderType.ComputeShader);
        GL.ShaderSource(this.ShaderHandle, source);
        GL.CompileShader(this.ShaderHandle);
        GL.GetShader(this.ShaderHandle, ShaderParameter.CompileStatus, out int status);
        if (status != (int)All.True)
        {
            string infoLog = GL.GetShaderInfoLog(this.ShaderHandle);
            throw new ShaderCompileException($"Error compiling compute shader: {infoLog}");
        }
        this.ProgramHandle = GL.CreateProgram();
        GL.AttachShader(this.ProgramHandle, this.ShaderHandle);
        GL.LinkProgram(this.ProgramHandle);
        GL.GetProgram(this.ProgramHandle, GetProgramParameterName.LinkStatus, out status);
        if (status != (int)All.True)
        {
            string infoLog = GL.GetProgramInfoLog(this.ProgramHandle);
            throw new ShaderCompileException($"Error linking compute shader program: {infoLog}");
        }
    }

    public void End(int numGroupsX, int numGroupsY, int numGroupsZ)
    {
        if (!this._begin)
        {
            throw new InvalidOperationException("You must call Begin() before calling End().");
        }
        GL.DispatchCompute(numGroupsX, numGroupsY, numGroupsZ);
        this._begin = false;
        GL.MemoryBarrier(MemoryBarrierFlags.AllBarrierBits);

        // mark monogame graphic device shader dirty by using a default shader, so that when monogame draws, it will use correct shader 
        Shaders.EffEmptyV2PT.CurrentTechnique.Passes[0].Apply();

        var gd = GameStates.Global.Device;

        // call private method gd.ActivateShaderProgram() to prevent monogame using wrong cached shader program 
        var fieldVertex = gd.GetType().GetField("_vertexShader", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var fieldPixel = gd.GetType().GetField("_pixelShader", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        object?
            vertexShader = fieldVertex?.GetValue(gd),
            pixelShader = fieldPixel?.GetValue(gd);

        if (vertexShader == null || pixelShader == null) return;

        var activate = gd.GetType().GetMethod("ActivateShaderProgram", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        if (activate == null) throw new NotSupportedException("Monogame API is changed");

        var fieldShaderProgram = gd.GetType().GetField("_shaderProgram", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        fieldShaderProgram?.SetValue(gd, null);

        activate.Invoke(gd, null);
    }
    private bool _disposed = false;

    public void Dispose()
    {
        if (this._begin) throw new InvalidOperationException("You cannot dispose this shader when it is in using.");
        this._disposed = true;
        GL.DeleteProgram(this.ProgramHandle);
        GL.DeleteShader(this.ShaderHandle);
        GC.SuppressFinalize(this);
    }

    public void BindToLayout(Texture retTexture, int layoutId, TextureAccess access = TextureAccess.WriteOnly, SizedInternalFormat format = SizedInternalFormat.Rgba32f)
    {
        int textureHandle = retTexture.GLTextureID;
        GL.ActiveTexture(TextureUnit.Texture0 + layoutId);
        GL.BindImageTexture(layoutId, textureHandle, 0, false, 0, access, format);
    }

    public void BindToLayout<T>(ShaderStorageBuffer<T> ssbo, int layoutId) where T : unmanaged
    { 
        GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer, layoutId, ssbo.SSBOHandle);
    }
}
