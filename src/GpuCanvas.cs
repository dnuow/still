using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Hardware-accelerated Direct2D (d2d1.dll) viewer canvas with zero external dependencies.
// Uploads the active Bitmap once to GPU VRAM and renders pan/zoom/glow/animations at full monitor refresh rate.
internal sealed class GpuCanvas:Control {
    static readonly Guid IID_ID2D1Factory=new Guid("06152247-6f50-465a-9245-118bfd3b6007");
    const uint DXGI_FORMAT_B8G8R8A8_UNORM=87;
    const uint D2D1_ALPHA_MODE_PREMULTIPLIED=1;
    const uint D2D1_PRESENT_OPTIONS_IMMEDIATELY=2;

    [StructLayout(LayoutKind.Sequential)]struct D2D1_PIXEL_FORMAT{public uint format,alphaMode;}
    [StructLayout(LayoutKind.Sequential)]struct D2D1_RENDER_TARGET_PROPERTIES{
        public uint type;public D2D1_PIXEL_FORMAT pixelFormat;public float dpiX,dpiY;public uint usage,minLevel;
    }
    [StructLayout(LayoutKind.Sequential)]struct D2D1_SIZE_U{public uint width,height;}
    [StructLayout(LayoutKind.Sequential)]struct D2D1_HWND_RENDER_TARGET_PROPERTIES{
        public IntPtr hwnd;public D2D1_SIZE_U pixelSize;public uint presentOptions;
    }
    [StructLayout(LayoutKind.Sequential)]struct D2D1_BITMAP_PROPERTIES{
        public D2D1_PIXEL_FORMAT pixelFormat;public float dpiX,dpiY;
    }
    [StructLayout(LayoutKind.Sequential)]struct D2D1_COLOR_F{public float r,g,b,a;}
    [StructLayout(LayoutKind.Sequential)]struct D2D1_RECT_F{public float left,top,right,bottom;}
    [StructLayout(LayoutKind.Sequential)]struct D2D1_RECT_U{public uint left,top,right,bottom;}

    [DllImport("d2d1.dll")]
    static extern int D2D1CreateFactory(uint factoryType,ref Guid riid,IntPtr options,out IntPtr factory);

    // Explicit COM vtable delegates (x64-safe, avoids fragile full-interface declarations).
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateHwndRenderTargetFn(IntPtr factory,ref D2D1_RENDER_TARGET_PROPERTIES rtProps,ref D2D1_HWND_RENDER_TARGET_PROPERTIES hwndProps,out IntPtr target);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateBitmapFn(IntPtr target,D2D1_SIZE_U size,IntPtr srcData,uint pitch,ref D2D1_BITMAP_PROPERTIES props,out IntPtr bitmap);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CreateSolidColorBrushFn(IntPtr target,ref D2D1_COLOR_F color,IntPtr brushProps,out IntPtr brush);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void FillRectangleFn(IntPtr target,ref D2D1_RECT_F rect,IntPtr brush);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void DrawBitmapFn(IntPtr target,IntPtr bitmap,ref D2D1_RECT_F destRect,float opacity,uint interpMode,IntPtr srcRect);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void ClearFn(IntPtr target,ref D2D1_COLOR_F clearColor);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate void BeginDrawFn(IntPtr target);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int EndDrawFn(IntPtr target,out ulong tag1,out ulong tag2);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int ResizeFn(IntPtr target,ref D2D1_SIZE_U pixelSize);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate int CopyFromMemoryFn(IntPtr bitmap,ref D2D1_RECT_U dstRect,IntPtr srcData,uint pitch);

