using System;
using System.Runtime.InteropServices;
namespace FishCatchCount;

// Resolve on the render thread only. No context creation and no native files to distribute.
internal sealed unsafe class RiftGL
{
    [DllImport("SDL2",CallingConvention=CallingConvention.Cdecl,ExactSpelling=true)]
    private static extern IntPtr SDL_GL_GetProcAddress([MarshalAs(UnmanagedType.LPStr)] string name);
    private static IntPtr Load(string name)
    {
        var p=SDL_GL_GetProcAddress("gl"+name);
        if(p==IntPtr.Zero)throw new NotSupportedException("OpenGL: "+name);
        return p;
    }
    internal readonly delegate* unmanaged<int,int*,void> GetIntegerv=(delegate* unmanaged<int,int*,void>)Load("GetIntegerv");
    internal readonly delegate* unmanaged<int,byte> IsEnabled=(delegate* unmanaged<int,byte>)Load("IsEnabled");
    internal readonly delegate* unmanaged<int,void> Enable=(delegate* unmanaged<int,void>)Load("Enable");
    internal readonly delegate* unmanaged<int,void> Disable=(delegate* unmanaged<int,void>)Load("Disable");
    internal readonly delegate* unmanaged<int,int,int,int,void> Viewport=(delegate* unmanaged<int,int,int,int,void>)Load("Viewport");
    internal readonly delegate* unmanaged<int,void> ActiveTexture=(delegate* unmanaged<int,void>)Load("ActiveTexture");
    internal readonly delegate* unmanaged<int,int,void> BindTexture=(delegate* unmanaged<int,int,void>)Load("BindTexture");
    internal readonly delegate* unmanaged<int,int*,void> GenTextures=(delegate* unmanaged<int,int*,void>)Load("GenTextures");
    internal readonly delegate* unmanaged<int,int*,void> DeleteTextures=(delegate* unmanaged<int,int*,void>)Load("DeleteTextures");
    internal readonly delegate* unmanaged<int,int,int,void> TexParameteri=(delegate* unmanaged<int,int,int,void>)Load("TexParameteri");
    internal readonly delegate* unmanaged<int,int,int,int,int,int,int,int,byte*,void> TexImage2D=(delegate* unmanaged<int,int,int,int,int,int,int,int,byte*,void>)Load("TexImage2D");
    internal readonly delegate* unmanaged<int,int,int,int,int,int,int,int,void> CopyTexSubImage2D=(delegate* unmanaged<int,int,int,int,int,int,int,int,void>)Load("CopyTexSubImage2D");
    internal readonly delegate* unmanaged<int,void> GenerateMipmap=(delegate* unmanaged<int,void>)Load("GenerateMipmap");
    internal readonly delegate* unmanaged<int,int*,void> GenFramebuffers=(delegate* unmanaged<int,int*,void>)Load("GenFramebuffers");
    internal readonly delegate* unmanaged<int,int,void> BindFramebuffer=(delegate* unmanaged<int,int,void>)Load("BindFramebuffer");
    internal readonly delegate* unmanaged<int,int*,void> DeleteFramebuffers=(delegate* unmanaged<int,int*,void>)Load("DeleteFramebuffers");
    internal readonly delegate* unmanaged<int,int,int,int,int,void> FramebufferTexture2D=(delegate* unmanaged<int,int,int,int,int,void>)Load("FramebufferTexture2D");
    internal readonly delegate* unmanaged<int,int> CheckFramebufferStatus=(delegate* unmanaged<int,int>)Load("CheckFramebufferStatus");
    internal readonly delegate* unmanaged<int,int*,void> GenVertexArrays=(delegate* unmanaged<int,int*,void>)Load("GenVertexArrays");
    internal readonly delegate* unmanaged<int,int*,void> DeleteVertexArrays=(delegate* unmanaged<int,int*,void>)Load("DeleteVertexArrays");
    internal readonly delegate* unmanaged<int,void> BindVertexArray=(delegate* unmanaged<int,void>)Load("BindVertexArray");
    internal readonly delegate* unmanaged<int,int*,void> GenBuffers=(delegate* unmanaged<int,int*,void>)Load("GenBuffers");
    internal readonly delegate* unmanaged<int,int,void> BindBuffer=(delegate* unmanaged<int,int,void>)Load("BindBuffer");
    internal readonly delegate* unmanaged<int,nint,byte*,int,void> BufferData=(delegate* unmanaged<int,nint,byte*,int,void>)Load("BufferData");
    internal readonly delegate* unmanaged<int,int*,void> DeleteBuffers=(delegate* unmanaged<int,int*,void>)Load("DeleteBuffers");
    internal readonly delegate* unmanaged<int,void> EnableVertexAttribArray=(delegate* unmanaged<int,void>)Load("EnableVertexAttribArray");
    internal readonly delegate* unmanaged<int,int,int,byte,int,byte*,void> VertexAttribPointer=(delegate* unmanaged<int,int,int,byte,int,byte*,void>)Load("VertexAttribPointer");
    internal readonly delegate* unmanaged<int,int> CreateShader=(delegate* unmanaged<int,int>)Load("CreateShader");
    internal readonly delegate* unmanaged<int,int,byte**,int*,void> ShaderSource=(delegate* unmanaged<int,int,byte**,int*,void>)Load("ShaderSource");
    internal readonly delegate* unmanaged<int,void> CompileShader=(delegate* unmanaged<int,void>)Load("CompileShader");
    internal readonly delegate* unmanaged<int,int,int*,void> GetShaderiv=(delegate* unmanaged<int,int,int*,void>)Load("GetShaderiv");
    internal readonly delegate* unmanaged<int,int,int*,byte*,void> GetShaderInfoLog=(delegate* unmanaged<int,int,int*,byte*,void>)Load("GetShaderInfoLog");
    internal readonly delegate* unmanaged<int,void> DeleteShader=(delegate* unmanaged<int,void>)Load("DeleteShader");
    internal readonly delegate* unmanaged<int> CreateProgram=(delegate* unmanaged<int>)Load("CreateProgram");
    internal readonly delegate* unmanaged<int,int,void> AttachShader=(delegate* unmanaged<int,int,void>)Load("AttachShader");
    internal readonly delegate* unmanaged<int,void> LinkProgram=(delegate* unmanaged<int,void>)Load("LinkProgram");
    internal readonly delegate* unmanaged<int,int,int*,void> GetProgramiv=(delegate* unmanaged<int,int,int*,void>)Load("GetProgramiv");
    internal readonly delegate* unmanaged<int,int,int*,byte*,void> GetProgramInfoLog=(delegate* unmanaged<int,int,int*,byte*,void>)Load("GetProgramInfoLog");
    internal readonly delegate* unmanaged<int,void> DeleteProgram=(delegate* unmanaged<int,void>)Load("DeleteProgram");
    internal readonly delegate* unmanaged<int,void> UseProgram=(delegate* unmanaged<int,void>)Load("UseProgram");
    internal readonly delegate* unmanaged<int,byte*,int> GetUniformLocation=(delegate* unmanaged<int,byte*,int>)Load("GetUniformLocation");
    internal readonly delegate* unmanaged<int,int,void> Uniform1i=(delegate* unmanaged<int,int,void>)Load("Uniform1i");
    internal readonly delegate* unmanaged<int,float,void> Uniform1f=(delegate* unmanaged<int,float,void>)Load("Uniform1f");
    internal readonly delegate* unmanaged<int,float,float,void> Uniform2f=(delegate* unmanaged<int,float,float,void>)Load("Uniform2f");
    internal readonly delegate* unmanaged<int,void> Clear=(delegate* unmanaged<int,void>)Load("Clear");
    internal readonly delegate* unmanaged<byte,void> DepthMask=(delegate* unmanaged<byte,void>)Load("DepthMask");
    internal readonly delegate* unmanaged<int,void> DepthFunc=(delegate* unmanaged<int,void>)Load("DepthFunc");
    internal readonly delegate* unmanaged<int,int,void> BlendEquationSeparate=(delegate* unmanaged<int,int,void>)Load("BlendEquationSeparate");
    internal readonly delegate* unmanaged<int,int,int,int,void> BlendFuncSeparate=(delegate* unmanaged<int,int,int,int,void>)Load("BlendFuncSeparate");
    internal readonly delegate* unmanaged<int,int,int,void> DrawArrays=(delegate* unmanaged<int,int,int,void>)Load("DrawArrays");
    internal readonly delegate* unmanaged<int,int,int,int,void> DrawArraysInstanced=(delegate* unmanaged<int,int,int,int,void>)Load("DrawArraysInstanced");
}
