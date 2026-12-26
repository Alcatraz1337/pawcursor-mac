using System;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Sequential)]
internal struct CGPoint
{
    public double X, Y;
    public CGPoint(double x, double y) { X = x; Y = y; }
}

[StructLayout(LayoutKind.Sequential)]
internal struct CGSize
{
    public double Width, Height;
    public CGSize(double w, double h) { Width = w; Height = h; }
}

[StructLayout(LayoutKind.Sequential)]
internal struct CGRect
{
    public double X, Y, Width, Height;
    public CGRect(double x, double y, double w, double h) { X = x; Y = y; Width = w; Height = h; }
    public bool Contains(double x, double y) { return x >= X && y >= Y && x < X + Width && y < Y + Height; }
}

[StructLayout(LayoutKind.Sequential)]
internal struct CGAffine
{
    public double A, B, C, D, Tx, Ty;
}

// Quartz, Core Text, Core Audio and Carbon entry points. All are plain C calls.
internal static unsafe class Mac
{
    const string CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";
    const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    const string CT = "/System/Library/Frameworks/CoreText.framework/CoreText";
    const string IO = "/System/Library/Frameworks/ImageIO.framework/ImageIO";
    const string CA = "/System/Library/Frameworks/CoreAudio.framework/CoreAudio";
    const string Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

    [DllImport(CF)] public static extern void CFRelease(IntPtr o);
    [DllImport(CF)] public static extern IntPtr CFDataCreate(IntPtr alloc, void* bytes, nint length);
    [DllImport(CF, CharSet = CharSet.Unicode)] static extern IntPtr CFStringCreateWithCharacters(IntPtr alloc, string s, nint length);
    [DllImport(CF)] public static extern IntPtr CFDictionaryCreate(IntPtr alloc, IntPtr* keys, IntPtr* values, nint count, IntPtr keyCalls, IntPtr valueCalls);
    [DllImport(CF)] public static extern IntPtr CFAttributedStringCreate(IntPtr alloc, IntPtr text, IntPtr attributes);
    [DllImport(CF)] public static extern double CFAbsoluteTimeGetCurrent();
    [DllImport(CF)] public static extern IntPtr CFRunLoopGetMain();
    [DllImport(CF)] public static extern IntPtr CFRunLoopTimerCreate(IntPtr alloc, double first, double interval, ulong flags, nint order, delegate* unmanaged<IntPtr, IntPtr, void> call, IntPtr context);
    [DllImport(CF)] public static extern void CFRunLoopAddTimer(IntPtr loop, IntPtr timer, IntPtr mode);
    [DllImport(CF)] public static extern void CFRunLoopTimerSetNextFireDate(IntPtr timer, double at);

