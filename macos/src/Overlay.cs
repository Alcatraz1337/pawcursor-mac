using System;
using System.Drawing;
using System.Runtime.InteropServices;

// A transparent, click-through window on every Space whose content is one bitmap.
internal sealed unsafe class Overlay
{
    static IntPtr panelClass;
    readonly IntPtr window, layer;

    public bool Visible { get; private set; }

    // Level 0 sits right below the system pointer, lower values further down.
    public Overlay(int level)
    {
        if (panelClass == IntPtr.Zero)
            panelClass = ObjC.Define("PawCursorPanel", "NSPanel",
                new ObjC.Method("constrainFrameRect:toScreen:", "{CGRect={CGPoint=dd}{CGSize=dd}}@:{CGRect={CGPoint=dd}{CGSize=dd}}@",
                    (delegate* unmanaged<IntPtr, IntPtr, CGRect, IntPtr, CGRect>)&KeepFrame));
        window = ObjC.Window(ObjC.Send(panelClass, "alloc"), new CGRect(0, 0, 1, 1), 1 << 7); // non-activating
        ObjC.Send(window, "setOpaque:", false);
        ObjC.Send(window, "setBackgroundColor:", ObjC.Send(ObjC.Class("NSColor"), "clearColor"));
        ObjC.Send(window, "setHasShadow:", false);
        ObjC.Send(window, "setIgnoresMouseEvents:", true);
        ObjC.Send(window, "setHidesOnDeactivate:", false);
        ObjC.Send(window, "setReleasedWhenClosed:", false);
        ObjC.Send(window, "setAnimationBehavior:", (IntPtr)2); // none
        ObjC.Send(window, "setLevel:", (IntPtr)(Mac.CGWindowLevelForKey(19) - 1 + level));
        // All Spaces, stationary, not in the window cycle, allowed over full-screen apps.
        ObjC.Send(window, "setCollectionBehavior:", (IntPtr)(1 | 1 << 4 | 1 << 6 | 1 << 8));
        layer = HostLayer(ObjC.Send(window, "contentView"));
    }

    // The default nudges windows back onto the screen, which would push the kitten off the edge it is walking along.
    [UnmanagedCallersOnly]
    static CGRect KeepFrame(IntPtr self, IntPtr sel, CGRect frame, IntPtr screen) { return frame; }

    // A layer that AppKit never draws into, so its contents are ours alone.
    public static IntPtr HostLayer(IntPtr view)
    {
        IntPtr layer = ObjC.New("CALayer");
        ObjC.Send(view, "setLayer:", layer);
        ObjC.Send(view, "setWantsLayer:", true);
        return layer;
    }

    public static void SetContents(IntPtr layer, Bitmap b)
    {
        IntPtr image = b.CreateImage();
        ObjC.Send(layer, "setContents:", image);
        Mac.CFRelease(image);
    }

    // Top-left coordinates to AppKit's, which start at the bottom left of the main display.
    public static CGRect Flip(CGRect r)
    {
        return new CGRect(r.X, Mac.CGDisplayBounds(Mac.CGMainDisplayID()).Height - r.Y - r.Height, r.Width, r.Height);
    }

    // The bitmap has `scale` pixels per point. The position is in points from the top left.
    // Only the part on `screen` is shown: macOS keeps misplacing a window that reaches onto a second display,
    // which looks like flicker.
    public void Present(Bitmap b, double x, double y, double scale, CGRect screen)
    {
        double w = b.Width / scale, h = b.Height / scale;
        var part = new CGRect(0, 0, 1, 1); // of the bitmap, from its bottom left
        if (x < screen.X || y < screen.Y || x + w > screen.X + screen.Width || y + h > screen.Y + screen.Height)
        {
            // AppKit moves windows to whole points in this way. Doing it first keeps the cut from stretching the picture.
            x = Math.Floor(x);
            y = Math.Ceiling(y);
            double left = Math.Max(x, screen.X), right = Math.Min(x + w, screen.X + screen.Width);
            double top = Math.Max(y, screen.Y), bottom = Math.Min(y + h, screen.Y + screen.Height);
            if (right - left < 1 || bottom - top < 1) { Hide(); return; }
            part = new CGRect((left - x) / w, (y + h - bottom) / h, (right - left) / w, (bottom - top) / h);
            x = left; y = top; w = right - left; h = bottom - top;
        }
        IntPtr transaction = ObjC.Class("CATransaction");
        ObjC.Send(transaction, "begin");
        ObjC.Send(transaction, "setDisableActions:", true);
        SetContents(layer, b);
        ObjC.Send(layer, "setContentsRect:", part);
        ObjC.Send(window, "setFrame:display:", Flip(new CGRect(x, y, w, h)), false);
        ObjC.Send(transaction, "commit");
        if (!Visible) Raise();
    }

    public void Raise()
    {
        ObjC.Send(window, "orderFrontRegardless");
        Visible = true;
    }

    public void Hide()
    {
        if (Visible) ObjC.Send(window, "orderOut:", IntPtr.Zero);
        Visible = false;
    }

    // Older capture tools honour this. ScreenCaptureKit on recent systems does not.
    public void SetCaptureHide(bool hide) { ObjC.Send(window, "setSharingType:", (IntPtr)(hide ? 0 : 1)); }
}
