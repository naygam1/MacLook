using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using Vortice.D3DCompiler;
using Vortice.DCommon;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DirectWrite;
using Vortice.DXGI;
using Vortice.Mathematics;
using RectangleF = System.Drawing.RectangleF;
using PixelFormat = Vortice.DCommon.PixelFormat;
using D11 = Vortice.Direct3D11;
namespace MacLook;

/// What the graphics card is told about one shape; the names match the shader below.
[StructLayout(LayoutKind.Sequential)] struct Con { public Vector4 R, A, T, B, S, E, U, F, D; }

/// How a piece of glass looks. Sharp: 0 = only the blurred picture shows through, 1 = only the clear one. Fade: over how many pixels it dissolves at the bottom.
record struct Glass(Vector3 Tint, float TintA, float Bezel, float Bend, float Sharp, float Sat, float Rim, float Shadow, float Light = 1, float Fade = 0);

sealed class Tex : IDisposable
{
    public ID3D11Texture2D T; public ID3D11RenderTargetView R; public ID3D11ShaderResourceView S; public int W, H;
    public void Dispose() { S?.Dispose(); R?.Dispose(); T?.Dispose(); }
}

/// Everything that is drawn goes through here, on the graphics card.
static unsafe class G
{
    public const int M = 48; // how much of the picture around a window is kept, so the glass can bend it at the edges
    public static ID3D11Device Dev; public static ID3D11DeviceContext Ctx; public static string Card; static IDXGIFactory2 fac; static IDCompositionDevice comp;
    static ID2D1DeviceContext D; static ID2D1SolidColorBrush brush; static IDWriteFactory5 dw; static IDWriteFontCollection fonts;
    static ID3D11VertexShader vs; static ID3D11PixelShader psCopy, psBlur, psGlass, psIcon, psSuck, psPane, psIsle; static ID2D1Factory1 f2; static ID2D1StrokeStyle1 soft; static ID3D11Buffer cb; static ID3D11SamplerState lin, mip; static ID3D11BlendState over; static ID3D11RasterizerState rast;
    static bool flat; static Surface cur; static float unit = 1; // unit = how many pixels one unit of the current window has
    static float zoom = 1, zx, zy; public static float Alpha = 1;

