using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using StardewValley;
using StardewModdingAPI;

namespace FishCatchCount;

// A private draw framebuffer. The game's framebuffer is only sampled, then composited once.
internal unsafe sealed class RiftPass:IDisposable
{
    private const int Tex=0x0de1, Unit=0x84c0, DrawFbo=0x8ca9, Read=0x8ca8, Array=0x8892,
        Blend=0xbe2, Depth=0xb71, Cull=0xb44, Clip=0xc11;
    private readonly RiftGL gl=new();
    private readonly Dictionary<(int,string),int> uniforms=new();
    private readonly List<int> programs=new();
    private int world,noise,hdr,zbuf,fbo,vao,vbo,count,w,h,ow,oh,field,dust,rocks,post;
    private bool ready;
    internal static Stream Asset(string name)=>typeof(RiftPass).Assembly.GetManifestResourceStream("Rift."+name)
        ??throw new FileNotFoundException(name);
    private static string Text(string name){using var file=new StreamReader(Asset(name));return file.ReadToEnd()+"\n";}
    private int Get(int key){int i;gl.GetIntegerv(key,&i);return i;}
    private void Toggle(int state,bool on){if(on)gl.Enable(state);else gl.Disable(state);}
    private int Compile(int type,string code)
    {
        int sh=gl.CreateShader(type);
        try{
            fixed(byte* b=Encoding.UTF8.GetBytes(code+"\0")){byte* s=b;gl.ShaderSource(sh,1,&s,null);}
            gl.CompileShader(sh);
            int ok;gl.GetShaderiv(sh,0x8b81,&ok);
            if(ok==0)throw Failure(sh,false);
            return sh;
        }catch{gl.DeleteShader(sh);throw;}
    }
    private Exception Failure(int id,bool program)
    {
        byte* msg=stackalloc byte[4096];int len=0;
        if(program)gl.GetProgramInfoLog(id,4096,&len,msg);else gl.GetShaderInfoLog(id,4096,&len,msg);
        return new InvalidOperationException(Encoding.UTF8.GetString(msg,len));
    }
    private int Link(string frag,string vert=null)
    {
        string common=Text("shared.glsl");
        string fullscreen="#version 330 core\nvoid main(){gl_Position=vec4(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.,0.,1.);}";
        int id=gl.CreateProgram();programs.Add(id);
        void Attach(int type,string code){int sh=Compile(type,code);gl.AttachShader(id,sh);gl.DeleteShader(sh);}
        Attach(0x8b31,vert==null?fullscreen:common+Text(vert));
        Attach(0x8b30,common+Text(frag).Replace("// LENS",Text("lens.glsl")));
        gl.LinkProgram(id);
        int ok;gl.GetProgramiv(id,0x8b82,&ok);
        if(ok==0)throw Failure(id,true);
        return id;
    }
    private int Loc(int prog,string name)
    {
        if(!uniforms.TryGetValue((prog,name),out var id))
            fixed(byte* b=Encoding.UTF8.GetBytes(name+"\0"))uniforms[(prog,name)]=id=gl.GetUniformLocation(prog,b);
        return id;
    }
    private int Texture(int width,int height,int format=0x8058,byte* data=null)
    {
        int id;gl.GenTextures(1,&id);gl.BindTexture(Tex,id);
        gl.TexParameteri(Tex,0x2801,format==0x881a?0x2703:0x2601);
        gl.TexParameteri(Tex,0x2800,0x2601);
        gl.TexParameteri(Tex,0x2802,data==null?0x812f:0x2901);
        gl.TexParameteri(Tex,0x2803,data==null?0x812f:0x2901);
        gl.TexImage2D(Tex,0,format,width,height,0,format==0x81a6?0x1902:data==null?0x1908:0x1903,format==0x81a6?0x1405:0x1401,data);
        return id;
    }
    private void Init(int x,int y,ModConfig c)
    {
        ow=x;oh=y;
        float ratio=Math.Min(1f,Math.Min((c.BlackHoleLowFX?432f:810f)/y,2048f/x));
        w=(int)Math.Max(1,x*ratio);h=(int)Math.Max(1,y*ratio);
        field=Link("hole.frag");rocks=Link("shard.frag","shard.vert");dust=Link("dust.frag","dust.vert");post=Link("finish.frag");
        int id;
        gl.GenVertexArrays(1,&id);vao=id;gl.BindVertexArray(vao);
        gl.GenBuffers(1,&id);vbo=id;gl.BindBuffer(Array,id);
        using var input=Asset("cells.bin");
        using var mem=new MemoryStream();input.CopyTo(mem);var cells=mem.ToArray();
        count=cells.Length/28;
        fixed(byte* b=cells)gl.BufferData(Array,cells.Length,b,0x88e4);
        for(int i=0;i<4;i++)
        {
            gl.EnableVertexAttribArray(i);
            gl.VertexAttribPointer(i,i==0?3:i==1?2:1,0x1406,0,28,(byte*)(i==0?0:i==1?12:i==2?20:24));
        }
        byte[] pixels=new byte[65536];new Random(821).NextBytes(pixels);
        fixed(byte* p=pixels)noise=Texture(256,256,0x8229,p);
        world=Texture(x,y);hdr=Texture(w,h,0x881a);zbuf=Texture(w,h,0x81a6);
        gl.GenFramebuffers(1,&id);fbo=id;gl.BindFramebuffer(DrawFbo,id);
        gl.FramebufferTexture2D(DrawFbo,0x8ce0,Tex,hdr,0);
        gl.FramebufferTexture2D(DrawFbo,0x8d00,Tex,zbuf,0);
        if(gl.CheckFramebufferStatus(DrawFbo)!=0x8cd5)throw new InvalidOperationException("Incomplete HDR target");
        ready=true;
        ModEntry.Instance.Monitor.Log($"[Rift IIc] Live GL {ow}x{oh} -> {w}x{h}",LogLevel.Debug);
    }
    internal void Draw(float seconds,ModConfig cfg,int style,bool local,float motion)
    {
        int* vp=stackalloc int[4];gl.GetIntegerv(0xba2,vp);
        int x=vp[0],y=vp[1],width=vp[2],height=vp[3];
        if(width<=0||height<=0)return;
        if(ready&&(width!=ow||height!=oh))Dispose();
        int target=Get(0x8ca6),read=Get(0x8caa),prog=Get(0x8b8d),arr=Get(0x85b5),buf=Get(0x8894),active=Get(0x84e0);
        int mask=Get(0xb72),func=Get(0xb74),src=Get(0x80c9),dst=Get(0x80c8),srcA=Get(0x80cb),dstA=Get(0x80ca),eq=Get(0x8009),eqA=Get(0x883d);
        bool blend=gl.IsEnabled(Blend)!=0,depth=gl.IsEnabled(Depth)!=0,cull=gl.IsEnabled(Cull)!=0,clip=gl.IsEnabled(Clip)!=0;
        gl.ActiveTexture(Unit);int tex0=Get(0x8069);
        gl.ActiveTexture(Unit+1);int tex1=Get(0x8069);
        try
        {
            if(!ready)Init(width,height,cfg);
            gl.BindFramebuffer(Read,target);
            gl.BindTexture(Tex,world);
            gl.CopyTexSubImage2D(Tex,0,0,0,x,y,ow,oh);
            gl.ActiveTexture(Unit);gl.BindTexture(Tex,noise);
            gl.BindVertexArray(vao);gl.BindFramebuffer(DrawFbo,fbo);
            gl.Viewport(0,0,w,h);gl.Disable(Blend);gl.Disable(Clip);gl.Disable(Cull);gl.Disable(Depth);
            gl.DepthMask(1);gl.Clear(0x100);
            void Use(int id)
            {
                gl.UseProgram(id);
                gl.Uniform2f(Loc(id,"res"),w,h);
                gl.Uniform1f(Loc(id,"t"),seconds);
                gl.Uniform1f(Loc(id,"motion"),motion);
                gl.Uniform1f(Loc(id,"riftStyle"),style);
                gl.Uniform1f(Loc(id,"riftCanvas"),local ? .58f : 1f);
                gl.Uniform1f(Loc(id,"flipY"),target==0?1:-1);
                gl.Uniform1f(Loc(id,"scaleFX"),cfg.BlackHoleScale*.01f);
                gl.Uniform1f(Loc(id,"shake"),cfg.BlackHoleShake/55f);
                gl.Uniform1f(Loc(id,"speedFX"),cfg.BlackHoleSpeed*.01f);
                gl.Uniform1f(Loc(id,"bendFX"),cfg.BlackHoleDistortion/75f);
                gl.Uniform1i(Loc(id,"terrain"),1);
            }
            Use(field);gl.DrawArrays(4,0,3);
            if(seconds>1.615f&&seconds<8.39f)
            {
                gl.Enable(Depth);gl.DepthFunc(0x201);
                Use(rocks);gl.DrawArrays(4,0,count);gl.Disable(Depth);
            }
            if(seconds>1.6f&&seconds<8.41f&&cfg.BlackHoleParticles>0)
            {
                gl.Enable(Blend);gl.BlendEquationSeparate(0x8006,0x8006);gl.BlendFuncSeparate(1,1,1,1);
                Use(dust);gl.DrawArraysInstanced(4,0,60,(300+cfg.BlackHoleParticles*55)/(cfg.BlackHoleLowFX?2:1));
                gl.Disable(Blend);
            }
            gl.BindFramebuffer(DrawFbo,target);gl.Viewport(x,y,ow,oh);
            gl.BindTexture(Tex,hdr);gl.GenerateMipmap(Tex);
            Use(post);gl.Uniform2f(Loc(post,"outputSize"),ow,oh);gl.Uniform2f(Loc(post,"offset"),x,y);
            gl.DrawArrays(4,0,3);
        }
        finally
        {
            gl.BindFramebuffer(DrawFbo,target);gl.BindFramebuffer(Read,read);
            gl.Viewport(x,y,width,height);gl.UseProgram(prog);gl.BindVertexArray(arr);gl.BindBuffer(Array,buf);
            gl.ActiveTexture(Unit);gl.BindTexture(Tex,tex0);gl.ActiveTexture(Unit+1);gl.BindTexture(Tex,tex1);gl.ActiveTexture(active);
            gl.DepthMask((byte)mask);gl.DepthFunc(func);gl.BlendEquationSeparate(eq,eqA);gl.BlendFuncSeparate(src,dst,srcA,dstA);
            Toggle(Blend,blend);Toggle(Depth,depth);Toggle(Cull,cull);Toggle(Clip,clip);
        }
    }
    // One world framebuffer copy and one pass: this short effect doesn't run the long-hole HDR pipeline.
    private int foldProgram,foldTexture,foldVao,foldWidth,foldHeight;
    internal void DrawFold(float seconds,bool low)
    {
        int* vp=stackalloc int[4];gl.GetIntegerv(0xba2,vp);
        int x=vp[0],y=vp[1],width=vp[2],height=vp[3];
        if(width<=0||height<=0||seconds<=.065f||seconds>=1.70f)return;
        int target=Get(0x8ca6),read=Get(0x8caa),prog=Get(0x8b8d),vaoPrevious=Get(0x85b5),active=Get(0x84e0);
        bool blend=gl.IsEnabled(Blend)!=0,depth=gl.IsEnabled(Depth)!=0,cull=gl.IsEnabled(Cull)!=0,clip=gl.IsEnabled(Clip)!=0;
        gl.ActiveTexture(Unit);int tex0=Get(0x8069);
        try
        {
            if(foldProgram==0)foldProgram=Link("fold.frag");
            if(foldVao==0){int created;gl.GenVertexArrays(1,&created);foldVao=created;}
            if(foldTexture==0||foldWidth!=width||foldHeight!=height)
            {
                if(foldTexture!=0){int previous=foldTexture;gl.DeleteTextures(1,&previous);foldTexture=0;}
                foldTexture=Texture(width,height);foldWidth=width;foldHeight=height;
                gl.BindTexture(Tex,foldTexture);gl.TexParameteri(Tex,0x2800,0x2600);gl.TexParameteri(Tex,0x2801,0x2600);
            }
            gl.BindFramebuffer(Read,target);gl.BindTexture(Tex,foldTexture);
            gl.CopyTexSubImage2D(Tex,0,0,0,x,y,width,height);
            gl.Disable(Blend);gl.Disable(Depth);gl.Disable(Cull);gl.Disable(Clip);
            gl.BindVertexArray(foldVao);gl.UseProgram(foldProgram);
            gl.Uniform2f(Loc(foldProgram,"foldSize"),width,height);
            gl.Uniform2f(Loc(foldProgram,"foldOffset"),x,y);
            gl.Uniform1f(Loc(foldProgram,"t"),seconds);
            gl.Uniform1f(Loc(foldProgram,"flipY"),target==0?1:-1);
            gl.Uniform1f(Loc(foldProgram,"foldLow"),low?1:0);
            gl.Uniform1i(Loc(foldProgram,"foldTerrain"),0);
            gl.DrawArrays(4,0,3);
        }
        finally
        {
            gl.BindFramebuffer(Read,read);gl.UseProgram(prog);gl.BindVertexArray(vaoPrevious);
            gl.BindTexture(Tex,tex0);gl.ActiveTexture(active);
            Toggle(Blend,blend);Toggle(Depth,depth);Toggle(Cull,cull);Toggle(Clip,clip);
        }
    }

    public void Dispose()
    {
        foreach(int id in programs)gl.DeleteProgram(id);
        programs.Clear();uniforms.Clear();
        int f0=foldVao; if(f0!=0)gl.DeleteVertexArrays(1,&f0); f0=foldTexture;if(f0!=0)gl.DeleteTextures(1,&f0);
        foldVao=foldProgram=foldTexture=foldWidth=foldHeight=0;
        int n=vao;gl.DeleteVertexArrays(1,&n);n=vbo;gl.DeleteBuffers(1,&n);n=fbo;gl.DeleteFramebuffers(1,&n);
        int* textures=stackalloc int[]{world,noise,hdr,zbuf};gl.DeleteTextures(4,textures);
        vao=vbo=fbo=world=noise=hdr=zbuf=0;ready=false;
    }
}