    [DllImport(CG)] public static extern IntPtr CGColorSpaceCreateDeviceRGB();
    [DllImport(CG)] public static extern IntPtr CGColorSpaceCreateWithName(IntPtr name);
    [DllImport(CG)] public static extern IntPtr CGBitmapContextCreate(IntPtr data, nint w, nint h, nint bits, nint stride, IntPtr space, uint info);
    [DllImport(CG)] public static extern void CGContextRelease(IntPtr c);
    [DllImport(CG)] public static extern void CGContextSaveGState(IntPtr c);
    [DllImport(CG)] public static extern void CGContextRestoreGState(IntPtr c);
    [DllImport(CG)] public static extern CGAffine CGContextGetCTM(IntPtr c);
    [DllImport(CG)] public static extern CGAffine CGAffineTransformInvert(CGAffine m);
    [DllImport(CG)] public static extern void CGContextConcatCTM(IntPtr c, CGAffine m);
    [DllImport(CG)] public static extern void CGContextTranslateCTM(IntPtr c, double x, double y);
    [DllImport(CG)] public static extern void CGContextScaleCTM(IntPtr c, double x, double y);
    [DllImport(CG)] public static extern void CGContextRotateCTM(IntPtr c, double radians);
    [DllImport(CG)] public static extern void CGContextSetRGBFillColor(IntPtr c, double r, double g, double b, double a);
    [DllImport(CG)] public static extern void CGContextSetRGBStrokeColor(IntPtr c, double r, double g, double b, double a);
    [DllImport(CG)] public static extern void CGContextSetLineWidth(IntPtr c, double w);
    [DllImport(CG)] public static extern void CGContextSetLineCap(IntPtr c, int cap);
    [DllImport(CG)] public static extern void CGContextSetLineJoin(IntPtr c, int join);
    [DllImport(CG)] public static extern void CGContextSetLineDash(IntPtr c, double phase, double* lengths, nint count);
    [DllImport(CG)] public static extern void CGContextAddPath(IntPtr c, IntPtr path);
    [DllImport(CG)] public static extern void CGContextEOFillPath(IntPtr c);
    [DllImport(CG)] public static extern void CGContextStrokePath(IntPtr c);
    [DllImport(CG)] public static extern void CGContextEOClip(IntPtr c);
    [DllImport(CG)] public static extern void CGContextFillRect(IntPtr c, CGRect r);
    [DllImport(CG)] public static extern void CGContextStrokeEllipseInRect(IntPtr c, CGRect r);
    [DllImport(CG)] public static extern void CGContextDrawImage(IntPtr c, CGRect r, IntPtr image);
    [DllImport(CG)] public static extern void CGContextSetInterpolationQuality(IntPtr c, int q);
    [DllImport(CG)] public static extern void CGContextSetTextMatrix(IntPtr c, CGAffine m);
    [DllImport(CG)] public static extern void CGContextSetTextPosition(IntPtr c, double x, double y);
    [DllImport(CG)] public static extern IntPtr CGGradientCreateWithColorComponents(IntPtr space, double* parts, double* stops, nint count);
    [DllImport(CG)] public static extern void CGGradientRelease(IntPtr g);
    [DllImport(CG)] public static extern void CGContextDrawLinearGradient(IntPtr c, IntPtr g, CGPoint a, CGPoint b, uint options);
    [DllImport(CG)] public static extern void CGContextDrawRadialGradient(IntPtr c, IntPtr g, CGPoint a, double ra, CGPoint b, double rb, uint options);
    [DllImport(CG)] public static extern IntPtr CGPathCreateMutable();
    [DllImport(CG)] public static extern void CGPathRelease(IntPtr p);
    [DllImport(CG)] public static extern void CGPathMoveToPoint(IntPtr p, IntPtr m, double x, double y);
    [DllImport(CG)] public static extern void CGPathAddLineToPoint(IntPtr p, IntPtr m, double x, double y);
    [DllImport(CG)] public static extern void CGPathAddCurveToPoint(IntPtr p, IntPtr m, double x1, double y1, double x2, double y2, double x, double y);
    [DllImport(CG)] public static extern void CGPathCloseSubpath(IntPtr p);
    [DllImport(CG)] public static extern CGRect CGPathGetBoundingBox(IntPtr p);
    [DllImport(CG)] public static extern IntPtr CGDataProviderCreateWithCFData(IntPtr data);
    [DllImport(CG)] public static extern IntPtr CGImageCreate(nint w, nint h, nint bits, nint pixelBits, nint stride, IntPtr space, uint info, IntPtr provider, IntPtr decode, byte smooth, int intent);
    [DllImport(CG)] public static extern IntPtr CGImageCreateWithImageInRect(IntPtr image, CGRect r);
    [DllImport(CG)] public static extern nint CGImageGetWidth(IntPtr image);
    [DllImport(CG)] public static extern nint CGImageGetHeight(IntPtr image);

    [DllImport(CG)] public static extern uint CGMainDisplayID();
    [DllImport(CG)] public static extern int CGGetActiveDisplayList(uint max, uint* ids, out uint count);
    [DllImport(CG)] public static extern CGRect CGDisplayBounds(uint id);
    [DllImport(CG)] public static extern IntPtr CGDisplayCopyDisplayMode(uint id);
    [DllImport(CG)] public static extern nint CGDisplayModeGetWidth(IntPtr mode);
    [DllImport(CG)] public static extern nint CGDisplayModeGetPixelWidth(IntPtr mode);
    [DllImport(CG)] public static extern int CGWindowLevelForKey(int key);
    [DllImport(CG)] public static extern IntPtr CGEventCreate(IntPtr source);
    [DllImport(CG)] public static extern CGPoint CGEventGetLocation(IntPtr e);
    [DllImport(CG)] public static extern IntPtr CGEventCreateMouseEvent(IntPtr source, int type, CGPoint at, int button);
    [DllImport(CG)] public static extern void CGEventPost(int tap, IntPtr e);
    [DllImport(CG)] public static extern byte CGEventSourceButtonState(int state, int button);
    [DllImport(CG)] public static extern int CGDisplayHideCursor(uint display);
    [DllImport(CG)] public static extern int CGDisplayShowCursor(uint display);

