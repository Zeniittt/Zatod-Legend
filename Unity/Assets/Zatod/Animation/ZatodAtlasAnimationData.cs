using System;

namespace Zatod.Animation
{
    [Serializable] public sealed class ZatodAtlasAnimationData
    {
        public int Version;
        public string TextureResource;
        public float TranslationScale, PixelsPerUnit;
        public float CanvasScale=1;
        public ZatodAtlasElement[] Elements;
        public ZatodAtlasAction[] Actions;
    }
    [Serializable] public sealed class ZatodAtlasElement
    {
        public string Name;
        public int X,Y,Width,Height,SourceWidth,SourceHeight,TrimX,TrimY;
        public bool Rotated;
    }
    [Serializable] public sealed class ZatodAtlasAction
    {
        public string Name;
        public float Fps;
        public int MinX,MinY,MaxX,MaxY;
        public ZatodAtlasFrame[] Frames;
    }
    [Serializable] public sealed class ZatodAtlasFrame
    {
        public ZatodAtlasPose[] Poses;
        // Preserved source events are evidence; combat/audio continue to use the existing clock/cues.
        public ZatodAtlasEvent[] Events;
    }
    [Serializable] public sealed class ZatodAtlasPose
    {
        public int Element,Alpha;
        public float A,B,C,D,X,Y;
    }
    [Serializable] public sealed class ZatodAtlasEvent
    {
        public int Type;
        public string Argument;
        public float[] Position,Matrix;
        public uint Flags;
    }
}
