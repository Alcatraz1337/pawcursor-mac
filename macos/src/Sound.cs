using System;
using System.IO;

// The part of System.Media.SoundPlayer that Effects uses. As on Windows, one sound plays at a time.
namespace System.Media
{
    internal sealed unsafe class SoundPlayer : IDisposable
    {
        static readonly object gate = new object();
        static IntPtr current;
        IntPtr sound;
        public readonly Stream Stream;

        public SoundPlayer(Stream source) { Stream = source; }

        public void Load()
        {
            var bytes = new byte[Stream.Length];
            Stream.Position = 0;
            Stream.ReadExactly(bytes);
            IntPtr data;
            fixed (byte* p = bytes) data = Mac.CFDataCreate(IntPtr.Zero, p, bytes.Length);
            sound = ObjC.Send(ObjC.Send(ObjC.Class("NSSound"), "alloc"), "initWithData:", data);
            Mac.CFRelease(data);
            if (sound == IntPtr.Zero) throw new InvalidDataException("Cannot load sound");
        }

        // Called from the audio thread, which has no autorelease pool of its own.
        public void Play()
        {
            lock (gate)
            {
                if (sound == IntPtr.Zero) return;
                IntPtr pool = ObjC.objc_autoreleasePoolPush();
                if (current != IntPtr.Zero) ObjC.Bool(current, "stop");
                current = sound;
                ObjC.Bool(sound, "play");
                ObjC.objc_autoreleasePoolPop(pool);
            }
        }

        public void Stop()
        {
            lock (gate)
            {
                if (sound == IntPtr.Zero) return;
                ObjC.Bool(sound, "stop");
                if (current == sound) current = IntPtr.Zero;
            }
        }

        public void Dispose()
        {
            Stop();
            lock (gate)
            {
                if (sound != IntPtr.Zero) ObjC.Send(sound, "release");
                sound = IntPtr.Zero;
            }
        }
    }
}