    [DllImport(CT)] public static extern IntPtr CTFontCreateUIFontForLanguage(int kind, double size, IntPtr language);
    [DllImport(CT)] public static extern IntPtr CTLineCreateWithAttributedString(IntPtr s);
    [DllImport(CT)] public static extern IntPtr CTLineCreateTruncatedLine(IntPtr line, double width, int end, IntPtr token);
    [DllImport(CT)] public static extern double CTLineGetTypographicBounds(IntPtr line, out double ascent, out double descent, out double leading);
    [DllImport(CT)] public static extern void CTLineDraw(IntPtr line, IntPtr c);
    [DllImport(CT)] public static extern IntPtr CTTypesetterCreateWithAttributedString(IntPtr s);
    [DllImport(CT)] public static extern nint CTTypesetterSuggestLineBreak(IntPtr t, nint start, double width);
    [DllImport(CT)] public static extern IntPtr CTTypesetterCreateLine(IntPtr t, CFRange range);

    [DllImport(IO)] public static extern IntPtr CGImageSourceCreateWithData(IntPtr data, IntPtr options);
    [DllImport(IO)] public static extern IntPtr CGImageSourceCreateImageAtIndex(IntPtr source, nint index, IntPtr options);
    [DllImport(IO)] public static extern IntPtr CGImageDestinationCreateWithData(IntPtr data, IntPtr type, nint count, IntPtr options);
    [DllImport(IO)] public static extern void CGImageDestinationAddImage(IntPtr d, IntPtr image, IntPtr options);
    [DllImport(IO)] public static extern byte CGImageDestinationFinalize(IntPtr d);
    [DllImport(CF)] public static extern IntPtr CFDataCreateMutable(IntPtr alloc, nint capacity);
    [DllImport(CF)] public static extern nint CFDataGetLength(IntPtr data);
    [DllImport(CF)] public static extern IntPtr CFDataGetBytePtr(IntPtr data);

    [DllImport(CA)] public static extern int AudioObjectGetPropertyData(uint id, ref AudioAddress address, uint qualifierSize, IntPtr qualifier, ref uint size, void* data);

    [DllImport(Carbon)] public static extern IntPtr GetApplicationEventTarget();
    [DllImport(Carbon)] public static extern int InstallEventHandler(IntPtr target, delegate* unmanaged<IntPtr, IntPtr, IntPtr, int> call, uint count, EventKind* kinds, IntPtr user, out IntPtr handler);
    [DllImport(Carbon)] public static extern int RegisterEventHotKey(uint key, uint modifiers, HotKeyId id, IntPtr target, uint options, out IntPtr hotKey);

    [StructLayout(LayoutKind.Sequential)] public struct CFRange { public nint Location, Length; }
    [StructLayout(LayoutKind.Sequential)] public struct AudioAddress { public uint Selector, Scope, Element; }
    [StructLayout(LayoutKind.Sequential)] public struct EventKind { public uint Class, Kind; }
    [StructLayout(LayoutKind.Sequential)] public struct HotKeyId { public uint Signature, Id; }

    // Address of an exported variable, or the value it holds.
    static IntPtr Export(string library, string name) { return NativeLibrary.GetExport(NativeLibrary.Load(library), name); }
    static IntPtr Constant(string library, string name) { return Marshal.ReadIntPtr(Export(library, name)); }

    public static readonly IntPtr KeyCalls = Export(CF, "kCFTypeDictionaryKeyCallBacks");
    public static readonly IntPtr ValueCalls = Export(CF, "kCFTypeDictionaryValueCallBacks");
    public static readonly IntPtr True = Constant(CF, "kCFBooleanTrue");
    public static readonly IntPtr CommonModes = Constant(CF, "kCFRunLoopCommonModes");
    public static readonly IntPtr FontKey = Constant(CT, "kCTFontAttributeName");
    public static readonly IntPtr ContextColorKey = Constant(CT, "kCTForegroundColorFromContextAttributeName");
    public static readonly IntPtr DeviceRgb = CGColorSpaceCreateDeviceRGB();
    public static readonly IntPtr Srgb = CGColorSpaceCreateWithName(Constant(CG, "kCGColorSpaceSRGB"));

    // Premultiplied BGRA in memory, the layout the shared renderer writes.
    public const uint Bgra = (2u << 12) | 2u;

    public static IntPtr String(string s) { return CFStringCreateWithCharacters(IntPtr.Zero, s, s.Length); }

    // Copies the pixels, so the caller may draw the next frame into the same memory.
    public static IntPtr ImageFrom(IntPtr pixels, int w, int h, int stride)
    {
        IntPtr data = CFDataCreate(IntPtr.Zero, (void*)pixels, (nint)stride * h);
        IntPtr provider = CGDataProviderCreateWithCFData(data);
        IntPtr image = CGImageCreate(w, h, 8, 32, stride, Srgb, Bgra, provider, IntPtr.Zero, 1, 0);
        CFRelease(provider);
        CFRelease(data);
        return image;
    }