    static T Slot<T>(IntPtr com,int index) where T:class {
        IntPtr vt=Marshal.ReadIntPtr(com);
        return Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(vt,index*IntPtr.Size),typeof(T)) as T;
    }
    static void ReleaseCom(ref IntPtr p){
        if(p!=IntPtr.Zero){Marshal.Release(p);p=IntPtr.Zero;}
    }

    IntPtr factory,target,photoTex,glowTex,shadeBrush;
    Bitmap cachedPhoto,cachedGlow;
    int cachedPhotoVer=-1,cachedGlowStrength=-1,texW,texH;
    int lastW,lastH;
    bool failed;

    public bool Active{get{return !failed;}}
    public Action<GpuCanvas> OnRender;

    public GpuCanvas(){
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        TabStop=false;
        Visible=false;
    }
    protected override void WndProc(ref Message m){
        // Completely click-through: all mouse/wheel/drag input goes directly to Still.
        if(m.Msg==0x84){m.Result=(IntPtr)(-1);return;}
        base.WndProc(ref m);
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        if(OnRender!=null)OnRender(this);
    }
    bool EnsureDevice(){
        if(failed||!IsHandleCreated||Width<=0||Height<=0)return false;
        try{
            if(factory==IntPtr.Zero){
                Guid iid=IID_ID2D1Factory;
                if(D2D1CreateFactory(0,ref iid,IntPtr.Zero,out factory)!=0){failed=true;return false;}
            }
            if(target==IntPtr.Zero){
                var rt=new D2D1_RENDER_TARGET_PROPERTIES{
                    type=0, // DEFAULT (hardware preferred, WARP fallback)
                    pixelFormat=new D2D1_PIXEL_FORMAT{format=DXGI_FORMAT_B8G8R8A8_UNORM,alphaMode=D2D1_ALPHA_MODE_PREMULTIPLIED},
                    dpiX=96,dpiY=96
                };
                var hp=new D2D1_HWND_RENDER_TARGET_PROPERTIES{
                    hwnd=Handle,
                    pixelSize=new D2D1_SIZE_U{width=(uint)Width,height=(uint)Height},
                    presentOptions=D2D1_PRESENT_OPTIONS_IMMEDIATELY
                };
                // ID2D1Factory::CreateHwndRenderTarget is vtable slot 14.
                if(Slot<CreateHwndRenderTargetFn>(factory,14)(factory,ref rt,ref hp,out target)!=0){failed=true;return false;}
                lastW=Width;lastH=Height;
            }else if(lastW!=Width||lastH!=Height){
                var sz=new D2D1_SIZE_U{width=(uint)Width,height=(uint)Height};
                // ID2D1HwndRenderTarget::Resize is vtable slot 58.
                if(Slot<ResizeFn>(target,58)(target,ref sz)!=0){DropDevice();return EnsureDevice();}
                lastW=Width;lastH=Height;
            }
            return true;
        }catch(Exception){failed=true;DropDevice();return false;}
    }
    void DropDevice(){
        ReleaseCom(ref photoTex);ReleaseCom(ref glowTex);ReleaseCom(ref shadeBrush);ReleaseCom(ref target);
        cachedPhoto=null;cachedGlow=null;cachedPhotoVer=-1;cachedGlowStrength=-1;texW=texH=0;
    }
    public void DropTextures(){
        ReleaseCom(ref photoTex);ReleaseCom(ref glowTex);
        cachedPhoto=null;cachedGlow=null;cachedPhotoVer=-1;texW=texH=0;
    }
    IntPtr UploadBitmap(Bitmap src,ref IntPtr existing,ref int ew,ref int eh){
        var bits=src.LockBits(new Rectangle(0,0,src.Width,src.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        try{
            if(existing!=IntPtr.Zero&&ew==src.Width&&eh==src.Height){
                var r=new D2D1_RECT_U{left=0,top=0,right=(uint)src.Width,bottom=(uint)src.Height};
                // ID2D1Bitmap::CopyFromMemory is vtable slot 10.
                if(Slot<CopyFromMemoryFn>(existing,10)(existing,ref r,bits.Scan0,(uint)bits.Stride)==0)return existing;
                ReleaseCom(ref existing);
            }
            ReleaseCom(ref existing);
            var sz=new D2D1_SIZE_U{width=(uint)src.Width,height=(uint)src.Height};
            var bp=new D2D1_BITMAP_PROPERTIES{
                pixelFormat=new D2D1_PIXEL_FORMAT{format=DXGI_FORMAT_B8G8R8A8_UNORM,alphaMode=D2D1_ALPHA_MODE_PREMULTIPLIED},
                dpiX=96,dpiY=96
            };
            // ID2D1RenderTarget::CreateBitmap is vtable slot 4.
            if(Slot<CreateBitmapFn>(target,4)(target,sz,bits.Scan0,(uint)bits.Stride,ref bp,out existing)!=0)return IntPtr.Zero;
            ew=src.Width;eh=src.Height;
            return existing;
        }finally{src.UnlockBits(bits);}
    }
    public bool RenderPhoto(Bitmap photo,int photoVersion,Rectangle pictureInParent,Rectangle screenBounds,Color bgColor,Bitmap glow,int glowStrength,bool nearest){
        if(!EnsureDevice()||photo==null)return false;
        try{
            if(!ReferenceEquals(cachedPhoto,photo)||cachedPhotoVer!=photoVersion){
                if(UploadBitmap(photo,ref photoTex,ref texW,ref texH)==IntPtr.Zero)return false;
                cachedPhoto=photo;cachedPhotoVer=photoVersion;
            }
            if(glow!=null){
                if(!ReferenceEquals(cachedGlow,glow)){
                    int gw=0,gh=0;
                    UploadBitmap(glow,ref glowTex,ref gw,ref gh);
                    cachedGlow=glow;
                }
            }else if(glowTex!=IntPtr.Zero){ReleaseCom(ref glowTex);cachedGlow=null;}

            // ID2D1RenderTarget::BeginDraw = slot 48, Clear = slot 47, DrawBitmap = slot 26, FillRectangle = slot 17, EndDraw = slot 49.
            Slot<BeginDrawFn>(target,48)(target);
            var clear=new D2D1_COLOR_F{r=bgColor.R/255f,g=bgColor.G/255f,b=bgColor.B/255f,a=1f};
            Slot<ClearFn>(target,47)(target,ref clear);

            if(glowTex!=IntPtr.Zero){
                var fullRect=new D2D1_RECT_F{left=0,top=0,right=Width,bottom=Height};
                Slot<DrawBitmapFn>(target,26)(target,glowTex,ref fullRect,1f,1,IntPtr.Zero);
                if(shadeBrush==IntPtr.Zero||cachedGlowStrength!=glowStrength){
                    ReleaseCom(ref shadeBrush);
                    var shade=new D2D1_COLOR_F{r=7/255f,g=9/255f,b=13/255f,a=(255-glowStrength*255/100)/255f};
                    // ID2D1RenderTarget::CreateSolidColorBrush = slot 8.
                    if(Slot<CreateSolidColorBrushFn>(target,8)(target,ref shade,IntPtr.Zero,out shadeBrush)==0)
                        cachedGlowStrength=glowStrength;
                }
                if(shadeBrush!=IntPtr.Zero)Slot<FillRectangleFn>(target,17)(target,ref fullRect,shadeBrush);
            }

            var dst=new D2D1_RECT_F{
                left=pictureInParent.Left-screenBounds.Left,
                top=pictureInParent.Top-screenBounds.Top,
                right=pictureInParent.Right-screenBounds.Left,
                bottom=pictureInParent.Bottom-screenBounds.Top
            };
            Slot<DrawBitmapFn>(target,26)(target,photoTex,ref dst,1f,nearest?0u:1u,IntPtr.Zero);

            ulong t1,t2;
            int hr=Slot<EndDrawFn>(target,49)(target,out t1,out t2);
            if(hr==unchecked((int)0x8899000C)){ // D2DERR_RECREATE_TARGET
                DropDevice();
                return false;
            }
            return hr==0;
        }catch(Exception){
            DropDevice();
            return false;
        }
    }
    protected override void Dispose(bool disposing){
        DropDevice();
        ReleaseCom(ref factory);
        base.Dispose(disposing);
    }
}