    const string Hlsl = """
        cbuffer C:register(b0){ float4 R,A,T,B,S,E,U,F,D; }
        Texture2D X0:register(t0); Texture2D X1:register(t1); Texture2D X2:register(t2); Texture2D X3:register(t3); SamplerState L:register(s0); SamplerState Q:register(s1);
        struct V{ float4 p:SV_Position; float2 q:TEXCOORD0; float2 u:TEXCOORD1; };
        V vs(uint i:SV_VertexID){ float2 c=float2(i&1,i>>1); V o; o.q=lerp(R.xy-E.w,R.xy+R.zw+E.w,c); o.u=lerp(U.xy,U.zw,c); o.p=float4(o.q/S.xy*float2(2,-2)+float2(-1,1),0,1); return o; }

        float4 copy(V i):SV_Target{ float4 c=X0.Sample(L,i.u); c.a=max(c.a,A.x); if(T.a>0){ float s=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b)); c.rgb=lerp(T.rgb*c.a,c.rgb,smoothstep(.12,.32,s/max(c.a,.01))); } return c*B.x; }
        float4 blur(V i):SV_Target{ float s=A.x; int n=(int)ceil(s*2.5); float3 c=0; float w=0; [loop] for(int k=-n;k<=n;k++){ float g=exp(-k*k/(2*s*s)); c+=X0.SampleLevel(L,clamp(i.u+A.zw*k,T.xy,T.zw),0).rgb*g; w+=g; } return float4(c/w,1); }

        // Distance to the edge of a box with Apple-like corners: they start bending earlier than a plain circle.
        float sd(float2 p){ float2 h=R.zw*.5, q=abs(p-R.xy-h)-h+A.x, m=max(q,0); return pow(pow(m.x,E.z)+pow(m.y,E.z)+1e-9,1/E.z)+min(max(q.x,q.y),0)-A.x; }
        float edge(float2 p,out float2 n){ float2 g=float2(sd(p+float2(.5,0))-sd(p-float2(.5,0)),sd(p+float2(0,.5))-sd(p-float2(0,.5))); float l=length(g); n=g/max(l,1e-4); return sd(p)/max(l,.35); }
        float3 behind(float2 p,float sharp){ float2 u=clamp((p+S.z)/(S.xy+2*S.z),U.xy,U.zw); return lerp(X1.SampleLevel(L,u,0).rgb,X0.SampleLevel(L,u,0).rgb,sharp); }
        static const float3 lw=float3(.299,.587,.114);
        // Light falls in from the top left and comes out again at the bottom right.
        float shine(float2 n){ float k=dot(n,normalize(float2(-.55,-.83))); return .34+.66*pow(abs(k),2.5)*(k>0?1:.8); }

        float4 glass(V i):SV_Target{
          float2 p=i.q,n; float d=edge(p,n); float cov=saturate(.5-d); float fade=F.w>0?smoothstep(0,1,(R.y+R.w-p.y)/F.w):1;
          float t=saturate(-d/A.y), m=1-t; float2 o=-n*A.z*(1-sqrt(saturate(1-m*m))); float sh=saturate(A.w+m*m*(1-A.w)*.75);
          float3 c=float3(behind(p+o*1.05,sh).r,behind(p+o,sh).g,behind(p+o*.95,sh).b);
          c=lerp(dot(c,lw),c,B.y)*F.z; c=lerp(c,T.rgb,T.a);
          float s=shine(n);
          c+=B.z*(.85*s*saturate(1-abs(d+.8)/.95)+.20*s*pow(m,5)); c*=1-.10*pow(m,3)*(1-s);
          float dark=B.w*exp(-pow(max(sd(p-float2(0,F.x))+F.y*.25,0)/F.y,2)*2)+.16*saturate(1-abs(d-.7)); dark=saturate(dark)*(1-cov);
          return float4(saturate(c)*cov,cov+dark)*B.x*fade; }

        // Brings a picture to a small size the way a good photo editor does: 36 places around every pixel, weighted so that edges stay sharp.
        float4 fine(Texture2D t,float2 g,float2 dx,float2 dy){ float4 c=0; float w=0; [unroll] for(int j=0;j<6;j++) [unroll] for(int k=0;k<6;k++){ float2 o=float2(k,j)*.5-1.25,a=abs(o),f=a<1?(1.5*a-2.5)*a*a+1:((-.5*a+2.5)*a-4)*a+2; c+=t.SampleGrad(L,g+dx*o.x+dy*o.y,dx*.5,dy*.5)*f.x*f.y; w+=f.x*f.y; } c=saturate(c/w); return float4(min(c.rgb,max(c.a,S.w)),c.a); }

        // A: corner, style, kind, picture of its own shape; B: strength, size of the picture on its plate, shine, shadow; F: plate colour, pressed; D: colour of the logo on dark plates
        float4 icon(V i):SV_Target{
          float2 p=i.q,n; float d=edge(p,n); float cov=saturate(.5-d); float2 u=(p-R.xy)/R.zw, g=(u-.5)/B.y+.5;
          float2 sz; X2.GetDimensions(sz.x,sz.y); float2 dx=ddx(g),dy=ddy(g); float few=max(1,1/max(length(dx*sz),.01)); dx*=few; dy*=few; int style=(int)A.y, kind=(int)A.z; float4 a=fine(X2,g,dx,dy); float q=0; [branch] if(style>0) q=fine(X3,g,dx,dy).r; if(any(g<0)||any(g>1)){ a=0; q=0; } float3 c; float s=shine(n);
          if(kind==3){ float3 b=a.rgb; if(style>=2) b=lerp(dot(a.rgb,lw),dot(a.rgb,lw)*T.rgb*1.6,style==3?.8:0); return float4(b*(1-F.w*.35),a.a)*B.x; }
          if(style==0) c=kind==2?lerp(1,.90,u.y)*F.rgb*(1-a.a)+a.rgb:a.rgb+F.rgb*(1-a.a);
          else if(style==1){ float3 pl=lerp(float3(.25,.25,.27),float3(.09,.09,.10),u.y); c=kind==0?lerp(pl,lerp(a.rgb/max(a.a,.01),D.rgb,D.a),q):kind==2?pl*(1-a.a)+lerp(a.rgb,D.rgb*a.a,D.a):(a.rgb+F.rgb*(1-a.a))*.82; }
          else if(style==2){ float m=saturate(1+d/(9*E.x)); float3 b=behind(p-n*9*E.x*(1-sqrt(saturate(1-m*m))),.15); c=lerp(lerp(b,T.rgb,T.a),1,q*.96); }
          else { float3 pl=T.a>.5?lerp(float3(.22,.22,.24),float3(.08,.08,.09),u.y):T.rgb*lerp(1.12,.80,u.y); c=lerp(pl,T.a>.5?T.rgb*lerp(1.25,.95,u.y)+.08:1,q*.97); }
          c+=B.z*s*saturate(1-abs(d+.7)/.9); c*=1-F.w*.38;
          float dark=B.w*exp(-pow(max(sd(p-float2(0,2.2*E.x))+1.5*E.x,0)/(5.5*E.x),2)*2)*(1-cov);
          return float4(saturate(c)*cov,cov+dark)*B.x; }

        // A window on its way into the dock. Along = towards the dock, across = the other way. A: its two sides, the two sides of the icon (across); T: top and end of the picture, start and end of the bend (along); F: direction, how far it is bent, shadow
        float4 suck(V i):SV_Target{
          float2 p=i.q+S.zw; float a=dot(p,F.xy), c=F.x!=0?p.y:p.x, len=max(T.w-T.z,1), k=saturate((a-T.z)/len), s=4*min(k,1-k)/len*F.z; k=(k<.5?2*k*k:1-2*(1-k)*(1-k))*F.z;
          float l=lerp(A.x,A.z,k), r=lerp(A.y,A.w,k), sl=(A.z-A.x)*s, sr=(A.w-A.y)*s, d=min(min((c-l)/sqrt(1+sl*sl),(r-c)/sqrt(1+sr*sr)),min(a-T.x,T.y-a));
          float u=(c-l)/max(r-l,1), v=(a-T.x)/max(T.y-T.x,1); float4 t=X0.Sample(Q,F.y>0?float2(u,v):F.y<0?float2(u,1-v):F.x>0?float2(v,u):float2(1-v,u))*saturate(d+.5);
          t.a+=F.w*exp(-pow(max(-d,0)/17,2))*(1-t.a); return t*B.x; }

        // The island: two dark boxes that melt into each other when they are close, and into the edge of the screen if it hangs from there. A, T: the boxes; B: strength, their corners, reach of the melting; F: where the dark begins to clear and where it is clear, how clear it gets, how wide it melts into the edge; D.x: shadow
        float rbox(float2 p,float4 b,float r){ float2 h=b.zw*.5,q=abs(p-b.xy-h)-h+r; return length(max(q,0))+min(max(q.x,q.y),0)-r; }
        float melt(float a,float b,float k){ float h=saturate(.5+.5*(b-a)/k); return lerp(b,a,h)-k*h*(1-h); }
        float shape(float2 p){ float d=rbox(p,A,B.y); if(T.z>0) d=melt(d,rbox(p,T,B.z),B.w); if(F.w>0) d=melt(d,p.y+.5,F.w); return d; }
        float4 isle(V i):SV_Target{
          float2 p=i.q; float d=shape(p),cov=saturate(.5-d),g=smoothstep(F.x,F.y,p.y)*F.z; float2 n=float2(shape(p+float2(.5,0))-shape(p-float2(.5,0)),shape(p+float2(0,.5))-shape(p-float2(0,.5))); n/=max(length(n),1e-4); float3 c=0;
          [branch] if(g>.002){ float m=1-saturate(-d/(15*E.x)); float3 b=behind(p-n*26*E.x*(1-sqrt(saturate(1-m*m))),0); b=lerp(dot(b,lw),b,1.25)*.74; c=b*g+g*.62*shine(n)*saturate(1-abs(d+.8)/.95); }
          float2 q=p-float2(0,5*E.x); float s=rbox(q,A,B.y); if(T.z>0) s=melt(s,rbox(q,T,B.z),B.w); float dark=D.x*exp(-pow(max(s,0)/(17*E.x),2)*2)*(1-cov); return float4(saturate(c)*cov,cov+dark)*B.x; }

        // A picture on a card that may stand at an angle. U, F, D (xyz): turn a pixel into a place on the card; their w: colour of the frame; A: size of the card, corner, reach of the shadow; T: which part of the picture; B: strength, shadow, frame, brightness; E.x: how far the shadow falls
        float box(float2 p){ float2 h=A.xy*.5, e=abs(p-h)-h+A.z; return length(max(e,0))+min(max(e.x,e.y),0)-A.z; }
        float4 pane(V i):SV_Target{
          float3 q=float3(i.q,1); float w=dot(D.xyz,q); float2 u=float2(dot(U.xyz,q),dot(F.xyz,q))/w, p=u*A.xy; float d=box(p), g=max(length(float2(ddx(d),ddy(d))),1e-4);
          float4 c=X0.Sample(Q,lerp(T.xy,T.zw,saturate(u)))*saturate(.5-d/g); c.rgb*=B.w; if(B.z>0){ float o=saturate(.5+d/g)*saturate(.5-(d-B.z)/g)*(1-c.a); c+=float4(U.w,F.w,D.w,1)*o; }
          c.a+=B.y*exp(-pow(max(box(p-float2(0,E.x))+A.w*.25,0)/A.w,2)*2)*(1-c.a); return w>0?c*B.x:0; }
        """;