    public static CGPoint Pointer()
    {
        IntPtr e = CGEventCreate(IntPtr.Zero);
        CGPoint p = CGEventGetLocation(e);
        CFRelease(e);
        return p;
    }

    public struct Display
    {
        public uint Id;
        public CGRect Bounds;
        public float Scale;
    }

    // Bounds are in points with the origin at the top left of the main display.
    public static Display[] Displays()
    {
        uint* ids = stackalloc uint[16];
        uint count;
        if (CGGetActiveDisplayList(16, ids, out count) != 0) count = 0;
        var all = new Display[count];
        for (int i = 0; i < count; i++)
        {
            float scale = 1;
            IntPtr mode = CGDisplayCopyDisplayMode(ids[i]);
            if (mode != IntPtr.Zero)
            {
                scale = Math.Max(1f, (float)CGDisplayModeGetPixelWidth(mode) / Math.Max(1, CGDisplayModeGetWidth(mode)));
                CFRelease(mode);
            }
            all[i] = new Display { Id = ids[i], Bounds = CGDisplayBounds(ids[i]), Scale = scale };
        }
        return all;
    }

    public static Display DisplayAt(CGPoint p, Display[] all)
    {
        foreach (var d in all)
            if (d.Bounds.Contains(p.X, p.Y)) return d;
        return all.Length > 0 ? all[0] : new Display { Bounds = new CGRect(0, 0, 1280, 800), Scale = 1 };
    }

    static uint Code(string s) { return ((uint)s[0] << 24) | ((uint)s[1] << 16) | ((uint)s[2] << 8) | s[3]; }

    // 0...1, or -1 when the output device has no volume control.
    public static float OutputVolume()
    {
        uint device = 0, size = 4;
        var address = new AudioAddress { Selector = Code("dOut"), Scope = Code("glob") };
        if (AudioObjectGetPropertyData(1, ref address, 0, IntPtr.Zero, ref size, &device) != 0 || device == 0) return -1;
        uint muted = 0;
        size = 4;
        address = new AudioAddress { Selector = Code("mute"), Scope = Code("outp") };
        if (AudioObjectGetPropertyData(device, ref address, 0, IntPtr.Zero, ref size, &muted) == 0 && muted != 0) return 0;
        float level = 0;
        size = 4;
        address = new AudioAddress { Selector = Code("vmvc"), Scope = Code("outp") };
        return AudioObjectGetPropertyData(device, ref address, 0, IntPtr.Zero, ref size, &level) == 0 ? level : -1;
    }
}

// The little of the Objective-C runtime that AppKit needs.
internal static unsafe class ObjC
{
    const string Lib = "/usr/lib/libobjc.A.dylib";
    [DllImport(Lib)] static extern IntPtr objc_getClass(string name);
    [DllImport(Lib)] static extern IntPtr sel_registerName(string name);
    [DllImport(Lib)] static extern IntPtr objc_allocateClassPair(IntPtr parent, string name, nint extra);
    [DllImport(Lib)] static extern void objc_registerClassPair(IntPtr cls);
    [DllImport(Lib)] static extern byte class_addMethod(IntPtr cls, IntPtr sel, IntPtr call, string types);
    [DllImport(Lib)] public static extern IntPtr objc_autoreleasePoolPush();
    [DllImport(Lib)] public static extern void objc_autoreleasePoolPop(IntPtr pool);

    static readonly IntPtr lib = NativeLibrary.Load(Lib);
    static readonly IntPtr send = NativeLibrary.GetExport(lib, "objc_msgSend");
    static readonly IntPtr sendRect = RuntimeInformation.ProcessArchitecture == Architecture.X64
        ? NativeLibrary.GetExport(lib, "objc_msgSend_stret") : send;
    static readonly System.Collections.Generic.Dictionary<string, IntPtr> sels = new System.Collections.Generic.Dictionary<string, IntPtr>();

    // Call before anything else: fonts that Core Text makes before AppKit is there crash AppKit later.
    public static void LoadAppKit() { NativeLibrary.Load("/System/Library/Frameworks/AppKit.framework/AppKit"); }

    public static IntPtr Class(string name) { return objc_getClass(name); }
    public static IntPtr Sel(string name)
    {
        lock (sels)
        {
            IntPtr s;
            if (!sels.TryGetValue(name, out s)) sels[name] = s = sel_registerName(name);
            return s;
        }
    }

