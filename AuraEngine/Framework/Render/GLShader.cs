using Microsoft.Xna.Framework.Graphics;
using OpenTK.Graphics.OpenGL4;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AuraEngine.Framework.Render
{
    public abstract class GLShader : IDisposable
    {
        private bool _begin = false;

        private class UniformVarible : IUniformVarible
        {
            private readonly int _location;
            private readonly GLShader _shader;

            public UniformVarible(GLShader shader, string varName)
            {
                this.ThrowIfNotBinded();
                this._shader = shader;
                this._location = GL.GetUniformLocation(shader.ProgramHandle, varName);
            }

            private void ThrowIfNotBinded()
            {
                if (!this._shader._begin)
                    throw new InvalidOperationException("You must call Begin() on the gl shader before setting uniform values.");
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
            public void SetValue(vec2i value)
            {
                this.ThrowIfNotBinded();
                GL.Uniform2(this._location, value.X, value.Y);
            }
            public void SetValue(vec2 value)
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

        private static readonly string _defaultVertexShaderPos2Tex = @"
            #version 430
            layout(location = 0) in vec2 aPos;
            layout(location = 1) in vec2 aTexCoord;

            void main() {
                gl_Position = vec4(aPos, 0.0, 1.0);
                gl_TexCoord[0] = vec4(aTexCoord, 0.0, 0.0);
            }
        ";
        private static readonly string _defaultVertexShaderPos2ColTex = @"
            #version 430
            layout(location = 0) in vec2 aPos;
            layout(location = 1) in vec4 aColor;
            layout(location = 2) in vec2 aTexCoord;
            out vec4 vertexColor;
            out vec2 vertexTexCoord;
            void main() {
                gl_Position = vec4(aPos, 0.0, 1.0);
                vertexColor = aColor;
                vertexTexCoord = aTexCoord;
            }
        ";

        private readonly Dictionary<string, int> _hlslHandleCache = [];
        private readonly Dictionary<string, int> _glslHandleCache = [];

        private GLShader(string hlsl, string glsl)
        {
            int hlslHandle = 0, glslHandle = 0;
            if (this._hlslHandleCache.TryGetValue(hlsl, out var handle))
            {
                hlslHandle = handle;
            }
            else
            {
                int vertex = GL.CreateShader(ShaderType.VertexShader);
                GL.ShaderSource(vertex, hlsl);
                GL.CompileShader(vertex);
                GL.GetShader(vertex, ShaderParameter.CompileStatus, out int vertexStatus);
                if (vertexStatus != (int)All.True)
                {
                    string info = GL.GetShaderInfoLog(vertex);
                    throw new ShaderCompileException("Vertex shader compilation failed: " + info);
                }
                this._hlslHandleCache.Add(hlsl, vertex);
            }
            if (this._glslHandleCache.TryGetValue(glsl, out handle))
            {
                glslHandle = handle;
            }
            else
            {
                int fragment = GL.CreateShader(ShaderType.FragmentShader);
                GL.ShaderSource(fragment, glsl);
                GL.CompileShader(fragment);
                GL.GetShader(fragment, ShaderParameter.CompileStatus, out int fragmentStatus);
                if (fragmentStatus != (int)All.True)
                {
                    string info = GL.GetShaderInfoLog(fragment);
                    throw new ShaderCompileException("Fragment shader compilation failed: " + info);
                }
                this._glslHandleCache.Add(glsl, fragment);
            }
            this.ProgramHandle = GL.CreateProgram();
            GL.AttachShader(this.ProgramHandle, hlslHandle);
            GL.AttachShader(this.ProgramHandle, glslHandle);
            GL.LinkProgram(this.ProgramHandle);
            GL.GetProgram(this.ProgramHandle, GetProgramParameterName.LinkStatus, out int status);
            if (status != (int)All.True)
            {
                string infoLog = GL.GetProgramInfoLog(this.ProgramHandle);
                throw new ShaderCompileException($"Error linking shader program: {infoLog}");
            }
        }

        private abstract class GLShaderDataTemplate<T> : GLShader where T : struct, IVertexType
        {
            protected abstract T[] GenVertices();

            public GLShaderDataTemplate(string hlsl, string glsl) : base(hlsl, glsl) { }
            protected override void DrawQuadPrimitive()
            {
                var device = GameStates.Global.Device;
                device.DrawUserPrimitives(
                    Microsoft.Xna.Framework.Graphics.PrimitiveType.TriangleStrip, GenVertices(), 0, 2);
            }
        }

        public void Begin()
        {
            if (this.Disposed)
                throw new InvalidOperationException("You cannot activate a disposed compute shader program");
            if (this._begin)
                throw new InvalidOperationException("You have already begun this compute shader. Call End() before calling Begin() again.");
            this._begin = true;

            GL.UseProgram(this.ProgramHandle);
        }

        protected abstract void DrawQuadPrimitive();

        public void DrawQuad()
        {
            if (!this._begin)
                throw new InvalidOperationException("You must call Begin() on the gl shader before drawing.");
            DrawQuadPrimitive();
        }

        public void End()
        {
            if (!this._begin)
                throw new InvalidOperationException("You have not begun this shader. Call Begin() before calling End().");
            this._begin = false;
            GL.UseProgram(0);
        }

        public bool Disposed { get; private set; } = false;

        public int ProgramHandle { get; private set; }

        public void Dispose()
        {
            if (this._begin) throw new InvalidOperationException("You cannot dispose this shader when it is in using.");
            this.Disposed = true;
        }
    }
}