    static byte[] Compile(string entry, string kind) { if (Compiler.Compile(Hlsl, entry, "look", kind, out Blob b, out Blob err).Failure) throw new Exception(err?.AsString() ?? "shader " + entry); return b.AsBytes(); }

    public static void Start()
    {
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport, null, out Dev, out Ctx).CheckError();
        using (var mt = Ctx.QueryInterface<ID3D11Multithread>()) mt.SetMultithreadProtected(true); // the picture behind the glass is delivered from another thread
        using (var q = Dev.QueryInterface<IDXGIDevice1>()) q.MaximumFrameLatency = 16; // all our windows share this queue; if it is short, one waits for the other
        var x = Dev.QueryInterface<IDXGIDevice>(); Card = x.GetAdapter().Description.Description; fac = x.GetAdapter().GetParent<IDXGIFactory2>(); comp = DComp.DCompositionCreateDevice<IDCompositionDevice>(x);
        f2 = D2D1.D2D1CreateFactory<ID2D1Factory1>(); soft = f2.CreateStrokeStyle(new StrokeStyleProperties1 { StartCap = CapStyle.Round, EndCap = CapStyle.Round, DashCap = CapStyle.Round, LineJoin = LineJoin.Round, MiterLimit = 4 }); D = f2.CreateDevice(x).CreateDeviceContext(DeviceContextOptions.None); brush = D.CreateSolidColorBrush(new Color4(1, 1, 1)); D.TextAntialiasMode = Vortice.Direct2D1.TextAntialiasMode.Grayscale;
        dw = DWrite.DWriteCreateFactory<IDWriteFactory5>(); IDWriteFontSetBuilder1 set = dw.CreateFontSetBuilder(); foreach (var f in new[] { "Inter.ttf", "Symbols.ttf" }) set.AddFontFile(dw.CreateFontFileReference(Path.Combine(AppContext.BaseDirectory, "assets", f))); fonts = dw.CreateFontCollectionFromFontSet(set.CreateFontSet());
        vs = Dev.CreateVertexShader(Compile("vs", "vs_5_0")); psCopy = Dev.CreatePixelShader(Compile("copy", "ps_5_0")); psBlur = Dev.CreatePixelShader(Compile("blur", "ps_5_0")); psGlass = Dev.CreatePixelShader(Compile("glass", "ps_5_0")); psIcon = Dev.CreatePixelShader(Compile("icon", "ps_5_0")); psSuck = Dev.CreatePixelShader(Compile("suck", "ps_5_0")); psPane = Dev.CreatePixelShader(Compile("pane", "ps_5_0")); psIsle = Dev.CreatePixelShader(Compile("isle", "ps_5_0"));
        cb = Dev.CreateBuffer((uint)sizeof(Con), BindFlags.ConstantBuffer); lin = Dev.CreateSamplerState(SamplerDescription.LinearClamp); mip = Dev.CreateSamplerState(new SamplerDescription(D11.Filter.Anisotropic, TextureAddressMode.Clamp, TextureAddressMode.Clamp, TextureAddressMode.Clamp, -.6f, 8, ComparisonFunction.Never, 0, float.MaxValue));
        over = Dev.CreateBlendState(new D11.BlendDescription(D11.Blend.One, D11.Blend.InverseSourceAlpha)); rast = Dev.CreateRasterizerState(new RasterizerDescription(CullMode.None, D11.FillMode.Solid) { ScissorEnable = true });
    }

    // ---- textures ----
    public static Tex Target(int w, int h)
    {
        var t = new Tex { W = w, H = h, T = Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 1, BindFlags.RenderTarget | BindFlags.ShaderResource)) }; t.R = Dev.CreateRenderTargetView(t.T); t.S = Dev.CreateShaderResourceView(t.T); return t;
    }
    /// A picture with smaller copies of itself, so it stays sharp at every size.
    public static Tex Picture<T>(T[] px, int w, int h, Format f = Format.B8G8R8A8_UNorm) where T : unmanaged
    {
        var t = new Tex { W = w, H = h, T = Dev.CreateTexture2D(new Texture2DDescription(f, (uint)w, (uint)h, 1, 0, BindFlags.RenderTarget | BindFlags.ShaderResource, miscFlags: ResourceOptionFlags.GenerateMips)) }; t.S = Dev.CreateShaderResourceView(t.T);
        fixed (T* p = px) Ctx.UpdateSubresource(t.T, 0, null, (IntPtr)p, (uint)(px.Length / h * sizeof(T)), 0); Ctx.GenerateMips(t.S); return t;
    }

    /// A copy of a picture, with smaller copies of itself.
    public static Tex Keep(ID3D11ShaderResourceView from, int w, int h)
    {
        var t = new Tex { W = w, H = h, T = Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)w, (uint)h, 1, 0, BindFlags.RenderTarget | BindFlags.ShaderResource, miscFlags: ResourceOptionFlags.GenerateMips)) }; t.R = Dev.CreateRenderTargetView(t.T); t.S = Dev.CreateShaderResourceView(t.T);
        Ctx.ClearRenderTargetView(t.R, new Color4(0, 0, 0, 0)); Paste(t, from, 0, 0, w, h, false); Ctx.OMSetRenderTargets((ID3D11RenderTargetView)null); Ctx.GenerateMips(t.S); return t;
    }

    /// Puts a newer picture into a copy made by Keep.
    public static void Renew(ref Tex t, ID3D11ShaderResourceView from, int w, int h)
    {
        if (t == null || t.W != w || t.H != h) { t?.Dispose(); t = Keep(from, w, h); return; } Paste(t, from, 0, 0, w, h, true); Ctx.OMSetRenderTargets((ID3D11RenderTargetView)null); Ctx.GenerateMips(t.S);
    }

    // ---- windows ----
    public static IDXGISwapChain1 Chain(IntPtr hwnd, int w, int h, out IDCompositionTarget target)
    {
        var sc = fac.CreateSwapChainForComposition(Dev, new SwapChainDescription1((uint)w, (uint)h, Format.B8G8R8A8_UNorm, false, Usage.RenderTargetOutput | Usage.ShaderInput, 2, Scaling.Stretch, SwapEffect.FlipDiscard, Vortice.DXGI.AlphaMode.Premultiplied));
        comp.CreateTargetForHwnd(hwnd, true, out target).CheckError(); using var v = comp.CreateVisual(); v.SetContent(sc); target.SetRoot(v); comp.Commit(); return sc;
    }
    public static ID2D1Bitmap1 Paper(ID3D11Texture2D t) { using var s = t.QueryInterface<IDXGISurface>(); return D.CreateBitmapFromDxgiSurface(s, new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96, BitmapOptions.Target | BitmapOptions.CannotDraw)); }

    public static void Begin(Surface s) { cur = s; Alpha = 1; unit = zoom = s.Z; zx = zy = 0; pivot = default; flat = false; Solid(); Ctx.ClearRenderTargetView(s.Rtv, new Color4(0, 0, 0, 0)); D.Target = s.Bmp; clip = null; }
    public static void End() { Clip(null); if (flat) { D.EndDraw(); flat = false; } D.Target = null; Ctx.OMSetRenderTargets((ID3D11RenderTargetView)null); }

    /// Everything drawn after this is made larger or smaller around a point.
    public static void Zoom(float z, float x, float y) { zoom = z * unit; zx = x * (1 - z) * unit; zy = y * (1 - z) * unit; pivot = new(zx, zy); if (flat) D.Transform = How; }
    static Matrix3x2 How => Matrix3x2.CreateScale(zoom) * Matrix3x2.CreateTranslation(pivot);
    static Vector2 pivot; static RectangleF? clip; static bool clipped;
    public static void Clip(RectangleF? r) { if (clipped) { D.PopAxisAlignedClip(); clipped = false; } clip = r; if (flat && r != null) PushClip(); if (!flat) Scissor(); }
    static void PushClip() { var r = clip.Value; D.PushAxisAlignedClip(new Vortice.RawRectF(r.Left, r.Top, r.Right, r.Bottom), AntialiasMode.PerPrimitive); clipped = true; }
    static void Scissor() { if (clip is { } r) Ctx.RSSetScissorRect((int)(r.X * zoom + zx), (int)(r.Y * zoom + zy), (int)(r.Width * zoom), (int)(r.Height * zoom)); else Ctx.RSSetScissorRect(0, 0, cur.PW, cur.PH); }

    static void Solid()
    {
        if (flat) { if (clipped) { D.PopAxisAlignedClip(); clipped = false; } D.EndDraw(); flat = false; }
        Common(cur.Rtv, cur.PW, cur.PH); Scissor();
    }
    static void Common(ID3D11RenderTargetView rt, int w, int h)
    {
        Ctx.OMSetRenderTargets(rt); Ctx.RSSetViewport(0, 0, w, h); Ctx.RSSetState(rast); Ctx.RSSetScissorRect(0, 0, w, h); Ctx.OMSetBlendState(over); Ctx.IASetPrimitiveTopology(PrimitiveTopology.TriangleStrip); Ctx.IASetInputLayout(null);
        Ctx.VSSetShader(vs); Ctx.VSSetConstantBuffer(0, cb); Ctx.PSSetConstantBuffer(0, cb); Ctx.PSSetSampler(0, lin); Ctx.PSSetSampler(1, mip);
    }
    static void Shade(ID3D11PixelShader ps, in Con c, ID3D11ShaderResourceView a, ID3D11ShaderResourceView b = null, ID3D11ShaderResourceView e = null, ID3D11ShaderResourceView f = null)
    {
        Ctx.UpdateSubresource(in c, cb); Ctx.PSSetShader(ps); Ctx.PSSetShaderResource(0, a); Ctx.PSSetShaderResource(1, b); Ctx.PSSetShaderResource(2, e); Ctx.PSSetShaderResource(3, f); Ctx.Draw(4, 0);
    }
    static ID2D1DeviceContext Flat() { if (!flat) { D.BeginDraw(); flat = true; D.Transform = How; if (clip != null) PushClip(); } return D; }

    // ---- the picture behind the glass ----
    /// Paints part of a captured picture into a texture. x, y = where its top left corner goes.
    public static void Paste(Tex to, ID3D11ShaderResourceView from, float x, float y, float w, float h, bool solid, float u0 = 0, float v0 = 0, float u1 = 1, float v1 = 1)
    {
        Common(to.R, to.W, to.H); Shade(psCopy, new Con { R = new(x, y, w, h), S = new(to.W, to.H, 0, 0), U = new(u0, v0, u1, v1), A = new(solid ? 1 : 0, 0, 0, 0), B = new(1, 0, 0, 0) }, from);
    }
    public static void Blur(Tex full, Tex a, Tex b, float sigma, Vector4 edge)
    {
        float s = Math.Max(sigma / 2, .3f); var c = new Con { R = new(0, 0, a.W, a.H), S = new(a.W, a.H, 0, 0), U = new(0, 0, 1, 1), A = new(s, 0, 2f / full.W, 0), T = edge };
        Common(a.R, a.W, a.H); Shade(psBlur, c, full.S); Common(b.R, b.W, b.H); c.A = new(s, 0, 0, 1f / a.H); Shade(psBlur, c, a.S);
    }

    // ---- shapes ----
    /// Apple's corners: turns a normal corner radius into the reach and the power of the curve.
    static (float r, float k) Corner(float r, float w, float h) { float m = Math.Min(w, h) / 2; if (r <= .01f) return (.01f, 2); r = Math.Min(r, m); float R = Math.Min(r * 1.53f, m); return (R, -1 / MathF.Log2(1 - .2929f * r / R)); }

    public static void Glass(float x, float y, float w, float h, float r, in Glass g, float alpha = 1)
    {
        alpha *= Alpha; if (alpha <= .002f || w < 1 || h < 1) return; Solid(); x = x * zoom + zx; y = y * zoom + zy; w *= zoom; h *= zoom; var (R, k) = Corner(r * zoom, w, h); float bez = Math.Min(g.Bezel * unit, Math.Min(w, h) * .5f);
        Shade(psGlass, new Con { R = new(x, y, w, h), S = new(cur.PW, cur.PH, cur.Mg, 0), A = new(R, bez, g.Bend * bez / g.Bezel, g.Sharp), T = new(g.Tint, g.TintA), B = new(alpha, g.Sat, g.Rim, g.Shadow), E = new(0, 0, k, g.Shadow > 0 ? 44 * unit : 3), F = new(6 * unit, 26 * unit, g.Light, g.Fade * unit), U = cur.Scene.Edge }, cur.Scene.Full.S, cur.Scene.Soft.S);
    }

    /// The dark shape of the island, and of the small one beside it if b is wider than 0. clear = how far it is glass between the heights y0 and y1; hang = it melts into the edge of the screen.
    public static void Isle((float x, float y, float w, float h) a, float ra, (float x, float y, float w, float h) b, float rb, float y0, float y1, float clear, float hang, float shadow, float alpha = 1)
    {
        alpha *= Alpha; if (alpha <= .002f || a.w < 1) return; Solid(); float l = b.w > 0 ? Math.Min(a.x, b.x) : a.x, r = b.w > 0 ? Math.Max(a.x + a.w, b.x + b.w) : a.x + a.w, t = a.y, o = b.w > 0 ? Math.Max(a.y + a.h, b.y + b.h) : a.y + a.h; Vector4 Px((float x, float y, float w, float h) q) => new(q.x * unit, q.y * unit, q.w * unit, q.h * unit); float more = 44 * unit;
        Shade(psIsle, new Con { R = new(l * unit, t * unit, (r - l) * unit, (o - t) * unit), S = new(cur.PW, cur.PH, cur.Mg, 0), E = new(unit, 0, 0, more), A = Px(a), T = b.w > 0 ? Px(b) : default, B = new(alpha, Math.Min(ra, Math.Min(a.w, a.h) / 2) * unit, Math.Min(rb, Math.Min(b.w, b.h) / 2) * unit, 11 * unit), F = new(y0 * unit, Math.Max(y1, y0 + 1) * unit, clear, hang * unit), D = new(shadow, 0, 0, 0), U = cur.Scene?.Edge ?? default }, cur.Scene?.Full?.S, cur.Scene?.Soft?.S);
    }
    /// An app icon in the chosen style, or any other picture with rounded corners (style 0).
    public static void Icon(Art a, float x, float y, float s, float round, IconLook look, float press = 0, float alpha = 1, bool shadow = true, bool free = false)
    {
        alpha *= Alpha; if (a?.Pic == null || alpha <= .002f || s < 1) return; Solid(); x = x * zoom + zx; y = y * zoom + zy; s *= zoom; if (!free && zoom == unit) { s = MathF.Round(s); x = MathF.Round(x); y = MathF.Round(y); } // edges that lie between two pixels look soft; free = it is moving, and would jerk from pixel to pixel
        var (R, k) = Corner(round * s, s, s); var st = a.Kind == 3 && look.Style == 1 ? 0 : look.Style;
        var tint = st == 2 ? new Vector4(.05f, .05f, .07f, .30f) : new Vector4(Look.Rgb(look.Tint), look.Dark ? 1 : 0);
        Shade(psIcon, new Con { R = new(x, y, s, s), S = new(cur.PW, cur.PH, cur.Mg, 0), A = new(R, st, a.Kind, 0), T = tint, B = new(alpha, a.Kind == 2 ? .74f : a.Kind == 1 || a.Kind == 0 ? a.Zoom : 1, st == 2 ? .55f : .22f, shadow ? .30f : 0), E = new(unit, 0, k, shadow ? 14 * unit : 2), F = new(a.Plate, press), D = a.OnDark, U = cur.Scene?.Edge ?? default }, cur.Scene?.Full?.S, cur.Scene?.Soft?.S, a.Pic.S, a.Mask?.S);
    }
    /// A window on its way into the dock: first its sides bend towards the icon, then it slides down between them. from, to = where it stood and its icon, on the screen.
    public static void Suck(Tex t, RECT from, RECT to, int side, float bend, float slide, float alpha, float shadow)
    {
        Solid(); var way = side == 0 ? new Vector2(0, 1) : new Vector2(side == 1 ? -1 : 1, 0); bool up = way.X == 0; (float a, float b) Along(RECT r) { float lo = up ? r.T : r.L, hi = up ? r.B : r.R; return way.X + way.Y > 0 ? (lo, hi) : (-hi, -lo); }
        var (w0, w1) = Along(from); var (i0, i1) = Along(to); if (w0 + w1 > i0 + i1) { way = -way; (w0, w1) = Along(from); (i0, i1) = Along(to); } // it stands past the dock, on another screen
        float go = (i0 - w0) * slide, end = w1 <= i1 ? Math.Min(w1 + go, i1) : w1 + (i1 - w1) * slide; int x = Math.Min(from.L, to.L), y = Math.Min(from.T, to.T);
        Shade(psSuck, new Con { R = new(x - cur.X, y - cur.Y, Math.Max(from.R, to.R) - x, Math.Max(from.B, to.B) - y), S = new(cur.PW, cur.PH, cur.X, cur.Y), E = new(0, 0, 0, 40), A = up ? new(from.L, from.R, to.L, to.R) : new(from.T, from.B, to.T, to.B), T = new(w0 + go, end, w0, i0), F = new(way, bend, shadow), B = new(alpha, 0, 0, 0) }, t.S);
    }
    /// ink: the grey parts of the picture get this colour, the coloured parts stay.
    public static void Image(Tex t, float x, float y, float w, float h, float alpha = 1, Color4? ink = null) { Solid(); Shade(psCopy, new Con { T = ink is { } i ? new(i.R, i.G, i.B, 1) : default, R = new(x * zoom + zx, y * zoom + zy, w * zoom, h * zoom), S = new(cur.PW, cur.PH, 0, 0), U = new(0, 0, 1, 1), B = new(alpha * Alpha, 0, 0, 0) }, t.S); }

    /// A picture as a card whose four corners (top left, top right, bottom right, bottom left) may lie anywhere. w, h = its size, for the round corners. frame = a coloured line around it.
    public static void Pane(ID3D11ShaderResourceView t, ReadOnlySpan<Vector2> at, float w, float h, float round = 0, float alpha = 1, float shadow = 0, float light = 1, Vector4? part = null, Color4? frame = null, float thick = 0, float reach = 30, float fall = 8)
    {
        alpha *= Alpha; if (t == null || alpha <= .002f) return; Solid(); Span<Vector2> p = stackalloc Vector2[4]; Vector2 lo = new(1e9f), hi = new(-1e9f); for (int i = 0; i < 4; i++) { p[i] = at[i] * zoom + new Vector2(zx, zy); lo = Vector2.Min(lo, p[i]); hi = Vector2.Max(hi, p[i]); }
        Vector2 d1 = p[1] - p[2], d2 = p[3] - p[2], s = p[0] - p[1] + p[2] - p[3]; float n = d1.X * d2.Y - d2.X * d1.Y; if (Math.Abs(n) < .01f) return; float g = (s.X * d2.Y - d2.X * s.Y) / n, k = (d1.X * s.Y - s.X * d1.Y) / n; // from the card to the screen, and then turned around
        float a = p[1].X - p[0].X + g * p[1].X, b = p[3].X - p[0].X + k * p[3].X, c = p[0].X, d = p[1].Y - p[0].Y + g * p[1].Y, e = p[3].Y - p[0].Y + k * p[3].Y, f = p[0].Y; var col = frame ?? default;
        Vector3 U = new(e - f * k, c * k - b, b * f - c * e), F = new(f * g - d, a - c * g, c * d - a * f), D3 = new(d * k - e * g, b * g - a * k, a * e - b * d); if (D3.X * (p[0].X + p[2].X) / 2 + D3.Y * (p[0].Y + p[2].Y) / 2 + D3.Z < 0) { U = -U; F = -F; D3 = -D3; }
        Shade(psPane, new Con { R = new(lo, hi.X - lo.X, hi.Y - lo.Y), S = new(cur.PW, cur.PH, 0, 0), E = new(fall, 0, 0, shadow > 0 ? reach * 1.6f * unit : thick * unit + 3), U = new(U, col.R), F = new(F, col.G), D = new(D3, col.B), A = new(w, h, Math.Max(round, .01f), reach), T = part ?? new(0, 0, 1, 1), B = new(alpha, shadow, thick, light) }, t);
    }
    /// A point of the screen in the units of the window that is being drawn, and how many pixels such a unit has.
    public static Vector2 Here(Vector2 p) => new((p.X - cur.X) / unit, (p.Y - cur.Y) / unit); public static float Unit => unit;
    /// The same, flat. The picture is cut so that it fills the box.
    public static void Photo(Tex t, float x, float y, float w, float h, float round, float alpha = 1, float shadow = 0, float high = .5f)
    {
        float cw = Math.Min(1, w / h * t.H / t.W), ch = Math.Min(1, h / w * t.W / t.H), top = (1 - ch) * high; Pane(t.S, [new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h)], w, h, round, alpha, shadow, part: new(.5f - cw / 2, top, .5f + cw / 2, top + ch)); // high = which part of a tall picture is seen: 0 the top, 1 the bottom
    }
    /// Part of a circle; from and to: 0 = at the top, 1 = once around.
    public static void Arc(float x, float y, float r, float from, float to, Color4 c, float thick)
    {
        if (to - from >= .999f) { Circle(x, y, r, c, thick); return; } if (to - from < .002f) to = from + .002f; Vector2 At(float t) => new(x + r * MathF.Sin(t * MathF.Tau), y - r * MathF.Cos(t * MathF.Tau)); using var g = f2.CreatePathGeometry(); using (var s = g.Open()) { s.BeginFigure(At(from), FigureBegin.Hollow); s.AddArc(new ArcSegment { Point = At(to), Size = new(r, r), SweepDirection = SweepDirection.Clockwise, ArcSize = to - from > .5f ? ArcSize.Large : ArcSize.Small }); s.EndFigure(FigureEnd.Open); s.Close(); } Flat().DrawGeometry(g, Br(c), thick, soft);
    }
    /// A line through many points; down = also fill the space between it and this height.
    public static void Curve(ReadOnlySpan<Vector2> p, Color4 c, float thick, float? down = null)
    {
        if (p.Length < 2) return; using var g = f2.CreatePathGeometry(); using (var s = g.Open()) { if (down is { } y) { s.BeginFigure(new(p[0].X, y), FigureBegin.Filled); foreach (var q in p) s.AddLine(q); s.AddLine(new(p[^1].X, y)); s.EndFigure(FigureEnd.Closed); } else { s.BeginFigure(p[0], FigureBegin.Hollow); foreach (var q in p[1..]) s.AddLine(q); s.EndFigure(FigureEnd.Open); } s.Close(); }
        if (down != null) Flat().FillGeometry(g, Br(c)); else Flat().DrawGeometry(g, Br(c), thick, soft);
    }

    /// Text that runs around a point, r away from it; turn = where its middle is, 0 = at the top. low = it stands on its head there, so that it can be read from below.
    public static void Arch(string s, float x, float y, float r, float turn, float size, Color4 c, int weight, bool low)
    {
        if (s.Length > 26) s = s[..25].TrimEnd() + "…"; float gap = size * .10f, all = s.Sum(ch => Wide(ch == ' ' ? "i" : ch.ToString(), size, weight) + gap); var d = Flat(); float at = -all / 2; foreach (var ch in s) { float w = Wide(ch == ' ' ? "i" : ch.ToString(), size, weight) + gap, a = turn + (low ? -1 : 1) * (at + w / 2) / r; at += w; if (ch == ' ') continue; float px = x + r * MathF.Sin(a), py = y - r * MathF.Cos(a); d.Transform = Matrix3x2.CreateRotation(low ? a + MathF.PI : a, new Vector2(px, py)) * How; Text(ch.ToString(), px, py, size, c, weight, 0); } d.Transform = How;
    }
    /// Until Unmask everything flat is only seen inside this box with round corners.
    public static void Mask(float x, float y, float w, float h, float r) { var d = Flat(); mask?.Dispose(); mask = f2.CreateRoundedRectangleGeometry(RR(x, y, w, h, r)); d.PushLayer(new LayerParameters1 { ContentBounds = new Vortice.RawRectF(x, y, x + w, y + h), GeometricMask = mask, MaskAntialiasMode = AntialiasMode.PerPrimitive, MaskTransform = Matrix3x2.Identity, Opacity = 1 }, null); }
    public static void Unmask() => D.PopLayer(); static ID2D1Geometry mask;
    /// A filled shape whose colour changes between two heights.
    public static void Flood(ReadOnlySpan<Vector2> p, Color4 top, Color4 low, float y0, float y1)
    {
        using var g = f2.CreatePathGeometry(); using (var s = g.Open()) { s.BeginFigure(p[0], FigureBegin.Filled); foreach (var q in p[1..]) s.AddLine(q); s.EndFigure(FigureEnd.Closed); s.Close(); } var d = Flat(); using var stops = d.CreateGradientStopCollection([new GradientStop(0, top), new GradientStop(1, low)]); using var b = d.CreateLinearGradientBrush(new LinearGradientBrushProperties(new(0, y0), new(0, y1)), stops); b.Opacity = Alpha; d.FillGeometry(g, b);
    }
    static IDWriteTextFormat serif; static string serifOf = "";
    /// Large numbers of glass: the desktop shines through them, blurred and brighter, with light on their upper edges. behind = there is a picture of the desktop for this window.
    public static void GlassText(string s, float x, float y, float size, bool behind)
    {
        if (serif == null) { using var all = dw.GetSystemFontCollection(false); serifOf = new[] { "Sitka Display", "Sitka Banner", "Cambria", "Georgia" }.FirstOrDefault(n => all.FindFamilyName(n, out _)) ?? "Times New Roman"; serif = dw.CreateTextFormat(serifOf, null, FontWeight.SemiBold, FontStyle.Normal, FontStretch.Normal, size, "en-us"); serif.WordWrapping = WordWrapping.NoWrap; }
        using var l = dw.CreateTextLayout(s, serif, 4000, 400); using (var even = dw.CreateTypography()) { even.AddFontFeature(new FontFeature { NameTag = FontFeatureTag.LiningFigures, Parameter = 1 }); l.SetTypography(even, new TextRange(0, (uint)s.Length)); } var m = l.Metrics; /* all numbers of the same height */ var at = new Vector2(x - m.Width / 2, y - m.Height / 2); var d = Flat(); void Once(ID2D1Brush b, float dx, float dy) => d.DrawTextLayout(at + new Vector2(dx, dy), l, b, DrawTextOptions.None); Once(Br(Look.Gray(0, .20f)), 0, 2.2f); Once(Br(Look.Gray(0, .10f)), 0, 4.5f); Once(Br(Look.Gray(1, .75f)), -.5f, -.9f);
        if (behind && cur.Scene?.Soft != null) { using var surf = cur.Scene.Soft.T.QueryInterface<IDXGISurface>(); using var bmp = d.CreateBitmapFromDxgiSurface(surf, new BitmapProperties1(new PixelFormat(Format.B8G8R8A8_UNorm, Vortice.DCommon.AlphaMode.Ignore), 96, 96, BitmapOptions.None)); using var b = d.CreateBitmapBrush(bmp); b.Transform = Matrix3x2.CreateScale((cur.PW + 2f * cur.Mg) / cur.Scene.Soft.W / unit, (cur.PH + 2f * cur.Mg) / cur.Scene.Soft.H / unit) * Matrix3x2.CreateTranslation(-cur.Mg / unit, -cur.Mg / unit); b.Opacity = Alpha; Once(b, 0, 0); }
        using var stops = d.CreateGradientStopCollection([new GradientStop(0, Look.Gray(1, .90f)), new GradientStop(.5f, Look.Gray(1, .52f)), new GradientStop(1, Look.Gray(1, .34f))]); using var g = d.CreateLinearGradientBrush(new LinearGradientBrushProperties(new(x - m.Width / 2, y - size * .42f), new(x + m.Width / 2, y + size * .42f)), stops); g.Opacity = Alpha; Once(g, 0, 0);
    }
    /// A filled shape with these corners.
    public static void Shape(ReadOnlySpan<Vector2> p, Color4 c) { using var g = f2.CreatePathGeometry(); using (var s = g.Open()) { s.BeginFigure(p[0], FigureBegin.Filled); foreach (var q in p[1..]) s.AddLine(q); s.EndFigure(FigureEnd.Closed); s.Close(); } Flat().FillGeometry(g, Br(c)); }

    static ID2D1SolidColorBrush Br(Color4 c) { brush.Color = new Color4(c.R, c.G, c.B, c.A * Alpha); return brush; }
    static RoundedRectangle RR(float x, float y, float w, float h, float r) => new(new RectangleF(x, y, w, h), Math.Min(r, Math.Min(w, h) / 2), Math.Min(r, Math.Min(w, h) / 2));
    public static void Box(float x, float y, float w, float h, float r, Color4 c) { if (c.A > .002f && w > 0 && h > 0) Flat().FillRoundedRectangle(RR(x, y, w, h, r), Br(c)); }
    public static void Ring(float x, float y, float w, float h, float r, Color4 c, float thick = 1) => Flat().DrawRoundedRectangle(RR(x + thick / 2, y + thick / 2, w - thick, h - thick, r - thick / 2), Br(c), thick);
    public static void Dot(float x, float y, float r, Color4 c) => Flat().FillEllipse(new Ellipse(new Vector2(x, y), r, r), Br(c));
    public static void Circle(float x, float y, float r, Color4 c, float thick = 1) => Flat().DrawEllipse(new Ellipse(new Vector2(x, y), r, r), Br(c), thick);
    public static void Line(float x0, float y0, float x1, float y1, Color4 c, float thick = 1, bool round = false) => Flat().DrawLine(new Vector2(x0, y0), new Vector2(x1, y1), Br(c), thick, round ? soft : null);
    /// A box whose colour changes from top to bottom, or from left to right.
    public static void Fall(float x, float y, float w, float h, float r, Color4 top, Color4 low, bool side = false)
    {
        var d = Flat(); using var s = d.CreateGradientStopCollection([new GradientStop(0, top), new GradientStop(1, low)]); using var b = d.CreateLinearGradientBrush(new LinearGradientBrushProperties(new(x, y), side ? new(x + w, y) : new(x, y + h)), s); b.Opacity = Alpha; d.FillRoundedRectangle(RR(x, y, w, h, r), b);
    }

    // ---- text ----
    static readonly Dictionary<(float, int, bool), IDWriteTextFormat> formats = new(); static readonly Dictionary<(string, float, int, float, bool), (IDWriteTextLayout l, float w, float h)> texts = new();
    static IDWriteTextFormat Style(float size, int weight, bool sym = false) { if (!formats.TryGetValue((size, weight, sym), out var f)) { formats[(size, weight, sym)] = f = dw.CreateTextFormat(sym ? "Framework7 Icons" : "Inter", fonts, (FontWeight)weight, FontStyle.Normal, FontStretch.Normal, size, "en-us"); f.WordWrapping = WordWrapping.NoWrap; } return f; }
    static (IDWriteTextLayout l, float w, float h) Lay(string s, float size, int weight, float max, bool sym = false)
    {
        var key = (s, size, weight, max, sym); if (texts.TryGetValue(key, out var v)) return v; if (texts.Count > 600) { foreach (var o in texts.Values) o.l.Dispose(); texts.Clear(); }
        var f = Style(size, weight, sym); var l = dw.CreateTextLayout(s, f, max > 0 ? max : 4000, 400); if (max > 0) { using var dots = dw.CreateEllipsisTrimmingSign(f); l.SetTrimming(new Trimming { Granularity = TrimmingGranularity.Character }, dots); } var m = l.Metrics; return texts[key] = (l, m.Width, m.Height);
    }
    public static float Wide(string s, float size, int weight = 400) => Lay(s, size, weight, 0).w;
    /// Text that goes on in the next line when w is full. A short first line is the title.
    public static IDWriteTextLayout Page(string s, float size, float w)
    {
        var l = dw.CreateTextLayout(s, Style(size, 400), w, 1e6f); l.WordWrapping = WordWrapping.Wrap; l.SetLineSpacing(LineSpacingMethod.Uniform, size * Spread, size * 1.08f); int first = s.IndexOf('\n') is var n && n < 0 ? s.Length : n; if (first <= 60) l.SetFontWeight(FontWeight.SemiBold, new TextRange(0, (uint)first)); return l;
    }
    public const float Spread = 1.4f;
    public static void Page(IDWriteTextLayout l, float x, float y, Color4 c) => Flat().DrawTextLayout(new Vector2(x, y), l, Br(c), DrawTextOptions.EnableColorFont);
    /// y = the middle of the line. align: -1 starts at x, 0 is centred on x, 1 ends at x.
    public static void Text(string s, float x, float y, float size, Color4 c, int weight = 400, int align = -1, float max = 0)
    {
        if (string.IsNullOrEmpty(s) || c.A * Alpha < .004f) return; var (l, w, h) = Lay(s, size, weight, max); if (max > 0) w = Math.Min(w, max); Flat().DrawTextLayout(new Vector2(align < 0 ? x : align == 0 ? x - w / 2 : x - w, y - h / 2), l, Br(c), DrawTextOptions.EnableColorFont);
    }
    public static void Sym(string name, float x, float y, float size, Color4 c, float grow = 1) { var (l, w, h) = Lay(name, size, 400, 0, true); var d = Flat(); if (grow != 1) d.Transform = Matrix3x2.CreateScale(grow, new Vector2(x, y)) * How; d.DrawTextLayout(new Vector2(x - w / 2, y - h / 2), l, Br(c), DrawTextOptions.None); if (grow != 1) d.Transform = How; }

    /// Saves what a window shows, on top of the desktop picture behind it (only for checking).
    public static void Shot(Surface s, string file, params Surface[] over)
    {
        var t = Target(s.PW, s.PH); Desk.Paint(t, s.X, s.Y, 1); foreach (var o in over.Prepend(s)) using (var from = Dev.CreateShaderResourceView(o.Back)) Paste(t, from, o.X - s.X, o.Y - s.Y, o.PW, o.PH, false);
        using var st = Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, (uint)s.PW, (uint)s.PH, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); Ctx.CopyResource(st, t.T); var m = Ctx.Map(st, 0, MapMode.Read);
        using var b = new System.Drawing.Bitmap(s.PW, s.PH, (int)m.RowPitch, System.Drawing.Imaging.PixelFormat.Format32bppRgb, m.DataPointer); b.Save(file, ImageFormat.Png); Ctx.Unmap(st, 0); t.Dispose();
    }

    static Tex small; static ID3D11Texture2D smallRead;
    /// A picture of 48 x 27 pixels, painted by someone else, in the normal memory.
    public static byte[] Small(Action<Tex> paint)
    {
        const int w = 48, h = 27; small ??= Target(w, h); smallRead ??= Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, w, h, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); paint(small); Ctx.OMSetRenderTargets((ID3D11RenderTargetView)null); Ctx.CopyResource(smallRead, small.T); var m = Ctx.Map(smallRead, 0, MapMode.Read); var r = new byte[w * h * 4]; for (int y = 0; y < h; y++) new Span<byte>((byte*)m.DataPointer + y * m.RowPitch, w * 4).CopyTo(r.AsSpan(y * w * 4)); Ctx.Unmap(smallRead, 0); return r;
    }
    static Tex tiny; static ID3D11Texture2D tinyRead;
    /// How bright the desktop picture is in a part of the screen, 0 to 1.
    public static float Luma(Action<Tex> paint)
    {
        tiny ??= Target(64, 8); tinyRead ??= Dev.CreateTexture2D(new Texture2DDescription(Format.B8G8R8A8_UNorm, 64, 8, 1, 1, BindFlags.None, ResourceUsage.Staging, CpuAccessFlags.Read)); paint(tiny); Ctx.CopyResource(tinyRead, tiny.T); var m = Ctx.Map(tinyRead, 0, MapMode.Read); float t = 0;
        for (int y = 0; y < 8; y++) { var p = (byte*)m.DataPointer + y * m.RowPitch; for (int x = 0; x < 64; x++) t += p[x * 4 + 2] * .299f + p[x * 4 + 1] * .587f + p[x * 4] * .114f; } Ctx.Unmap(tinyRead, 0); return t / 512 / 255;
    }
}

/// A weight on a spring: moves to where it should be, and keeps its speed when the goal changes halfway.
struct Spring
{
    public float X, V;
    /// time = how long one swing takes, damp = 1 stops without swinging past. Returns false once it is there.
    public bool To(float goal, float dt, float time = .32f, float damp = 1)
    {
        float w = 6.2832f / time, x = X - goal;
        if (damp >= .999f) { float a = V + w * x, e = MathF.Exp(-w * dt); X = goal + (x + a * dt) * e; V = (V - w * a * dt) * e; }
        else { float z = damp * w, q = w * MathF.Sqrt(1 - damp * damp), e = MathF.Exp(-z * dt), c = MathF.Cos(q * dt), s = MathF.Sin(q * dt), b = (V + z * x) / q; X = goal + e * (x * c + b * s); V = e * ((b * q - z * x) * c - (x * q + z * b) * s); }
        if (Math.Abs(X - goal) < .0015f && Math.Abs(V) < .02f) { X = goal; V = 0; return false; } return true;
    }
}