    public static IntPtr Send(IntPtr o, string m) { return ((delegate* unmanaged<IntPtr, IntPtr, IntPtr>)send)(o, Sel(m)); }
    public static IntPtr Send(IntPtr o, string m, IntPtr a) { return ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr>)send)(o, Sel(m), a); }
    public static IntPtr Send(IntPtr o, string m, IntPtr a, IntPtr b) { return ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, IntPtr, IntPtr>)send)(o, Sel(m), a, b); }
    public static IntPtr Send(IntPtr o, string m, double a) { return ((delegate* unmanaged<IntPtr, IntPtr, double, IntPtr>)send)(o, Sel(m), a); }
    public static IntPtr Send(IntPtr o, string m, bool a) { return ((delegate* unmanaged<IntPtr, IntPtr, byte, IntPtr>)send)(o, Sel(m), a ? (byte)1 : (byte)0); }
    public static IntPtr Send(IntPtr o, string m, CGSize a) { return ((delegate* unmanaged<IntPtr, IntPtr, CGSize, IntPtr>)send)(o, Sel(m), a); }
    public static IntPtr Send(IntPtr o, string m, CGRect a) { return ((delegate* unmanaged<IntPtr, IntPtr, CGRect, IntPtr>)send)(o, Sel(m), a); }
    public static IntPtr Send(IntPtr o, string m, CGRect a, bool b) { return ((delegate* unmanaged<IntPtr, IntPtr, CGRect, byte, IntPtr>)send)(o, Sel(m), a, b ? (byte)1 : (byte)0); }
    public static IntPtr Send(IntPtr o, string m, IntPtr a, CGSize b) { return ((delegate* unmanaged<IntPtr, IntPtr, IntPtr, CGSize, IntPtr>)send)(o, Sel(m), a, b); }
    public static IntPtr Window(IntPtr o, CGRect frame, ulong style)
    {
        return ((delegate* unmanaged<IntPtr, IntPtr, CGRect, ulong, ulong, byte, IntPtr>)send)(o, Sel("initWithContentRect:styleMask:backing:defer:"), frame, style, 2, 0);
    }
    public static double Double(IntPtr o, string m) { return ((delegate* unmanaged<IntPtr, IntPtr, double>)send)(o, Sel(m)); }
    public static bool Bool(IntPtr o, string m) { return ((delegate* unmanaged<IntPtr, IntPtr, byte>)send)(o, Sel(m)) != 0; }
    public static CGPoint Point(IntPtr o, string m) { return ((delegate* unmanaged<IntPtr, IntPtr, CGPoint>)send)(o, Sel(m)); }
    public static CGRect Rect(IntPtr o, string m) { return ((delegate* unmanaged<IntPtr, IntPtr, CGRect>)sendRect)(o, Sel(m)); }

    public static IntPtr New(string cls) { return Send(Send(Class(cls), "alloc"), "init"); }
    // Owned by the caller; toll-free bridged with NSString.
    public static IntPtr Text(string s) { return Mac.String(s); }
    public static string Managed(IntPtr nsString)
    {
        return nsString == IntPtr.Zero ? null : Marshal.PtrToStringUTF8(Send(nsString, "UTF8String"));
    }

    public struct Method
    {
        public string Name, Types;
        public IntPtr Call;
        public Method(string name, string types, void* call) { Name = name; Types = types; Call = (IntPtr)call; }
    }

    public static IntPtr Define(string name, string parent, params Method[] methods)
    {
        IntPtr cls = objc_allocateClassPair(Class(parent), name, 0);
        foreach (var m in methods) class_addMethod(cls, Sel(m.Name), m.Call, m.Types);
        objc_registerClassPair(cls);
        return cls;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BlockDescriptor { public ulong Reserved, Size; }
    [StructLayout(LayoutKind.Sequential)]
    struct BlockLiteral { public IntPtr Isa; public int Flags, Reserved; public IntPtr Invoke, Descriptor; }

    // A block that captures nothing, laid out as the compiler lays out a global one. Never freed.
    public static IntPtr Block(void* call)
    {
        var descriptor = (BlockDescriptor*)Marshal.AllocHGlobal(sizeof(BlockDescriptor));
        *descriptor = new BlockDescriptor { Size = (ulong)sizeof(BlockLiteral) };
        var block = (BlockLiteral*)Marshal.AllocHGlobal(sizeof(BlockLiteral));
        *block = new BlockLiteral
        {
            Isa = NativeLibrary.GetExport(NativeLibrary.Load("/usr/lib/libSystem.B.dylib"), "_NSConcreteGlobalBlock"),
            Flags = 1 << 28,
            Invoke = (IntPtr)call,
            Descriptor = (IntPtr)descriptor
        };
        return (IntPtr)block;
    }
}
